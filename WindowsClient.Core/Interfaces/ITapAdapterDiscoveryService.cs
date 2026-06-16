using System.Collections.Generic;
using WindowsClient.Core.Models;

namespace WindowsClient.Core.Interfaces
{
    /// <summary>
    /// TAP 网络适配器发现服务接口。
    /// </summary>
    public interface ITapAdapterDiscoveryService
    {
        IList<TapAdapterInfo> Discover();
    }
}
