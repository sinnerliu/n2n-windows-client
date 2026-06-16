using System;

namespace WindowsClient.Core.Models
{
    /// <summary>
    /// 连接配置文件模型。
    /// </summary>
    public sealed class ProfileModel
    {
        public ProfileModel()
        {
            Id = Guid.NewGuid();
            Name = string.Empty;
            Description = string.Empty;
            EdgeVersionId = string.Empty;
            SupernodeHost = string.Empty;
            Community = string.Empty;
            ResolutionMode = "auto";
            TapName = string.Empty;
            IPv4AddressWithPrefix = string.Empty;
            IPv6AddressWithPrefix = string.Empty;
            MacAddress = string.Empty;
            EncryptionMode = string.Empty;
            PlaintextKey = string.Empty;
            ExtraArgs = string.Empty;
        }

        public Guid Id { get; set; }

        public string Name { get; set; }

        public string Description { get; set; }

        public string EdgeVersionId { get; set; }

        public string SupernodeHost { get; set; }

        public int SupernodePort { get; set; }

        public string Community { get; set; }

        public string ResolutionMode { get; set; }

        public string TapName { get; set; }

        public string IPv4AddressWithPrefix { get; set; }

        public string IPv6AddressWithPrefix { get; set; }

        public string MacAddress { get; set; }

        public string EncryptionMode { get; set; }

        public string PlaintextKey { get; set; }

        public bool AcceptMulticast { get; set; }

        public bool EnableRouting { get; set; }

        public int? ManagementPort { get; set; }

        public string ExtraArgs { get; set; }

        /// <summary>
        /// 最后使用时间（UTC）。
        /// 注意：.NET 3.5 使用 Nullable&lt;DateTime&gt; 替代 DateTimeOffset?。
        /// </summary>
        public DateTime? LastUsedAt { get; set; }
    }
}
