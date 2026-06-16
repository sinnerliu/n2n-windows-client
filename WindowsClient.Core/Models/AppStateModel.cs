using System;

namespace WindowsClient.Core.Models
{
    /// <summary>
    /// 应用程序状态模型。
    /// </summary>
    public sealed class AppStateModel
    {
        public AppStateModel()
        {
            LastActiveTab = "Logs";
        }

        public Guid? SelectedProfileId { get; set; }

        public string LastActiveTab { get; set; }

        public bool StartMinimizedToTray { get; set; }
    }
}
