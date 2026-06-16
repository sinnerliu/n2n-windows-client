using System;
using WindowsClient.Core.Models;

namespace WindowsClient.Core.Interfaces
{
    /// <summary>
    /// 连接控制器接口，管理 edge 进程的启动、停止和重启。
    /// </summary>
    public interface IConnectionController
    {
        event EventHandler StateChanged;

        ConnectionRuntimeState State { get; }

        void Start(ProfileModel profile, bool replaceActive);

        void Start(ProfileModel profile, EdgeCommandModel command, bool replaceActive);

        void Stop(Guid profileId);

        /// <summary>
        /// 停止所有活动中的连接，用于程序退出时清理。
        /// </summary>
        void StopAll();

        void Restart(ProfileModel profile);

        /// <summary>
        /// 通知控制器清除内部版本信息缓存，下次 Start() 时重新扫描文件系统。
        /// </summary>
        void InvalidateVersionCache();


        string GetStatus(Guid profileId);

        /// <summary>
        /// 一次加锁返回所有状态为 "running" 的配置 ID，避免调用方循环多次加锁。
        /// </summary>
        System.Collections.Generic.IList<Guid> GetRunningProfileIds();

        ILogBuffer GetLogBuffer(Guid profileId);
    }
}
