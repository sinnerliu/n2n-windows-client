using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using WindowsClient.App.Views;
using WindowsClient.Core.Interfaces;
using WindowsClient.Core.Models;
using WindowsClient.Core.Utils;
using WindowsClient.Infrastructure.Diagnostics;
using WindowsClient.Infrastructure.Logging;
using WindowsClient.Infrastructure.Networking;
using WindowsClient.Infrastructure.Processes;
using WindowsClient.Infrastructure.Storage;
using WindowsClient.Infrastructure.Versions;

namespace WindowsClient.App.ViewModels
{
    public sealed class MainWindowViewModel : INotifyPropertyChanged
    {
        private sealed class ProfileRuntimeContext
        {
            public string Status { get; set; }
            public string StatusSummary { get; set; }
            public string NodeStatusText { get; set; }
            public string NodeStatusRefreshState { get; set; }
            public string NodeStatusLastRefreshText { get; set; }
            public bool IsOperationInProgress { get; set; }

            public ProfileRuntimeContext()
            {
                Status = "idle";
                StatusSummary = "当前没有活动连接。请选择一个配置并发起连接。";
                NodeStatusText = "打开“节点状态”标签页后将自动刷新。";
                NodeStatusRefreshState = "未刷新";
                NodeStatusLastRefreshText = "从未";
                IsOperationInProgress = false;
            }
        }

        private readonly string rootPath;
        private readonly IProfileStore profileStore;
        private readonly IVersionDiscoveryService versionDiscoveryService;
        private readonly IConnectionController connectionController;
        private readonly ICommandBuilder commandBuilder;
        private readonly IDiagnosticsService diagnosticsService;
        private readonly ILogBuffer logBuffer;
        private readonly ITapAdapterDiscoveryService tapAdapterDiscoveryService;
        private readonly IEdgeBinaryResolver edgeBinaryResolver;
        private readonly INodeStatusClient nodeStatusClient;
        private readonly SynchronizationContext synchronizationContext;
        private readonly Dictionary<string, VersionInfoModel> versionInfoById = new Dictionary<string, VersionInfoModel>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<Guid, ProfileRuntimeContext> profileContexts = new Dictionary<Guid, ProfileRuntimeContext>();
        private readonly EventHandler logBufferUpdatedHandler;

        private ClientConfigModel config = new ClientConfigModel();
        private ProfileModel selectedProfile;
        private string currentStatus = "idle";
        private object statusChangedToken = Guid.NewGuid();
        private string activeProfileName = "无";
        private string selectedVersionName = "未选择";
        private string resolvedBinaryPath = "<未解析到 edge.exe>";
        private string statusSummary = "当前没有活动连接。请选择一个配置并发起连接。";
        private string logsText = string.Empty;
        private string profileDetailsText = "请选择一个配置以查看详情。";
        private List<ProfileDetailItem> profileDetailsItems = new List<ProfileDetailItem>();
        private string nodeStatusText = "打开“节点状态”标签页后将自动刷新。";
        private string nodeStatusTargetText = "localhost:<未选择>";
        private string nodeStatusRefreshState = "未刷新";
        private string nodeStatusLastRefreshText = "从未";
        private int activeTabIndex;
        private volatile int saveProfilesVersion;
        private bool isNodeStatusRefreshInProgress;
        private Timer nodeStatusTimer;
        private readonly object nodeStatusLock = new object();
        private ILogBuffer currentlySubscribedLogBuffer;

        public MainWindowViewModel()
            : this(
                AppDomain.CurrentDomain.BaseDirectory,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null)
        {
        }

