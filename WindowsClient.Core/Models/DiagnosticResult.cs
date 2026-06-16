namespace WindowsClient.Core.Models
{
    /// <summary>
    /// 诊断结果模型。
    /// </summary>
    public sealed class DiagnosticResult
    {
        public DiagnosticResult()
        {
            Title = string.Empty;
            Status = string.Empty;
            Reason = string.Empty;
            Suggestion = string.Empty;
        }

        public string Title { get; set; }

        public string Status { get; set; }

        public string Reason { get; set; }

        public string Suggestion { get; set; }
    }
}
