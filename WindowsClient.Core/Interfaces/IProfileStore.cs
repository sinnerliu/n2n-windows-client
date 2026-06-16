using WindowsClient.Core.Models;

namespace WindowsClient.Core.Interfaces
{
    /// <summary>
    /// 配置文件存储接口，负责配置的加载和保存。
    /// </summary>
    public interface IProfileStore
    {
        ClientConfigModel Load();

        void Save(ClientConfigModel config);
    }
}
