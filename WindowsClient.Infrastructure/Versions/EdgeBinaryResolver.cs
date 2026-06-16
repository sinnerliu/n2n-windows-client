using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using WindowsClient.Core.Interfaces;
using WindowsClient.Core.Models;

namespace WindowsClient.Infrastructure.Versions
{
    public sealed class EdgeBinaryResolver : IEdgeBinaryResolver
    {
        public EdgeBinaryResolution Resolve(string runtimeRoot, string versionId, IList<VersionInfoModel> versions)
        {
            var match = versions.FirstOrDefault(version =>
                string.Equals(version.Id, versionId, StringComparison.OrdinalIgnoreCase));

            if (match == null || string.IsNullOrEmpty(match.RelativePath) || match.RelativePath.Trim().Length == 0)
            {
                return new EdgeBinaryResolution(string.Empty, false, false);
            }

            return new EdgeBinaryResolution(
                Path.Combine(runtimeRoot, match.RelativePath),
                true,
                match.IsAmbiguous);
        }
    }
}
