using System.Collections.Generic;

namespace WindowsClient.Core.Models
{
    /// <summary>
    /// 客户端配置模型，包含所有配置文件和应用状态。
    /// </summary>
    public sealed class ClientConfigModel
    {
        public ClientConfigModel()
        {
            Profiles = new List<ProfileModel>();
            AppState = new AppStateModel();
        }

        public List<ProfileModel> Profiles { get; set; }

        public AppStateModel AppState { get; set; }
    }
}
