using System.Collections.Generic;
using WindowsClient.Core.Models;

namespace WindowsClient.Core.Interfaces
{
    /// <summary>
    /// 诊断服务接口，提供快速诊断和完整诊断功能。
    /// </summary>
    public interface IDiagnosticsService
    {
        IList<DiagnosticResult> RunQuick(ProfileModel profile);

        IList<DiagnosticResult> RunFull(ProfileModel profile);
    }
}
