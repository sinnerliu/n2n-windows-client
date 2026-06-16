using System;

namespace WindowsClient.Core.Models
{
    /// <summary>
    /// 连接运行时状态模型。
    /// </summary>
    public sealed class ConnectionRuntimeState
    {
        public ConnectionRuntimeState()
        {
            Status = "idle";
        }

        public Guid? SelectedProfileId { get; set; }

        public Guid? ActiveProfileId { get; set; }

        public Guid? PendingProfileId { get; set; }

        public string Status { get; set; }
    }
}
