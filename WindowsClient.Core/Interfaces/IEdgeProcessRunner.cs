using System;
using WindowsClient.Core.Models;

namespace WindowsClient.Core.Interfaces
{
    /// <summary>
    /// Edge 进程运行器接口。
    /// </summary>
    public interface IEdgeProcessRunner
    {
        EdgeProcessHandle Start(EdgeCommandModel command, Action<string, string> onOutput);
    }
}
