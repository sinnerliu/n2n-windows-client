using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.NetworkInformation;
using WindowsClient.Core.Interfaces;
using WindowsClient.Core.Models;

namespace WindowsClient.Infrastructure.Networking
{
    public sealed class TapAdapterDiscoveryService : ITapAdapterDiscoveryService
    {
        public IList<TapAdapterInfo> Discover()
        {
            var adapters = NetworkInterface.GetAllNetworkInterfaces()
                .Select(networkInterface => new TapAdapterInfo
                {
                    Name = networkInterface.Name,
                    Description = networkInterface.Description,
                });

            return FilterTapAdapters(adapters).ToList();
        }

        public static IEnumerable<TapAdapterInfo> FilterTapAdapters(IEnumerable<TapAdapterInfo> adapters)
        {
            return adapters.Where(adapter =>
                adapter.Name.IndexOf("tap", StringComparison.OrdinalIgnoreCase) >= 0 ||
                adapter.Description.IndexOf("tap", StringComparison.OrdinalIgnoreCase) >= 0 ||
                adapter.Description.IndexOf("openvpn", StringComparison.OrdinalIgnoreCase) >= 0);
        }
    }
}
