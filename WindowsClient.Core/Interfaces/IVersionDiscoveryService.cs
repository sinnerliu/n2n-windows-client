using System.Collections.Generic;
using WindowsClient.Core.Models;

namespace WindowsClient.Core.Interfaces
{
    /// <summary>
    /// Edge 版本发现服务接口。
    /// </summary>
    public interface IVersionDiscoveryService
    {
        IList<VersionInfoModel> Discover();
    }
}