        internal MainWindowViewModel(
            string rootPath,
            IProfileStore profileStore,
            IVersionDiscoveryService versionDiscoveryService,
            IConnectionController connectionController,
            ICommandBuilder commandBuilder,
            IDiagnosticsService diagnosticsService,
            ILogBuffer logBuffer,
            ITapAdapterDiscoveryService tapAdapterDiscoveryService,
            IEdgeBinaryResolver edgeBinaryResolver,
            INodeStatusClient nodeStatusClient)
        {
            this.rootPath = rootPath;
            this.profileStore = profileStore ?? new XmlProfileStore(rootPath);
            this.versionDiscoveryService = versionDiscoveryService ?? new VersionDiscoveryService(rootPath, null);
            this.logBuffer = logBuffer ?? new InMemoryLogBuffer();
            this.connectionController = connectionController ?? new ConnectionController(new EdgeProcessRunner(), this.logBuffer);
            this.commandBuilder = commandBuilder ?? new CommandBuilder();
            this.diagnosticsService = diagnosticsService ?? new DiagnosticsService(rootPath);
            this.tapAdapterDiscoveryService = tapAdapterDiscoveryService ?? new TapAdapterDiscoveryService();
            this.edgeBinaryResolver = edgeBinaryResolver ?? new EdgeBinaryResolver();
            this.nodeStatusClient = nodeStatusClient ?? new UdpNodeStatusClient();
            synchronizationContext = SynchronizationContext.Current ?? new SynchronizationContext();

            Profiles = new ObservableCollection<ProfileModel>();
            AvailableVersions = new ObservableCollection<string>();
            Diagnostics = new ObservableCollection<DiagnosticItemViewModel>();

            NewProfileCommand = new RelayCommand(NewProfile);
            EditProfileCommand = new RelayCommand(EditSelectedProfile, delegate { return SelectedProfile != null; });
            DeleteProfileCommand = new RelayCommand(DeleteSelectedProfile, delegate { return SelectedProfile != null; });
            ConnectSelectedCommand = new RelayCommand(ConnectSelectedProfile, delegate {
                if (SelectedProfile == null) return false;
                var ctx = GetOrCreateContext(SelectedProfile.Id);
                return !ctx.IsOperationInProgress && !IsProfileConnectedOrChanging(SelectedProfile.Id);
            });
            DisconnectCommand = new RelayCommand(DisconnectProfile, delegate {
                if (SelectedProfile == null) return false;
                var ctx = GetOrCreateContext(SelectedProfile.Id);
                return !ctx.IsOperationInProgress && IsProfileConnectedOrChanging(SelectedProfile.Id);
            });
            ReconnectCommand = new RelayCommand(ReconnectProfile, delegate {
                if (SelectedProfile == null) return false;
                var ctx = GetOrCreateContext(SelectedProfile.Id);
                return !ctx.IsOperationInProgress;
            });
            RefreshNodeStatusCommand = new RelayCommand(delegate { RefreshNodeStatus(); }, delegate { return !isNodeStatusRefreshInProgress; });

            this.logBufferUpdatedHandler = delegate
            {
                // Render() 内部加锁，可在任意线程安全调用；只 PostToUI 一次，避免双重 Dispatcher 入队
                var buf = currentlySubscribedLogBuffer ?? logBuffer;
                var rendered = buf.Render();
                PostToUI(delegate { LogsText = rendered; });
            };
            this.currentlySubscribedLogBuffer = this.logBuffer;
            this.currentlySubscribedLogBuffer.Updated += logBufferUpdatedHandler;
            this.connectionController.StateChanged += delegate { PostToUI(ApplyConnectionState); };

            this.logBuffer.Append("Info", "n2n-client 已初始化。");
            LogsText = this.logBuffer.Render();
        }

        public event PropertyChangedEventHandler PropertyChanged;

        public event EventHandler TrayStateChanged;

        public ObservableCollection<ProfileModel> Profiles { get; private set; }

        public ObservableCollection<string> AvailableVersions { get; private set; }

        public ObservableCollection<DiagnosticItemViewModel> Diagnostics { get; private set; }

        public RelayCommand NewProfileCommand { get; private set; }

        public RelayCommand EditProfileCommand { get; private set; }

        public RelayCommand DeleteProfileCommand { get; private set; }

        public RelayCommand ConnectSelectedCommand { get; private set; }

        public RelayCommand DisconnectCommand { get; private set; }

        public RelayCommand ReconnectCommand { get; private set; }

        public RelayCommand RefreshNodeStatusCommand { get; private set; }

        public ProfileModel SelectedProfile
        {
            get { return selectedProfile; }
            set
            {
                if (SetField(ref selectedProfile, value, "SelectedProfile"))
                {
                    UpdateSelectedProfilePresentation();
                    RefreshDiagnostics();
                    ApplyConnectionState();
                }
            }
        }

        public string CurrentStatus
        {
            get { return currentStatus; }
            private set { SetField(ref currentStatus, value, "CurrentStatus", true); }
        }

        public object StatusChangedToken
        {
            get { return statusChangedToken; }
            private set { SetField(ref statusChangedToken, value, "StatusChangedToken"); }
        }

        /// <summary>
        /// 停止所有活动中的连接，供程序退出时调用。
        /// </summary>
        public void StopAllConnections()
        {
            connectionController.StopAll();
        }

        public string GetProfileStatus(Guid profileId)
        {
            return connectionController.GetStatus(profileId);
        }

        public string CurrentStatusDisplay
        {
            get { return ToStatusDisplayText(currentStatus); }
        }

        public string ActiveProfileName
        {
            get { return activeProfileName; }
            private set { SetField(ref activeProfileName, value, "ActiveProfileName", true); }
        }

        public Guid? ActiveProfileId
        {
            get { return connectionController.State.ActiveProfileId ?? connectionController.State.PendingProfileId; }
        }

        public string SelectedVersionName
        {
            get { return selectedVersionName; }
            private set { SetField(ref selectedVersionName, value, "SelectedVersionName"); }
        }

        public string ResolvedBinaryPath
        {
            get { return resolvedBinaryPath; }
            private set { SetField(ref resolvedBinaryPath, value, "ResolvedBinaryPath"); }
        }

