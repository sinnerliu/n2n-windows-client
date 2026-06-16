using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Collections.ObjectModel;
using System.Linq;
using WindowsClient.Core.Interfaces;
using WindowsClient.Core.Models;
using WindowsClient.Core.Utils;
using WindowsClient.Infrastructure.Diagnostics;
using WindowsClient.Infrastructure.Processes;
using WindowsClient.Infrastructure.Versions;

namespace WindowsClient.App.ViewModels
{
    public sealed class ProfileWizardViewModel : INotifyPropertyChanged
    {
        private int currentStep;
        private string profileName = string.Empty;
        private string edgeVersionId = string.Empty;
        private string supernodeHost = string.Empty;
        private int supernodePort = 1234;
        private int? managementPort = 5664;
        private string community = string.Empty;
        private string resolutionMode = "auto";
        private string tapName = string.Empty;
        private string ipv4AddressWithPrefix = string.Empty;
        private string ipv6AddressWithPrefix = string.Empty;
        private string macAddress = string.Empty;
        private string plaintextKey = string.Empty;
        private string extraArgs = string.Empty;
        private string encryptionMode = string.Empty;
        private List<EncryptionModeOption> availableEncryptionModes = new List<EncryptionModeOption>();
        private bool acceptMulticast;
        private bool enableRouting;
        private string commandPreview = string.Empty;
        private bool isInitializing;
        private readonly IDiagnosticsService diagnosticsService;
        private readonly ICommandBuilder commandBuilder;
        private readonly string rootPath;
        private readonly IVersionDiscoveryService versionDiscoveryService;
        private readonly IEdgeBinaryResolver edgeBinaryResolver;

        private readonly string[] steps = new[]
        {
            "基础连接",
            "网络接口",
            "安全与高级选项",
            "命令预览"
        };

        private readonly IList<string> availableResolutionModes = new List<string>(new[]
        {
            "auto",
            "ipv4",
            "ipv6"
        });

        public ProfileWizardViewModel(ProfileModel existingProfile, IList<string> availableVersions)
            : this(existingProfile, availableVersions, null, null)
        {
        }

        public ProfileWizardViewModel(ProfileModel existingProfile, IList<string> availableVersions, IList<TapAdapterInfo> availableTapAdapters, string rootPath)
        {
            AvailableVersions = availableVersions;
            AvailableTapAdapters = new ObservableCollection<TapAdapterInfo>(availableTapAdapters ?? new TapAdapterInfo[0]);
            this.rootPath = rootPath ?? AppDomain.CurrentDomain.BaseDirectory;
            diagnosticsService = new DiagnosticsService(this.rootPath);
            commandBuilder = new CommandBuilder();
            versionDiscoveryService = new VersionDiscoveryService(this.rootPath, null);
            edgeBinaryResolver = new EdgeBinaryResolver();

            if (existingProfile == null)
            {
                UpdateEncryptionModesForVersion(EdgeVersionId);
                EncryptionMode = (EdgeVersionId != null && EdgeVersionId.IndexOf("v26", StringComparison.OrdinalIgnoreCase) >= 0) ? "B2" : "A2";
                managementPort = (EdgeVersionId != null && EdgeVersionId.IndexOf("v26", StringComparison.OrdinalIgnoreCase) >= 0) ? 5664 : 5644;
                RefreshComputedOutputs();
                return;
            }

            isInitializing = true;
            Profile = existingProfile;
            ProfileName = existingProfile.Name;
            EdgeVersionId = existingProfile.EdgeVersionId; // 这里触发的 set 会更新 availableEncryptionModes
            SupernodeHost = existingProfile.SupernodeHost;
            SupernodePort = existingProfile.SupernodePort;
            ManagementPort = existingProfile.ManagementPort ?? ((EdgeVersionId != null && EdgeVersionId.IndexOf("v26", StringComparison.OrdinalIgnoreCase) >= 0) ? 5664 : 5644);
            Community = existingProfile.Community;
            ResolutionMode = existingProfile.ResolutionMode;
            TapName = existingProfile.TapName;
            IPv4AddressWithPrefix = existingProfile.IPv4AddressWithPrefix;
            IPv6AddressWithPrefix = existingProfile.IPv6AddressWithPrefix;
            MacAddress = existingProfile.MacAddress;
            PlaintextKey = existingProfile.PlaintextKey;
            ExtraArgs = existingProfile.ExtraArgs;
            AcceptMulticast = existingProfile.AcceptMulticast;
            EnableRouting = existingProfile.EnableRouting;

            // 初始化加密方式
            var encMode = existingProfile.EncryptionMode;
            var isV26 = EdgeVersionId != null && EdgeVersionId.IndexOf("v26", StringComparison.OrdinalIgnoreCase) >= 0;
            if (string.IsNullOrEmpty(encMode))
            {
                encMode = isV26 ? "B2" : "A2";
            }
            else
            {
                if (isV26 && encMode.StartsWith("A"))
                {
                    if (encMode == "A1") encMode = "B1";
                    else if (encMode == "A2") encMode = "B2";
                    else if (encMode == "A3") encMode = "B3";
                    else if (encMode == "A5") encMode = "B5";
                    else encMode = "B2";
                }
                else if (!isV26 && encMode.StartsWith("B"))
                {
                    if (encMode == "B1") encMode = "A1";
                    else if (encMode == "B2") encMode = "A2";
                    else if (encMode == "B3") encMode = "A3";
                    else if (encMode == "B5") encMode = "A5";
                    else encMode = "A2";
                }
            }
            encryptionMode = encMode;

            isInitializing = false;
            RefreshComputedOutputs();
        }

