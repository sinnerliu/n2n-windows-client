using System;
using System.Collections.Generic;
using System.Linq;
using WindowsClient.Core.Interfaces;
using WindowsClient.Core.Models;
using WindowsClient.Core.Utils;
using WindowsClient.Core.Services;

namespace WindowsClient.Infrastructure.Processes
{
    public sealed class CommandBuilder : ICommandBuilder
    {
        private readonly CommandPreviewMasker masker = new CommandPreviewMasker();

        public EdgeCommandModel Build(ProfileModel profile, string resolvedEdgePath)
        {
            var args = new List<string>();

            if (!StringUtils.IsNullOrWhiteSpace(profile.TapName))
            {
                args.AddRange(new[] { "-d", profile.TapName });
            }

            if (!StringUtils.IsNullOrWhiteSpace(profile.Community))
            {
                args.AddRange(new[] { "-c", profile.Community });
            }

            var isV26 = profile.EdgeVersionId != null && profile.EdgeVersionId.IndexOf("v26", StringComparison.OrdinalIgnoreCase) >= 0;

            if (isV26)
            {
                var mode = profile.EncryptionMode;
                if (StringUtils.IsNullOrWhiteSpace(mode))
                {
                    mode = "2";
                }
                else if (mode.StartsWith("B", StringComparison.OrdinalIgnoreCase) && mode.Length > 1)
                {
                    mode = mode.Substring(1);
                }
                args.AddRange(new[] { "-B", mode });
            }
            else
            {
                var mode = profile.EncryptionMode;
                if (StringUtils.IsNullOrWhiteSpace(mode))
                {
                    mode = "A2";
                }
                args.Add("-" + mode);
            }

            if (!StringUtils.IsNullOrWhiteSpace(profile.PlaintextKey))
            {
                args.AddRange(new[] { "-k", profile.PlaintextKey });
            }

            if (!StringUtils.IsNullOrWhiteSpace(profile.IPv4AddressWithPrefix))
            {
                args.AddRange(new[] { "-a", profile.IPv4AddressWithPrefix });
            }

            if (isV26 && !StringUtils.IsNullOrWhiteSpace(profile.IPv6AddressWithPrefix))
            {
                args.AddRange(new[] { "-A", profile.IPv6AddressWithPrefix });
            }

            if (!StringUtils.IsNullOrWhiteSpace(profile.MacAddress))
            {
                args.AddRange(new[] { "-m", profile.MacAddress });
            }

            if (!StringUtils.IsNullOrWhiteSpace(profile.SupernodeHost) && profile.SupernodePort > 0)
            {
                args.AddRange(new[] { "-l", string.Format("{0}:{1}", profile.SupernodeHost, profile.SupernodePort) });
            }

            if (isV26)
            {
                if (string.Equals(profile.ResolutionMode, "ipv4", StringComparison.OrdinalIgnoreCase))
                {
                    args.Add("-4");
                }
                else if (string.Equals(profile.ResolutionMode, "ipv6", StringComparison.OrdinalIgnoreCase))
                {
                    args.Add("-6");
                }
            }

            if (profile.AcceptMulticast)
            {
                args.Add("-E");
            }

            if (profile.EnableRouting)
            {
                args.Add("-r");
            }

            if (profile.ManagementPort.HasValue && profile.ManagementPort.Value > 0)
            {
                args.AddRange(new[] { "-t", profile.ManagementPort.Value.ToString() });
            }

            if (!StringUtils.IsNullOrWhiteSpace(profile.ExtraArgs))
            {
                var parts = profile.ExtraArgs.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                foreach (var part in parts)
                {
                    var trimmed = part.Trim();
                    if (trimmed.Length > 0)
                    {
                        args.Add(trimmed);
                    }
                }
            }

            var previewList = new List<string>();
            previewList.Add(resolvedEdgePath);
            previewList.AddRange(args);
            var rawPreview = string.Join(" ", previewList.ToArray());

            return new EdgeCommandModel
            {
                ExecutablePath = resolvedEdgePath,
                Arguments = args,
                RawPreview = rawPreview,
                MaskedPreview = masker.MaskSecret(rawPreview, profile.PlaintextKey),
            };
        }

    }
}
