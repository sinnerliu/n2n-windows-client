using System;
using System.Collections.Generic;
using WindowsClient.Core.Interfaces;
using WindowsClient.Core.Models;
using WindowsClient.Infrastructure.Versions;

namespace WindowsClient.Infrastructure.Processes
{
    public sealed class ConnectionController : IConnectionController
    {
        private readonly IEdgeProcessRunner processRunner;
        private readonly ILogBuffer logBuffer;
        private readonly string runtimeRoot;
        private readonly IVersionDiscoveryService versionDiscoveryService;
        private readonly IEdgeBinaryResolver edgeBinaryResolver;

        private readonly Dictionary<Guid, EdgeProcessHandle> activeProcesses = new Dictionary<Guid, EdgeProcessHandle>();
        private readonly Dictionary<Guid, string> profileStatuses = new Dictionary<Guid, string>();
        private readonly Dictionary<Guid, bool> stoppingStates = new Dictionary<Guid, bool>();
        private readonly Dictionary<Guid, ILogBuffer> logBuffers = new Dictionary<Guid, ILogBuffer>();
        private readonly object syncLock = new object();

        // 版本列表缓存，避免 Start() 每次都扫描文件系统
        private IList<VersionInfoModel> _cachedVersions;
        private volatile bool _versionCacheDirty = true;

        public ConnectionController()
            : this(
                new EdgeProcessRunner(),
                new Logging.InMemoryLogBuffer(),
                null,
                null,
                null)
        {
        }

        public ConnectionController(IEdgeProcessRunner processRunner, ILogBuffer logBuffer)
            : this(processRunner, logBuffer, null, null, null)
        {
        }

        public ConnectionController(
            IEdgeProcessRunner processRunner,
            ILogBuffer logBuffer,
            string runtimeRoot,
            IVersionDiscoveryService versionDiscoveryService,
            IEdgeBinaryResolver edgeBinaryResolver)
        {
            this.processRunner = processRunner;
            this.logBuffer = logBuffer;
            this.runtimeRoot = runtimeRoot ?? AppDomain.CurrentDomain.BaseDirectory;
            this.versionDiscoveryService = versionDiscoveryService ?? new VersionDiscoveryService(this.runtimeRoot, null);
            this.edgeBinaryResolver = edgeBinaryResolver ?? new EdgeBinaryResolver();
            this.State = new ConnectionRuntimeState();
        }

        public ConnectionRuntimeState State { get; private set; }

        public event EventHandler StateChanged;

        public string GetStatus(Guid profileId)
        {
            lock (syncLock)
            {
                return GetStatusInternal(profileId);
            }
        }

        public ILogBuffer GetLogBuffer(Guid profileId)
        {
            lock (syncLock)
            {
                ILogBuffer log;
                if (!logBuffers.TryGetValue(profileId, out log))
                {
                    log = new Logging.InMemoryLogBuffer();
                    log.Append("Info", "n2n-client 已初始化。");
                    logBuffers[profileId] = log;
                }
                return log;
            }
        }

        private string GetStatusInternal(Guid profileId)
        {
            string status;
            if (profileStatuses.TryGetValue(profileId, out status))
            {
                return status;
            }
            return "idle";
        }

        public IList<Guid> GetRunningProfileIds()
        {
            lock (syncLock)
            {
                var result = new List<Guid>();
                foreach (var kv in profileStatuses)
                {
                    if (kv.Value == "running")
                    {
                        result.Add(kv.Key);
                    }
                }
                return result;
            }
        }

        public void Start(ProfileModel profile, bool replaceActive)
        {
            // 使用缓存的版本列表，避免每次连接都重新扫描文件系统
            if (_versionCacheDirty || _cachedVersions == null)
            {
                _cachedVersions = versionDiscoveryService.Discover();
                _versionCacheDirty = false;
            }
            var versions = _cachedVersions;

            var resolution = edgeBinaryResolver.Resolve(runtimeRoot, profile.EdgeVersionId, versions);
            if (!resolution.Found)
            {
                throw new InvalidOperationException(string.Format("Selected version {0} could not be resolved to edge.exe.", profile.EdgeVersionId));
            }

            var command = new CommandBuilder().Build(profile, resolution.ExecutablePath);
            Start(profile, command, replaceActive);
        }

        public void InvalidateVersionCache()
        {
            _versionCacheDirty = true;
        }

