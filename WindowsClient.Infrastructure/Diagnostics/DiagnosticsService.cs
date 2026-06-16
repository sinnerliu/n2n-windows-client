using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using WindowsClient.Core.Interfaces;
using WindowsClient.Core.Models;
using WindowsClient.Core.Utils;
using WindowsClient.Infrastructure.Versions;

namespace WindowsClient.Infrastructure.Diagnostics
{
    public sealed class DiagnosticsService : IDiagnosticsService
    {
        private readonly string rootPath;
        private readonly IVersionDiscoveryService versionDiscoveryService;
        private readonly IEdgeBinaryResolver edgeBinaryResolver;

        public DiagnosticsService(string rootPath)
            : this(rootPath, new VersionDiscoveryService(rootPath, null), new EdgeBinaryResolver())
        {
        }

        internal DiagnosticsService(
            string rootPath,
            IVersionDiscoveryService versionDiscoveryService,
            IEdgeBinaryResolver edgeBinaryResolver)
        {
            this.rootPath = rootPath;
            this.versionDiscoveryService = versionDiscoveryService;
            this.edgeBinaryResolver = edgeBinaryResolver;
        }

        private IList<VersionInfoModel> cachedVersions;

        public IList<DiagnosticResult> RunQuick(ProfileModel profile)
        {
            var results = new List<DiagnosticResult>();
            if (cachedVersions == null)
            {
                cachedVersions = versionDiscoveryService.Discover();
            }

            if (StringUtils.IsNullOrWhiteSpace(profile.EdgeVersionId))
            {
                results.Add(new DiagnosticResult
                {
                    Title = "Edge 版本",
                    Status = "Fail",
                    Reason = "未选择 Edge 版本。",
                    Suggestion = "请先选择可用版本后再连接。",
                });
            }
            else
            {
                results.Add(new DiagnosticResult
                {
                    Title = "Edge 版本",
                    Status = "Pass",
                    Reason = string.Format("已选择版本 {0}。", profile.EdgeVersionId),
                    Suggestion = "无。",
                });
            }

            var resolution = StringUtils.IsNullOrWhiteSpace(profile.EdgeVersionId)
                ? new EdgeBinaryResolution(string.Empty, false, false)
                : edgeBinaryResolver.Resolve(rootPath, profile.EdgeVersionId, cachedVersions);

            if (!resolution.Found || !File.Exists(resolution.ExecutablePath))
            {
                results.Add(new DiagnosticResult
                {
                    Title = "Edge 可执行文件",
                    Status = "Fail",
                    Reason = string.Format("所选版本 {0} 无法解析到实际的 edge.exe。", profile.EdgeVersionId),
                    Suggestion = "请将 edge.exe 放到应用目录下，并选择已识别到的版本。",
                });
            }
            else
            {
                results.Add(new DiagnosticResult
                {
                    Title = "Edge 可执行文件",
                    Status = resolution.IsAmbiguous ? "Warning" : "Pass",
                    Reason = resolution.IsAmbiguous
                        ? string.Format("已找到 edge.exe：{0}，但版本 {1} 存在多个同名二进制文件。", resolution.ExecutablePath, profile.EdgeVersionId)
                        : string.Format("已找到 edge.exe：{0}。", resolution.ExecutablePath),
                    Suggestion = resolution.IsAmbiguous
                        ? "如果需要精确匹配，请移除重复的版本目录。"
                        : "无。",
                });
            }

            if (StringUtils.IsNullOrWhiteSpace(profile.SupernodeHost) || profile.SupernodePort <= 0 || profile.SupernodePort > 65535)
            {
                results.Add(new DiagnosticResult
                {
                    Title = "超级节点",
                    Status = "Fail",
                    Reason = "超级节点地址或端口无效。",
                    Suggestion = "请设置有效的地址和端口。",
                });
            }
            else
            {
                results.Add(new DiagnosticResult
                {
                    Title = "超级节点",
                    Status = "Pass",
                    Reason = string.Format("当前配置为 {0}:{1}。", profile.SupernodeHost, profile.SupernodePort),
                    Suggestion = "无。",
                });
            }

            if (StringUtils.IsNullOrWhiteSpace(profile.TapName))
            {
                results.Add(new DiagnosticResult
                {
                    Title = "TAP 适配器",
                    Status = "Warning",
                    Reason = "未选择 TAP 适配器名称。",
                    Suggestion = "请选择已发现的 TAP 适配器，或手动输入一个名称。",
                });
            }
            else
            {
                results.Add(new DiagnosticResult
                {
                    Title = "TAP 适配器",
                    Status = "Pass",
                    Reason = string.Format("当前使用 TAP 适配器 {0}。", profile.TapName),
                    Suggestion = "无。",
                });
            }

            if (!StringUtils.IsNullOrWhiteSpace(profile.SupernodeHost))
            {
                try
                {
                    var addresses = Dns.GetHostAddresses(profile.SupernodeHost);
                    if (addresses.Length == 0)
                    {
                        results.Add(new DiagnosticResult
                        {
                            Title = "DNS",
                            Status = "Fail",
                            Reason = string.Format("没有为 {0} 解析到任何 IP 地址。", profile.SupernodeHost),
                            Suggestion = "请检查主机名，或直接使用 IP 地址。",
                        });
                    }
                    else
                    {
                        results.Add(new DiagnosticResult
                        {
                            Title = "DNS",
                            Status = "Pass",
                            Reason = string.Format("已将 {0} 解析为 {1} 个地址。", profile.SupernodeHost, addresses.Length),
                            Suggestion = "无。",
                        });
                    }
                }
                catch (Exception ex)
                {
                    results.Add(new DiagnosticResult
                    {
                        Title = "DNS",
                        Status = "Fail",
                        Reason = string.Format("无法解析 {0}：{1}", profile.SupernodeHost, ex.Message),
                        Suggestion = "请检查 DNS 设置，或直接使用 IP 地址。",
                    });
                }
            }

            if (profile.ManagementPort.HasValue && profile.ManagementPort.Value <= 0)
            {
                results.Add(new DiagnosticResult
                {
                    Title = "管理端口",
                    Status = "Fail",
                    Reason = "管理端口必须大于 0。",
                    Suggestion = "请清空该字段，或输入有效端口号。",
                });
            }
            else if (profile.ManagementPort.HasValue && profile.ManagementPort.Value > 65535)
            {
                results.Add(new DiagnosticResult
                {
                    Title = "管理端口",
                    Status = "Fail",
                    Reason = "管理端口必须小于或等于 65535。",
                    Suggestion = "请输入有效范围内的端口号。",
                });
            }
            else if (profile.ManagementPort.HasValue)
            {
                results.Add(new DiagnosticResult
                {
                    Title = "管理端口",
                    Status = "Pass",
                    Reason = string.Format("已配置管理端口 {0}。", profile.ManagementPort.Value),
                    Suggestion = "无。",
                });
            }

            if (StringUtils.IsNullOrWhiteSpace(profile.Community))
            {
                results.Add(new DiagnosticResult
                {
                    Title = "社区名",
                    Status = "Fail",
                    Reason = "缺少社区名。",
                    Suggestion = "请输入社区名。",
                });
            }
            else
            {
                results.Add(new DiagnosticResult
                {
                    Title = "社区名",
                    Status = "Pass",
                    Reason = string.Format("已配置社区名 {0}。", profile.Community),
                    Suggestion = "无。",
                });
            }

            return results;
        }

        public IList<DiagnosticResult> RunFull(ProfileModel profile)
        {
            return RunQuick(profile);
        }

    }
}
