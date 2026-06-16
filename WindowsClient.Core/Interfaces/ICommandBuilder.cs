using WindowsClient.Core.Models;

namespace WindowsClient.Core.Interfaces
{
    /// <summary>
    /// 构建 edge 命令行参数的接口。
    /// </summary>
    public interface ICommandBuilder
    {
        EdgeCommandModel Build(ProfileModel profile, string resolvedEdgePath);
    }
}
