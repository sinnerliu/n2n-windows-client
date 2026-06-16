using System;

namespace WindowsClient.Core.Models
{
    /// <summary>
    /// Edge 进程句柄，封装进程 ID 和停止/异常退出回调。
    /// </summary>
    public sealed class EdgeProcessHandle
    {
        private readonly Action _stop;
        private readonly Action<Action<int>> _subscribeUnexpectedExit;

        public EdgeProcessHandle(int processId, Action stop, Action<Action<int>> onUnexpectedExit)
        {
            ProcessId = processId;
            _stop = stop;
            _subscribeUnexpectedExit = onUnexpectedExit ?? delegate { };
        }

        public EdgeProcessHandle(int processId, Action stop)
            : this(processId, stop, null)
        {
        }

        public int ProcessId { get; private set; }

        public void Stop()
        {
            _stop();
        }

        public void RegisterUnexpectedExitHandler(Action<int> handler)
        {
            _subscribeUnexpectedExit(handler);
        }
    }
}