        public void Start(ProfileModel profile, EdgeCommandModel command, bool replaceActive)
        {
            lock (syncLock)
            {
                string currentStatus = GetStatusInternal(profile.Id);
                if (currentStatus != "idle" && currentStatus != "error")
                {
                    if (replaceActive)
                    {
                        StopInternal(profile.Id);
                    }
                    else
                    {
                        throw new InvalidOperationException("该连接配置已经在运行中。");
                    }
                }

                profileStatuses[profile.Id] = "validating";
                stoppingStates[profile.Id] = false;
                UpdateGlobalState(profile.Id, "validating");
            }
            NotifyStateChanged();

            lock (syncLock)
            {
                profileStatuses[profile.Id] = "starting";
                UpdateGlobalState(profile.Id, "starting");
            }
            NotifyStateChanged();

            try
            {
                string profileName = profile.Name;
                Guid profileId = profile.Id;
                var currentLog = GetLogBuffer(profileId);

                currentLog.Append("Info", string.Format("启动: {0}", command.MaskedPreview));

                var proc = processRunner.Start(command, (level, message) =>
                {
                    currentLog.Append(level, message);
                });

                proc.RegisterUnexpectedExitHandler(exitCode =>
                {
                    HandleUnexpectedExitInternal(profileId, profileName, exitCode);
                });

                lock (syncLock)
                {
                    activeProcesses[profileId] = proc;
                    profileStatuses[profileId] = "running";
                    UpdateGlobalState(profileId, "running");
                    currentLog.Append("Info", string.Format("Started process {0} (PID {1}).", command.ExecutablePath, proc.ProcessId));
                }
                NotifyStateChanged();
            }
            catch (Exception ex)
            {
                lock (syncLock)
                {
                    profileStatuses[profile.Id] = "error";
                    UpdateGlobalState(profile.Id, "error");
                    GetLogBuffer(profile.Id).Append("Error", string.Format("Failed to start process: {0}", ex.Message));
                }
                NotifyStateChanged();
                throw;
            }
        }

        public void Stop()
        {
            if (State.SelectedProfileId.HasValue)
            {
                Stop(State.SelectedProfileId.Value);
            }
            else
            {
                List<Guid> runningIds;
                lock (syncLock)
                {
                    runningIds = new List<Guid>(activeProcesses.Keys);
                }
                foreach (var id in runningIds)
                {
                    Stop(id);
                }
            }
        }

        public void Stop(Guid profileId)
        {
            lock (syncLock)
            {
                StopInternal(profileId);
            }
        }

        public void StopAll()
        {
            List<Guid> allIds;
            lock (syncLock)
            {
                allIds = new List<Guid>(activeProcesses.Keys);
            }
            foreach (var id in allIds)
            {
                Stop(id);
            }
        }

        private void StopInternal(Guid profileId)
        {
            profileStatuses[profileId] = "stopping";
            stoppingStates[profileId] = true;
            UpdateGlobalState(profileId, "stopping");
            NotifyStateChanged();

            EdgeProcessHandle proc = null;
            if (activeProcesses.TryGetValue(profileId, out proc))
            {
                activeProcesses.Remove(profileId);
            }

            if (proc != null)
            {
                try
                {
                    proc.Stop();
                    GetLogBuffer(profileId).Append("Info", string.Format("Stopped process PID {0}.", proc.ProcessId));
                }
                catch
                {
                }
            }

            profileStatuses[profileId] = "idle";
            stoppingStates[profileId] = false;
            UpdateGlobalState(profileId, "idle");
            NotifyStateChanged();
        }

        public void Restart(ProfileModel profile)
        {
            lock (syncLock)
            {
                profileStatuses[profile.Id] = "restarting";
                UpdateGlobalState(profile.Id, "restarting");
            }
            NotifyStateChanged();

            Stop(profile.Id);
            Start(profile, true);
        }

        public void MarkRunningForTest(ProfileModel profile)
        {
            lock (syncLock)
            {
                profileStatuses[profile.Id] = "running";
                UpdateGlobalState(profile.Id, "running");
            }
            NotifyStateChanged();
        }

        private void HandleUnexpectedExitInternal(Guid profileId, string profileName, int exitCode)
        {
            bool isStopping = false;
            lock (syncLock)
            {
                stoppingStates.TryGetValue(profileId, out isStopping);
            }

            if (isStopping)
            {
                return;
            }

            GetLogBuffer(profileId).Append("Error", string.Format("edge.exe unexpectedly exited with code {0}.", exitCode));

            lock (syncLock)
            {
                activeProcesses.Remove(profileId);
                profileStatuses[profileId] = "error";
                UpdateGlobalState(profileId, "error");
            }
            NotifyStateChanged();
        }

        private void UpdateGlobalState(Guid profileId, string status)
        {
            State.SelectedProfileId = profileId;
            State.Status = status;

            if (status == "running")
            {
                State.ActiveProfileId = profileId;
                State.PendingProfileId = null;
            }
            else if (status == "starting" || status == "validating")
            {
                State.PendingProfileId = profileId;
            }
            else
            {
                if (State.ActiveProfileId == profileId)
                {
                    State.ActiveProfileId = null;
                }
                if (State.PendingProfileId == profileId)
                {
                    State.PendingProfileId = null;
                }
            }
        }

        private void NotifyStateChanged()
        {
            var handler = StateChanged;
            if (handler != null)
            {
                handler(this, EventArgs.Empty);
            }
        }
    }
}