        public event PropertyChangedEventHandler PropertyChanged;

        public ProfileModel Profile { get; private set; }

        public IList<string> AvailableVersions { get; private set; }

        public ObservableCollection<TapAdapterInfo> AvailableTapAdapters { get; private set; }

        public int CurrentStep
        {
            get { return currentStep; }
            set
            {
                if (currentStep == value)
                {
                    return;
                }

                currentStep = value;
                var handler = PropertyChanged;
                if (handler != null)
                {
                    handler(this, new PropertyChangedEventArgs("CurrentStep"));
                }
            }
        }

        public string[] Steps
        {
            get { return steps; }
        }

        public IList<string> AvailableResolutionModes
        {
            get { return availableResolutionModes; }
        }

        public string ProfileName
        {
            get { return profileName; }
            set { SetField(ref profileName, value, "ProfileName"); }
        }

        public string EdgeVersionId
        {
            get { return edgeVersionId; }
            set
            {
                if (edgeVersionId != value)
                {
                    UpdateEncryptionModesForVersion(value);
                    UpdateConfigOptionsForVersion(value);
                    SetField(ref edgeVersionId, value, "EdgeVersionId");
                }
            }
        }

        public bool IsIPv6Supported
        {
            get { return edgeVersionId != null && edgeVersionId.IndexOf("v26", StringComparison.OrdinalIgnoreCase) >= 0; }
        }

        public bool IsResolutionModeSupported
        {
            get { return edgeVersionId != null && edgeVersionId.IndexOf("v26", StringComparison.OrdinalIgnoreCase) >= 0; }
        }

        public string EncryptionMode
        {
            get { return encryptionMode; }
            set { SetField(ref encryptionMode, value, "EncryptionMode"); }
        }

        public List<EncryptionModeOption> AvailableEncryptionModes
        {
            get { return availableEncryptionModes; }
        }

        public string SupernodeHost
        {
            get { return supernodeHost; }
            set { SetField(ref supernodeHost, value, "SupernodeHost"); }
        }

        public int SupernodePort
        {
            get { return supernodePort; }
            set { SetField(ref supernodePort, value, "SupernodePort"); }
        }

        public int? ManagementPort
        {
            get { return managementPort; }
            set { SetField(ref managementPort, value, "ManagementPort"); }
        }

        public string Community
        {
            get { return community; }
            set { SetField(ref community, value, "Community"); }
        }

        public string ResolutionMode
        {
            get { return resolutionMode; }
            set { SetField(ref resolutionMode, value, "ResolutionMode"); }
        }

        public string TapName
        {
            get { return tapName; }
            set { SetField(ref tapName, value, "TapName"); }
        }

        public string IPv4AddressWithPrefix
        {
            get { return ipv4AddressWithPrefix; }
            set { SetField(ref ipv4AddressWithPrefix, value, "IPv4AddressWithPrefix"); }
        }

        public string IPv6AddressWithPrefix
        {
            get { return ipv6AddressWithPrefix; }
            set { SetField(ref ipv6AddressWithPrefix, value, "IPv6AddressWithPrefix"); }
        }

        public string MacAddress
        {
            get { return macAddress; }
            set { SetField(ref macAddress, value, "MacAddress"); }
        }

        public string PlaintextKey
        {
            get { return plaintextKey; }
            set { SetField(ref plaintextKey, value, "PlaintextKey"); }
        }

        public string ExtraArgs
        {
            get { return extraArgs; }
            set { SetField(ref extraArgs, value, "ExtraArgs"); }
        }

        public bool AcceptMulticast
        {
            get { return acceptMulticast; }
            set { SetField(ref acceptMulticast, value, "AcceptMulticast"); }
        }

        public bool EnableRouting
        {
            get { return enableRouting; }
            set { SetField(ref enableRouting, value, "EnableRouting"); }
        }

        public string CommandPreview
        {
            get { return commandPreview; }
            private set { SetField(ref commandPreview, value, "CommandPreview", false); }
        }

        public string PlaintextKeyWarning
        {
            get { return "警告：明文密钥会保存在本地配置文件中。"; }
        }

