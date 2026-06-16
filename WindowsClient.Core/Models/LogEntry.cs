using System;

namespace WindowsClient.Core.Models
{
    /// <summary>
    /// 日志条目模型。
    /// </summary>
    public sealed class LogEntry
    {
        public LogEntry()
        {
            Timestamp = DateTime.UtcNow;
            Level = "Info";
            Message = string.Empty;
        }

        /// <summary>
        /// 日志时间戳（UTC）。
        /// 注意：.NET 3.5 不支持 DateTimeOffset，使用 DateTime 替代。
        /// </summary>
        public DateTime Timestamp { get; set; }

        public string Level { get; set; }

        public string Message { get; set; }
    }
}
