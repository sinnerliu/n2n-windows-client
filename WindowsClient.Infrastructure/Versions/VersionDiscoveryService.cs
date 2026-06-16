using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using WindowsClient.Core.Interfaces;
using WindowsClient.Core.Models;
using WindowsClient.Infrastructure.Processes;

namespace WindowsClient.Infrastructure.Versions
{
    public sealed class VersionDiscoveryService : IVersionDiscoveryService
    {
        private readonly string rootPath;
        private readonly EdgeProcessProbe probe;

        public VersionDiscoveryService(string rootPath, EdgeProcessProbe probe)
        {
            this.rootPath = rootPath;
            this.probe = probe;
        }

        public IList<VersionInfoModel> Discover()
        {
            var results = new List<VersionInfoModel>();
            var binDir = Path.Combine(rootPath, "bin");

            // v2 版本
            var v2Path = Path.Combine(binDir, "edge-v2.exe");
            if (File.Exists(v2Path))
            {
                var model = new VersionInfoModel
                {
                    Id = "v2",
                    DisplayName = "v2",
                    RelativePath = GetRelativePath(rootPath, v2Path),
                    IsValid = true,
                    IsAmbiguous = false
                };

                if (probe != null)
                {
                    var probeResult = probe.Probe(v2Path);
                    model.IsValid = probeResult.IsValid;
                    model.DetectedVersionText = probeResult.VersionText;
                    model.LastScanError = probeResult.Error;
                }

                results.Add(model);
            }

            // v26 版本
            var v26Path = Path.Combine(binDir, "edge-v26.exe");
            if (File.Exists(v26Path))
            {
                var model = new VersionInfoModel
                {
                    Id = "v26",
                    DisplayName = "v26",
                    RelativePath = GetRelativePath(rootPath, v26Path),
                    IsValid = true,
                    IsAmbiguous = false
                };

                if (probe != null)
                {
                    var probeResult = probe.Probe(v26Path);
                    model.IsValid = probeResult.IsValid;
                    model.DetectedVersionText = probeResult.VersionText;
                    model.LastScanError = probeResult.Error;
                }

                results.Add(model);
            }

            return results;
        }

        private static string GetRelativePath(string relativeTo, string path)
        {
            if (!relativeTo.EndsWith(Path.DirectorySeparatorChar.ToString()) && !relativeTo.EndsWith(Path.AltDirectorySeparatorChar.ToString()))
            {
                relativeTo += Path.DirectorySeparatorChar;
            }
            if (path.StartsWith(relativeTo, StringComparison.OrdinalIgnoreCase))
            {
                return path.Substring(relativeTo.Length);
            }
            return path;
        }
    }
}
