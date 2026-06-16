using System.Collections.Generic;
using WindowsClient.Core.Models;

namespace WindowsClient.Core.Interfaces
{
    /// <summary>
    /// Edge 二进制文件解析器接口。
    /// </summary>
    public interface IEdgeBinaryResolver
    {
        EdgeBinaryResolution Resolve(string runtimeRoot, string versionId, IList<VersionInfoModel> versions);
    }

    /// <summary>
    /// Edge 二进制文件解析结果。
    /// </summary>
    public sealed class EdgeBinaryResolution
    {
        private readonly string _executablePath;
        private readonly bool _found;
        private readonly bool _isAmbiguous;

        public EdgeBinaryResolution(string executablePath, bool found, bool isAmbiguous)
        {
            _executablePath = executablePath;
            _found = found;
            _isAmbiguous = isAmbiguous;
        }

        public string ExecutablePath { get { return _executablePath; } }

        public bool Found { get { return _found; } }

        public bool IsAmbiguous { get { return _isAmbiguous; } }
    }
}