        public string StatusSummary
        {
            get { return statusSummary; }
            set { SetField(ref statusSummary, value, "StatusSummary"); }
        }

        public string LogsText
        {
            get { return logsText; }
            private set { SetField(ref logsText, value, "LogsText"); }
        }

        public string ProfileDetailsText
        {
            get { return profileDetailsText; }
            private set { SetField(ref profileDetailsText, value, "ProfileDetailsText"); }
        }

        public List<ProfileDetailItem> ProfileDetailsItems
        {
            get { return profileDetailsItems; }
            private set { SetField(ref profileDetailsItems, value, "ProfileDetailsItems"); }
        }

        public string NodeStatusText
        {
            get { return nodeStatusText; }
            private set { SetField(ref nodeStatusText, value, "NodeStatusText"); }
        }

        public string NodeStatusTargetText
        {
            get { return nodeStatusTargetText; }
            private set { SetField(ref nodeStatusTargetText, value, "NodeStatusTargetText"); }
        }

        public string NodeStatusRefreshState
        {
            get { return nodeStatusRefreshState; }
            private set { SetField(ref nodeStatusRefreshState, value, "NodeStatusRefreshState"); }
        }

        public string NodeStatusLastRefreshText
        {
            get { return nodeStatusLastRefreshText; }
            private set { SetField(ref nodeStatusLastRefreshText, value, "NodeStatusLastRefreshText"); }
        }

        public int ActiveTabIndex
        {
            get { return activeTabIndex; }
            set
            {
                if (SetField(ref activeTabIndex, value, "ActiveTabIndex"))
                {
                    switch (value)
                    {
                        case 1:
                            config.AppState.LastActiveTab = "Profile Details";
                            break;
                        case 2:
                            config.AppState.LastActiveTab = "Node Status";
                            break;
                        default:
                            config.AppState.LastActiveTab = "Logs";
                            break;
                    }
                    QueueSaveProfiles();
                    UpdateNodeStatusPolling();
                }
            }
        }

        private bool IsProfileConnectedOrChanging(Guid profileId)
        {
            var status = connectionController.GetStatus(profileId);
            return status == "validating" || status == "starting" ||
                   status == "running" || status == "stopping" ||
                   status == "restarting";
        }

        private ProfileRuntimeContext GetOrCreateContext(Guid profileId)
        {
            ProfileRuntimeContext ctx;
            if (!profileContexts.TryGetValue(profileId, out ctx))
            {
                ctx = new ProfileRuntimeContext();
                profileContexts[profileId] = ctx;
            }
            return ctx;
        }

        public void Initialize()
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    var versions = versionDiscoveryService.Discover();
                    var loadedConfig = profileStore.Load();

                    if (loadedConfig.Profiles.Count == 0)
                    {
                        var fallbackProfile = new ProfileModel
                        {
                            Name = "默认配置",
                            Community = "ops",
                            SupernodeHost = "vpn.example.com",
                            SupernodePort = 1234,
                            EdgeVersionId = versions.Select(v => v.Id).FirstOrDefault() ?? string.Empty,
                        };
                        loadedConfig.Profiles.Add(fallbackProfile);
                        profileStore.Save(loadedConfig);
                    }

