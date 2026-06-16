using System;
using System.Collections.Generic;
using System.Linq;
using WindowsClient.Core.Interfaces;
using WindowsClient.Core.Models;

namespace WindowsClient.Infrastructure.Logging
{
    public sealed class InMemoryLogBuffer : ILogBuffer
    {
        private readonly List<LogEntry> entries = new List<LogEntry>();
        private readonly object syncRoot = new object();

        public event EventHandler Updated;

        public IList<LogEntry> Entries
        {
            get
            {
                lock (syncRoot)
                {
                    return new List<LogEntry>(entries);
                }
            }
        }

        public void Append(string level, string message)
        {
            lock (syncRoot)
            {
                entries.Add(new LogEntry
                {
                    Level = level,
                    Message = message,
                });
            }

            var handler = Updated;
            if (handler != null)
            {
                handler(this, EventArgs.Empty);
            }
        }

        public void Clear()
        {
            lock (syncRoot)
            {
                entries.Clear();
            }

            var handler = Updated;
            if (handler != null)
            {
                handler(this, EventArgs.Empty);
            }
        }

        public string Render()
        {
            lock (syncRoot)
            {
                var sb = new System.Text.StringBuilder();
                for (int i = 0; i < entries.Count; i++)
                {
                    if (i > 0)
                    {
                        sb.Append(Environment.NewLine);
                    }
                    var entry = entries[i];
                    sb.AppendFormat("[{0:HH:mm:ss}] {1}: {2}", entry.Timestamp.ToLocalTime(), entry.Level, entry.Message);
                }
                return sb.ToString();
            }
        }
    }
}
