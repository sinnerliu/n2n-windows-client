namespace WindowsClient.Core.Models
{
    /// <summary>
    /// TAP 网络适配器信息。
    /// </summary>
    public sealed class TapAdapterInfo
    {
        public TapAdapterInfo()
        {
            Name = string.Empty;
            Description = string.Empty;
        }

        public string Name { get; set; }

        public string Description { get; set; }
    }
}
