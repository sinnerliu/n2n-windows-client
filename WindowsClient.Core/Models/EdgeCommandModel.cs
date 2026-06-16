using System.Collections.Generic;

namespace WindowsClient.Core.Models
{
    /// <summary>
    /// Edge 命令模型，包含可执行路径和参数。
    /// </summary>
    public sealed class EdgeCommandModel
    {
        public EdgeCommandModel()
        {
            ExecutablePath = string.Empty;
            Arguments = new List<string>();
            RawPreview = string.Empty;
            MaskedPreview = string.Empty;
        }

        public string ExecutablePath { get; set; }

        public List<string> Arguments { get; set; }

        public string RawPreview { get; set; }

        public string MaskedPreview { get; set; }
    }
}
