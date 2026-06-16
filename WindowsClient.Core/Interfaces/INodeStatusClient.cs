using WindowsClient.Core.Models;

namespace WindowsClient.Core.Interfaces
{
    /// <summary>
    /// 节点状态查询客户端接口。
    /// </summary>
    public interface INodeStatusClient
    {
        NodeStatusResult Query(int managementPort);
    }
}
