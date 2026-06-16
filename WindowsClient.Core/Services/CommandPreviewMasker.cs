namespace WindowsClient.Core.Services
{
    /// <summary>
    /// 命令预览脱敏工具，用于隐藏敏感信息。
    /// </summary>
    public sealed class CommandPreviewMasker
    {
        /// <summary>
        /// 将预览字符串中的敏感内容替换为 ***。
        /// </summary>
        public string MaskSecret(string preview, string secret)
        {
            if (string.IsNullOrEmpty(secret))
            {
                return preview;
            }
            // .NET 3.5 的 string.Replace(string, string) 默认使用序数比较，
            // 等同于原始代码中的 StringComparison.Ordinal 行为。
            return preview.Replace(secret, "***");
        }
    }
}
