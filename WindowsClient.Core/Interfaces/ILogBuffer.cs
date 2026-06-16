using System;
using System.Collections.Generic;
using WindowsClient.Core.Models;

namespace WindowsClient.Core.Interfaces
{
    /// <summary>
    /// 日志缓冲区接口，用于存储和管理日志条目。
    /// </summary>
    public interface ILogBuffer
    {
        event EventHandler Updated;

        IList<LogEntry> Entries { get; }

        void Append(string level, string message);

        void Clear();

        string Render();
    }
}