                    PostToUI(delegate
                    {
                        AvailableVersions.Clear();
                        versionInfoById.Clear();
                        foreach (var version in versions)
                        {
                            AvailableVersions.Add(version.Id);
                            versionInfoById[version.Id] = version;
                        }

                        config = loadedConfig;
                        Profiles.Clear();
                        foreach (var profile in config.Profiles)
                        {
                            Profiles.Add(profile);
                        }

                        SelectedProfile = config.AppState.SelectedProfileId.HasValue
                            ? Profiles.FirstOrDefault(profile => profile.Id == config.AppState.SelectedProfileId.Value) ?? Profiles.FirstOrDefault()
                            : Profiles.FirstOrDefault();

                        int tabIndex = 0;
                        switch (config.AppState.LastActiveTab)
                        {
                            case "Profile Details":
                                tabIndex = 1;
                                break;
                            case "Node Status":
                                tabIndex = 2;
                                break;
                            default:
                                tabIndex = 0;
                                break;
                        }
                        activeTabIndex = tabIndex;
                        OnPropertyChanged("ActiveTabIndex");
                        UpdateNodeStatusPolling();

                        UpdateSelectedProfilePresentation();
                        RefreshDiagnostics();

                        // 版本列表已刷新，通知 ConnectionController 使缓存失效，
                        // 确保下次 Start() 使用最新版本信息
                        connectionController.InvalidateVersionCache();
                    });
                }
                catch (Exception ex)
                {
                    AppendLog("Error", string.Format("程序初始化失败：{0}", ex.Message));
                }
            });
        }

        private void QueueSaveProfiles()
        {
            // 在主线程生成配置和状态快照，避免后台序列化线程与主线程对 config 成员的并发读写冲突
            var configSnapshot = new ClientConfigModel
            {
                Profiles = Profiles.ToList(),
                AppState = new AppStateModel
                {
                    SelectedProfileId = SelectedProfile != null ? (Guid?)SelectedProfile.Id : null,
                    LastActiveTab = config.AppState.LastActiveTab,
                    StartMinimizedToTray = config.AppState.StartMinimizedToTray
                }
            };

            var version = Interlocked.Increment(ref saveProfilesVersion);
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    if (version != saveProfilesVersion)
                    {
                        return;
                    }

                    profileStore.Save(configSnapshot);
                }
                catch (Exception ex)
                {
                    PostToUI(delegate
                    {
                        AppendLog("Error", string.Format("保存配置失败：{0}", ex.Message));
                    });
                }
            });
        }

        private void NewProfile()
        {
            var viewModel = new ProfileWizardViewModel(null, AvailableVersions.ToList(), tapAdapterDiscoveryService.Discover(), rootPath);
            var window = new ProfileWizardWindow(viewModel);
            if (window.ShowDialog() != true || window.SavedProfile == null)
            {
                return;
            }

            Profiles.Add(window.SavedProfile);
            SelectedProfile = window.SavedProfile;
            QueueSaveProfiles();
            AppendLog("Info", string.Format("已创建配置 {0}。", window.SavedProfile.Name));
        }

        internal void AddProfileForTest(ProfileModel profile)
        {
            Profiles.Add(profile);
            SelectedProfile = profile;
            QueueSaveProfiles();
        }

        private void EditSelectedProfile()
        {
            if (SelectedProfile == null)
            {
                return;
            }

            var viewModel = new ProfileWizardViewModel(SelectedProfile, AvailableVersions.ToList(), tapAdapterDiscoveryService.Discover(), rootPath);
            var window = new ProfileWizardWindow(viewModel);
            if (window.ShowDialog() != true || window.SavedProfile == null)
            {
                return;
            }

            UpdateSelectedProfilePresentation();
            RefreshDiagnostics();
            RefreshProfileList();
            QueueSaveProfiles();
            AppendLog("Info", string.Format("已更新配置 {0}。", SelectedProfile.Name));
        }

        private void DeleteSelectedProfile()
        {
            if (SelectedProfile == null)
            {
                return;
            }

            var profileName = SelectedProfile.Name;

            var decision = System.Windows.MessageBox.Show(
                string.Format("确定要删除配置 \"{0}\" 吗？", profileName),
                "确认删除配置",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);

            if (decision != MessageBoxResult.Yes)
            {
                return;
            }

            var deletingActiveProfile = connectionController.GetStatus(SelectedProfile.Id) != "idle";
            var deletingProfileId = SelectedProfile.Id;

            if (deletingActiveProfile)
            {
                RunConnectionOperation(deletingProfileId, delegate
                {
                    connectionController.Stop(deletingProfileId);
                    PostToUI(delegate
                    {
                        StatusSummary = string.Format("删除前已停止配置 {0}。", profileName);
                    });
                }, delegate(Exception ex)
                {
                    StatusSummary = string.Format("停止配置 {0} 失败：{1}", profileName, ex.Message);
                    AppendProfileLog(deletingProfileId, "Error", string.Format("停止配置 {0} 失败：{1}", profileName, ex.Message));
                });
            }

            Profiles.Remove(SelectedProfile);
            SelectedProfile = Profiles.FirstOrDefault();
            QueueSaveProfiles();
            AppendLog("Info", string.Format("已删除配置 {0}。", profileName));
            ApplyConnectionState();
        }

        private void ConnectSelectedProfile()
        {
            if (SelectedProfile == null)
            {
                StatusSummary = "未选择任何配置。";
                return;
            }

            // 发起连接时立即切换到日志页，让用户实时看到连接输出
            ActiveTabIndex = 0;

            var profile = SelectedProfile;
            RunConnectionOperation(profile.Id, delegate
            {
                // 连接前清空该配置的历史日志
                connectionController.GetLogBuffer(profile.Id).Clear();
                connectionController.Start(profile, true);
                PostToUI(delegate
                {
                    StatusSummary = string.Empty;
                    profile.LastUsedAt = DateTime.UtcNow;
                    QueueSaveProfiles();
                    RefreshDiagnostics();
                });
            }, delegate(Exception ex)
            {
                StatusSummary = string.Format("连接配置 {0} 失败：{1}", profile.Name, ex.Message);
                AppendProfileLog(profile.Id, "Error", string.Format("连接配置 {0} 失败：{1}", profile.Name, ex.Message));
            });
        }

        private void DisconnectProfile()
        {
            if (SelectedProfile == null)
            {
                return;
            }

            var profile = SelectedProfile;
            RunConnectionOperation(profile.Id, delegate
            {
                connectionController.Stop(profile.Id);
                PostToUI(delegate
                {
                    StatusSummary = string.Format("已断开配置 {0} 的连接。", profile.Name);
                    AppendProfileLog(profile.Id, "Info", string.Format("已断开配置 {0} 的连接。", profile.Name));
                });
            }, delegate(Exception ex)
            {
                StatusSummary = string.Format("断开配置 {0} 的连接失败：{1}", profile.Name, ex.Message);
                AppendProfileLog(profile.Id, "Error", string.Format("断开配置 {0} 的连接失败：{1}", profile.Name, ex.Message));
            });
        }

        private void ReconnectProfile()
        {
            if (SelectedProfile == null)
            {
                StatusSummary = "未选择任何配置。";
                return;
            }

            var profile = SelectedProfile;
            RunConnectionOperation(profile.Id, delegate
            {
                connectionController.Restart(profile);
                PostToUI(delegate
                {
                    StatusSummary = string.Format("已重新连接配置 {0}。", profile.Name);
                    AppendProfileLog(profile.Id, "Info", string.Format("已重新连接配置 {0}。", profile.Name));
                    RefreshDiagnostics();
                });
            }, delegate(Exception ex)
            {
                StatusSummary = string.Format("重连配置 {0} 失败：{1}", profile.Name, ex.Message);
                AppendProfileLog(profile.Id, "Error", string.Format("重连配置 {0} 失败：{1}", profile.Name, ex.Message));
            });
        }

        private void RunConnectionOperation(Guid profileId, Action operation, Action<Exception> onError)
        {
            var ctx = GetOrCreateContext(profileId);
            if (ctx.IsOperationInProgress)
            {
                return;
            }

            ctx.IsOperationInProgress = true;
            RaiseCommandStates();

            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    operation();
                }
                catch (Exception ex)
                {
                    PostToUI(delegate { onError(ex); });
                }
                finally
                {
                    PostToUI(delegate
                    {
                        ctx.IsOperationInProgress = false;
                        RaiseCommandStates();
                    });
                }
            });
        }

        private void UpdateNodeStatusPolling()
        {
            if (activeTabIndex == 2)
            {
                StartNodeStatusPolling();
                return;
            }

            StopNodeStatusPolling();
        }

        private void StartNodeStatusPolling()
        {
            lock (nodeStatusLock)
            {
                if (nodeStatusTimer != null)
                {
                    return;
                }

                // 计算到下一个整 5 秒时刻（:00/:05/:10/.../:55）的延迟，
                // 使每次轮询精确对齐到整 5 秒边界
                var now = DateTime.Now;
                var currentMs = now.Second * 1000 + now.Millisecond;
                const int interval = 5000;
                var nextTickMs = ((currentMs / interval) + 1) * interval;
                var initialDelayMs = nextTickMs - currentMs;

                nodeStatusTimer = new Timer(delegate
                {
                    RefreshNodeStatus();
                }, null, initialDelayMs, interval);
            }
        }

        private void StopNodeStatusPolling()
        {
            lock (nodeStatusLock)
            {
                if (nodeStatusTimer != null)
                {
                    nodeStatusTimer.Dispose();
                    nodeStatusTimer = null;
                }
            }
        }

        private void RefreshNodeStatus()
        {
            lock (nodeStatusLock)
            {
                // 如果定时器已被注销，说明当前标签页已被切出，不再发起刷新
                if (nodeStatusTimer == null)
                {
                    return;
                }
            }

            if (isNodeStatusRefreshInProgress)
            {
                return;
            }

            if (SelectedProfile == null)
            {
                PostToUI(delegate
                {
                    NodeStatusTargetText = "localhost:<未选择>";
                    NodeStatusRefreshState = "未刷新";
                    NodeStatusText = "请选择一个配置以查看节点状态。";
                });
                return;
            }

            // 快照当前选中配置，避免异步过程中 SelectedProfile 被切换
            var profile = SelectedProfile;

            // 未连接时不发起查询
            var profileStatus = connectionController.GetStatus(profile.Id);
            if (profileStatus != "running")
            {
                PostToUI(delegate
                {
                    var ctx = GetOrCreateContext(profile.Id);
                    ctx.NodeStatusText = "配置未连接，节点状态不可用。";
                    ctx.NodeStatusRefreshState = "未刷新";
                    // 仅当选中配置仍是本配置时才更新 UI
                    if (SelectedProfile != null && SelectedProfile.Id == profile.Id)
                    {
                        NodeStatusTargetText = profile.ManagementPort.HasValue && profile.ManagementPort.Value > 0
                            ? string.Format("localhost:{0}", profile.ManagementPort.Value)
                            : "localhost:<未设置>";
                        NodeStatusRefreshState = ctx.NodeStatusRefreshState;
                        NodeStatusText = ctx.NodeStatusText;
                    }
                });
                return;
            }

            if (!profile.ManagementPort.HasValue || profile.ManagementPort.Value <= 0 || profile.ManagementPort.Value > 65535)
            {
                PostToUI(delegate
                {
                    var ctx = GetOrCreateContext(profile.Id);
                    ctx.NodeStatusText = "当前配置未设置可用的管理端口。";
                    ctx.NodeStatusRefreshState = "未刷新";
                    if (SelectedProfile != null && SelectedProfile.Id == profile.Id)
                    {
                        NodeStatusTargetText = "localhost:<未设置>";
                        NodeStatusRefreshState = ctx.NodeStatusRefreshState;
                        NodeStatusText = ctx.NodeStatusText;
                    }
                });
                return;
            }

            var port = profile.ManagementPort.Value;
            PostToUI(delegate
            {
                if (SelectedProfile != null && SelectedProfile.Id == profile.Id)
                {
                    NodeStatusTargetText = string.Format("localhost:{0}", port);
                    NodeStatusRefreshState = "刷新中";
                }
                isNodeStatusRefreshInProgress = true;
                RefreshNodeStatusCommand.RaiseCanExecuteChanged();
            });

            try
            {
                var result = nodeStatusClient.Query(port);
                PostToUI(delegate
                {
                    var ctx = GetOrCreateContext(profile.Id);
                    ctx.NodeStatusLastRefreshText = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                    if (result.Succeeded)
                    {
                        ctx.NodeStatusRefreshState = "已刷新";
                        ctx.NodeStatusText = string.IsNullOrEmpty(result.ResponseText) || result.ResponseText.Trim().Length == 0
                            ? "管理端口返回空响应。"
                            : result.ResponseText;
                    }
                    else
                    {
                        ctx.NodeStatusRefreshState = "刷新失败";
                        ctx.NodeStatusText = result.ErrorMessage ?? "刷新节点状态失败。";
                    }

                    // 仅当选中配置仍是本配置时才将结果推送到 UI
                    if (SelectedProfile != null && SelectedProfile.Id == profile.Id)
                    {
                        NodeStatusLastRefreshText = ctx.NodeStatusLastRefreshText;
                        NodeStatusRefreshState = ctx.NodeStatusRefreshState;
                        NodeStatusText = ctx.NodeStatusText;
                    }
                });
            }
            finally
            {
                PostToUI(delegate
                {
                    isNodeStatusRefreshInProgress = false;
                    RefreshNodeStatusCommand.RaiseCanExecuteChanged();
                });
            }
        }


        private void UpdateSelectedProfilePresentation()
        {
            // 切换日志缓冲区订阅
            if (currentlySubscribedLogBuffer != null)
            {
                currentlySubscribedLogBuffer.Updated -= logBufferUpdatedHandler;
            }
            if (SelectedProfile != null)
            {
                currentlySubscribedLogBuffer = connectionController.GetLogBuffer(SelectedProfile.Id);
            }
            else
            {
                currentlySubscribedLogBuffer = logBuffer;
            }
            currentlySubscribedLogBuffer.Updated += logBufferUpdatedHandler;
            RefreshLogsText();

            SelectedVersionName = SelectedProfile != null ? SelectedProfile.EdgeVersionId : "未选择";
            ResolvedBinaryPath = ResolveSelectedBinaryPath();

            var detectedVersionText = string.Empty;
            VersionInfoModel versionInfo;
            if (SelectedProfile != null && versionInfoById.TryGetValue(SelectedProfile.EdgeVersionId, out versionInfo))
            {
                detectedVersionText = string.IsNullOrEmpty(versionInfo.DetectedVersionText) || versionInfo.DetectedVersionText.Trim().Length == 0
                    ? "未知"
                    : versionInfo.DetectedVersionText;
            }

            ProfileDetailsText = SelectedProfile == null
                ? "请选择一个配置以查看详情。"
                : string.Format("名称：{0}\n社区名：{1}\n超级节点：{2}:{3}\n版本：{4}\n识别到的版本：{5}\n解析路径：{6}\n上次使用时间：{7}",
                    SelectedProfile.Name,
                    SelectedProfile.Community,
                    SelectedProfile.SupernodeHost,
                    SelectedProfile.SupernodePort,
                    SelectedProfile.EdgeVersionId,
                    detectedVersionText,
                    ResolvedBinaryPath,
                    SelectedProfile.LastUsedAt.HasValue ? SelectedProfile.LastUsedAt.Value.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss") : "从未");

            var items = new List<ProfileDetailItem>();
            if (SelectedProfile == null)
            {
                items.Add(new ProfileDetailItem { Name = "提示", Value = "请选择一个配置以查看详情。" });
            }
            else
            {
                items.Add(new ProfileDetailItem { Name = "配置名称", Value = SelectedProfile.Name });
                items.Add(new ProfileDetailItem { Name = "小组 (Community)", Value = SelectedProfile.Community });
                items.Add(new ProfileDetailItem { Name = "超级节点 (Supernode)", Value = string.Format("{0}:{1}", SelectedProfile.SupernodeHost, SelectedProfile.SupernodePort) });
                items.Add(new ProfileDetailItem { Name = "加密方式", Value = string.IsNullOrEmpty(SelectedProfile.EncryptionMode) ? "默认" : SelectedProfile.EncryptionMode });
                items.Add(new ProfileDetailItem { Name = "加密密钥 (Key)", Value = string.IsNullOrEmpty(SelectedProfile.PlaintextKey) ? "<未启用>" : "******" });
                items.Add(new ProfileDetailItem { Name = "本地 IPv4 地址", Value = string.IsNullOrEmpty(SelectedProfile.IPv4AddressWithPrefix) ? "自动挑选 (dhcp)" : SelectedProfile.IPv4AddressWithPrefix });
                items.Add(new ProfileDetailItem { Name = "本地 IPv6 地址", Value = string.IsNullOrEmpty(SelectedProfile.IPv6AddressWithPrefix) ? "<未启用>" : SelectedProfile.IPv6AddressWithPrefix });
                items.Add(new ProfileDetailItem { Name = "MAC 地址", Value = string.IsNullOrEmpty(SelectedProfile.MacAddress) ? "自动挑选" : SelectedProfile.MacAddress });
                items.Add(new ProfileDetailItem { Name = "TAP 适配器名称", Value = string.IsNullOrEmpty(SelectedProfile.TapName) ? "自动挑选" : SelectedProfile.TapName });
                items.Add(new ProfileDetailItem { Name = "允许组播", Value = SelectedProfile.AcceptMulticast ? "允许 (-E)" : "禁止" });
                items.Add(new ProfileDetailItem { Name = "启用路由转发", Value = SelectedProfile.EnableRouting ? "开启 (-r)" : "关闭" });
                items.Add(new ProfileDetailItem { Name = "管理端口 (t)", Value = SelectedProfile.ManagementPort.HasValue ? SelectedProfile.ManagementPort.Value.ToString() : "<未启用>" });
                items.Add(new ProfileDetailItem { Name = "指定 edge 版本", Value = SelectedProfile.EdgeVersionId });
                items.Add(new ProfileDetailItem { Name = "识别到的版本", Value = detectedVersionText });
                items.Add(new ProfileDetailItem { Name = "解析的可执行路径", Value = ResolvedBinaryPath });
                items.Add(new ProfileDetailItem { Name = "上次使用时间", Value = SelectedProfile.LastUsedAt.HasValue ? SelectedProfile.LastUsedAt.Value.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss") : "从未" });
                if (!string.IsNullOrEmpty(SelectedProfile.ExtraArgs))
                {
                    items.Add(new ProfileDetailItem { Name = "附加自定义参数", Value = SelectedProfile.ExtraArgs });
                }
            }
            ProfileDetailsItems = items;

            // 切换配置时从该配置的 Context 恢复节点状态面板
            if (SelectedProfile == null)
            {
                NodeStatusTargetText = "localhost:<未选择>";
                NodeStatusRefreshState = "未刷新";
                NodeStatusLastRefreshText = "从未";
                NodeStatusText = "请选择一个配置以查看节点状态。";
            }
            else
            {
                if (SelectedProfile.ManagementPort.HasValue && SelectedProfile.ManagementPort.Value > 0 && SelectedProfile.ManagementPort.Value <= 65535)
                {
                    NodeStatusTargetText = string.Format("localhost:{0}", SelectedProfile.ManagementPort.Value);
                }
                else
                {
                    NodeStatusTargetText = "localhost:<未设置>";
                }

                ProfileRuntimeContext ctx;
                if (profileContexts.TryGetValue(SelectedProfile.Id, out ctx))
                {
                    NodeStatusRefreshState = ctx.NodeStatusRefreshState;
                    NodeStatusLastRefreshText = ctx.NodeStatusLastRefreshText;
                    NodeStatusText = ctx.NodeStatusText;
                }
                else
                {
                    NodeStatusRefreshState = "未刷新";
                    NodeStatusLastRefreshText = "从未";
                    NodeStatusText = "打开\u201c节点状态\u201d标签页后将自动刷新。";
                }
            }
        }

        private string ResolveSelectedBinaryPath()
        {
            if (SelectedProfile == null || StringUtils.IsNullOrWhiteSpace(SelectedProfile.EdgeVersionId))
            {
                return "<未解析到 edge.exe>";
            }

            var versions = versionInfoById.Values.ToList();
            var resolution = edgeBinaryResolver.Resolve(rootPath, SelectedProfile.EdgeVersionId, versions);
            return resolution.Found
                ? resolution.ExecutablePath
                : "<所选版本未解析到可执行文件>";
        }

        private void RefreshDiagnostics()
        {
            Diagnostics.Clear();

            var profile = SelectedProfile;
            if (profile == null)
            {
                return;
            }

            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    var results = diagnosticsService.RunQuick(profile);
                    PostToUI(delegate
                    {
                        if (SelectedProfile != profile)
                        {
                            return;
                        }
                        Diagnostics.Clear();
                        foreach (var result in results)
                        {
                            Diagnostics.Add(new DiagnosticItemViewModel
                            {
                                Title = result.Title,
                                Status = result.Status,
                                Reason = result.Reason,
                                Suggestion = result.Suggestion,
                            });
                        }
                    });
                }
                catch
                {
                }
            });
        }

        private void ApplyConnectionState()
        {
            PostToUI(delegate
            {
                if (SelectedProfile != null)
                {
                    CurrentStatus = connectionController.GetStatus(SelectedProfile.Id);
                }
                else
                {
                    CurrentStatus = "idle";
                }

                // 一次加锁获取所有正在运行的配置 ID，避免循环中多次加锁
                var runningIds = connectionController.GetRunningProfileIds();
                var activeNames = new List<string>();
                foreach (var p in Profiles)
                {
                    if (runningIds.Contains(p.Id))
                    {
                        activeNames.Add(p.Name);
                    }
                }
                ActiveProfileName = activeNames.Count > 0 ? string.Join(", ", activeNames.ToArray()) : "无";

                if (CurrentStatus == "error")
                {
                    // 将错误摘要写入选中配置的上下文
                    if (SelectedProfile != null)
                    {
                        var ctx = GetOrCreateContext(SelectedProfile.Id);
                        ctx.StatusSummary = string.Format("配置 {0} 的 edge 进程异常退出，请检查日志和诊断信息。", SelectedProfile.Name);
                        StatusSummary = ctx.StatusSummary;
                    }
                    else
                    {
                        StatusSummary = "edge 进程异常退出，请检查日志和诊断信息。";
                    }
                    RefreshDiagnostics();
                }

                StatusChangedToken = Guid.NewGuid();
                OnPropertyChanged("CurrentStatusDisplay");
                OnPropertyChanged("ActiveProfileId");
                RaiseCommandStates();
            });
        }

        private static string ToStatusDisplayText(string status)
        {
            switch (status)
            {
                case "idle": return "空闲";
                case "validating": return "校验中";
                case "starting": return "启动中";
                case "running": return "运行中";
                case "stopping": return "停止中";
                case "restarting": return "重连中";
                case "error": return "错误";
                default: return status;
            }
        }

        private void AppendLog(string level, string message)
        {
            // 写入全局日志（保持向后兼容）
            logBuffer.Append(level, message);
        }

        private void AppendProfileLog(Guid profileId, string level, string message)
        {
            connectionController.GetLogBuffer(profileId).Append(level, message);
        }

        private void RefreshLogsText()
        {
            // 显示当前订阅的（即选中配置的）日志缓冲区内容
            // Render() 内部加锁，可在任意线程安全调用；只 PostToUI 一次，避免双重 Dispatcher 入队
            var buf = currentlySubscribedLogBuffer ?? logBuffer;
            var rendered = buf.Render();
            PostToUI(delegate { LogsText = rendered; });
        }

        private void RaiseCommandStates()
        {
            EditProfileCommand.RaiseCanExecuteChanged();
            DeleteProfileCommand.RaiseCanExecuteChanged();
            ConnectSelectedCommand.RaiseCanExecuteChanged();
            DisconnectCommand.RaiseCanExecuteChanged();
            ReconnectCommand.RaiseCanExecuteChanged();
            RefreshNodeStatusCommand.RaiseCanExecuteChanged();
        }

        private void RefreshProfileList()
        {
            if (SelectedProfile == null) return;
            var index = Profiles.IndexOf(SelectedProfile);
            if (index >= 0)
            {
                Profiles[index] = SelectedProfile;
                SelectedProfile = Profiles[index];
            }
        }

        private bool SetField<T>(ref T field, T value, string propertyName)
        {
            return SetField(ref field, value, propertyName, false);
        }

        private bool SetField<T>(ref T field, T value, string propertyName, bool notifyTray)
        {
            if (EqualityComparer<T>.Default.Equals(field, value))
            {
                return false;
            }

            field = value;
            OnPropertyChanged(propertyName);

            if (notifyTray)
            {
                var handler = TrayStateChanged;
                if (handler != null)
                {
                    handler(this, EventArgs.Empty);
                }
            }

            return true;
        }

        private void OnPropertyChanged(string propertyName)
        {
            var handler = PropertyChanged;
            if (handler != null)
            {
                handler(this, new PropertyChangedEventArgs(propertyName));
            }
        }



        private void PostToUI(Action action)
        {
            var app = System.Windows.Application.Current;
            if (app != null && app.Dispatcher != null)
            {
                if (app.Dispatcher.Thread == System.Threading.Thread.CurrentThread)
                {
                    action();
                }
                else
                {
                    app.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Normal, action);
                }
            }
            else if (synchronizationContext != null)
            {
                synchronizationContext.Post(delegate { action(); }, null);
            }
            else
            {
                action();
            }
        }
    }

    public sealed class ProfileDetailItem
    {
        public string Name { get; set; }
        public string Value { get; set; }
    }
}
