namespace WindowsClient.Core.Models
{
    /// <summary>
    /// Edge 版本信息模型。
    /// </summary>
    public sealed class VersionInfoModel
    {
        public VersionInfoModel()
        {
            Id = string.Empty;
            DisplayName = string.Empty;
            RelativePath = string.Empty;
            DetectedVersionText = string.Empty;
            LastScanError = string.Empty;
        }

        public string Id { get; set; }

        public string DisplayName { get; set; }

        public string RelativePath { get; set; }

        public string DetectedVersionText { get; set; }

        public bool IsValid { get; set; }

        public string LastScanError { get; set; }

        public bool IsAmbiguous { get; set; }
    }
}