        public ProfileModel BuildProfile()
        {
            var profile = isInitializing ? new ProfileModel() : Profile ?? new ProfileModel();
            profile.Name = ProfileName;
            profile.EdgeVersionId = EdgeVersionId;
            profile.SupernodeHost = SupernodeHost;
            profile.SupernodePort = SupernodePort;
            profile.ManagementPort = ManagementPort ?? 5664;
            profile.Community = Community;
            profile.ResolutionMode = ResolutionMode;
            profile.TapName = TapName;
            profile.IPv4AddressWithPrefix = IPv4AddressWithPrefix;
            profile.IPv6AddressWithPrefix = IPv6AddressWithPrefix;
            profile.MacAddress = MacAddress;
            profile.PlaintextKey = PlaintextKey;
            profile.ExtraArgs = ExtraArgs;
            profile.EncryptionMode = EncryptionMode;
            profile.AcceptMulticast = AcceptMulticast;
            profile.EnableRouting = EnableRouting;
            return profile;
        }

        private void SetField<T>(ref T field, T value, string propertyName)
        {
            SetField(ref field, value, propertyName, true);
        }

        private void SetField<T>(ref T field, T value, string propertyName, bool refreshComputed)
        {
            if (EqualityComparer<T>.Default.Equals(field, value))
            {
                return;
            }

            field = value;
            var handler = PropertyChanged;
            if (handler != null)
            {
                handler(this, new PropertyChangedEventArgs(propertyName));
            }

            if (refreshComputed)
            {
                RefreshComputedOutputs();
            }
        }

        private void RefreshComputedOutputs()
        {
            var profile = BuildProfile();
            var resolvedPath = ResolveBinaryPath(profile);

            var command = commandBuilder.Build(profile, resolvedPath);
            CommandPreview = command.MaskedPreview;
        }

        private IList<VersionInfoModel> cachedVersions;

        private string ResolveBinaryPath(ProfileModel profile)
        {
            if (StringUtils.IsNullOrWhiteSpace(profile.EdgeVersionId))
            {
                return "<未解析到 edge.exe>";
            }

            if (cachedVersions == null)
            {
                cachedVersions = versionDiscoveryService.Discover();
            }
            var resolution = edgeBinaryResolver.Resolve(rootPath, profile.EdgeVersionId, cachedVersions);
            return resolution.Found
                ? resolution.ExecutablePath
                : "<所选版本未解析到可执行文件>";
        }


        private void UpdateEncryptionModesForVersion(string versionId)
        {
            var isV26 = versionId != null && versionId.IndexOf("v26", StringComparison.OrdinalIgnoreCase) >= 0;

            var modes = new List<EncryptionModeOption>();
            if (isV26)
            {
                modes.Add(new EncryptionModeOption { Mode = "B1", DisplayName = "B1 - 禁用加密" });
                modes.Add(new EncryptionModeOption { Mode = "B2", DisplayName = "B2 - Twofish" });
                modes.Add(new EncryptionModeOption { Mode = "B3", DisplayName = "B3 - AES-CBC" });
                modes.Add(new EncryptionModeOption { Mode = "B4", DisplayName = "B4 - ChaCha20" });
                modes.Add(new EncryptionModeOption { Mode = "B5", DisplayName = "B5 - Speck" });
            }
            else
            {
                modes.Add(new EncryptionModeOption { Mode = "A1", DisplayName = "A1 - 禁用加密" });
                modes.Add(new EncryptionModeOption { Mode = "A2", DisplayName = "A2 - Twofish" });
                modes.Add(new EncryptionModeOption { Mode = "A3", DisplayName = "A3 - AES-CBC" });
                modes.Add(new EncryptionModeOption { Mode = "A5", DisplayName = "A5 - Speck-CTR" });
            }

            availableEncryptionModes = modes;
            var handler = PropertyChanged;
            if (handler != null)
            {
                handler(this, new PropertyChangedEventArgs("AvailableEncryptionModes"));
            }

            if (!isInitializing)
            {
                var currentMode = encryptionMode;
                string targetMode = null;

                if (isV26)
                {
                    if (currentMode == "A1") targetMode = "B1";
                    else if (currentMode == "A2") targetMode = "B2";
                    else if (currentMode == "A3") targetMode = "B3";
                    else if (currentMode == "A5") targetMode = "B5";
                    else targetMode = "B2";
                }
                else
                {
                    if (currentMode == "B1") targetMode = "A1";
                    else if (currentMode == "B2") targetMode = "A2";
                    else if (currentMode == "B3") targetMode = "A3";
                    else if (currentMode == "B5") targetMode = "A5";
                    else targetMode = "A2";
                }

                EncryptionMode = targetMode;
            }
        }

        private void UpdateConfigOptionsForVersion(string versionId)
        {
            var isV26 = versionId != null && versionId.IndexOf("v26", StringComparison.OrdinalIgnoreCase) >= 0;

            var handler = PropertyChanged;
            if (handler != null)
            {
                handler(this, new PropertyChangedEventArgs("IsIPv6Supported"));
                handler(this, new PropertyChangedEventArgs("IsResolutionModeSupported"));
            }

            if (!isInitializing)
            {
                if (isV26 && ManagementPort == 5644)
                {
                    ManagementPort = 5664;
                }
                else if (!isV26 && ManagementPort == 5664)
                {
                    ManagementPort = 5644;
                }
            }
        }
    }

    public sealed class EncryptionModeOption
    {
        public string Mode { get; set; }
        public string DisplayName { get; set; }
    }
}
