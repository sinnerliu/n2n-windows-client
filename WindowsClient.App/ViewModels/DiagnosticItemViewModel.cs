namespace WindowsClient.App.ViewModels
{
    public sealed class DiagnosticItemViewModel
    {
        public DiagnosticItemViewModel()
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
