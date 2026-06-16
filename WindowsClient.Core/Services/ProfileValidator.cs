using System;
using System.Collections.Generic;
using System.Linq;
using WindowsClient.Core.Models;
using WindowsClient.Core.Utils;

namespace WindowsClient.Core.Services
{
    /// <summary>
    /// 配置文件验证器，检查配置文件的必填字段和唯一性。
    /// </summary>
    public sealed class ProfileValidator
    {
        public ProfileValidationResult Validate(ProfileModel profile, IEnumerable<string> existingNames)
        {
            var result = new ProfileValidationResult();

            if (StringUtils.IsNullOrWhiteSpace(profile.Name))
            {
                result.Errors.Add(new ProfileValidationError { Code = "Profile.Name.Required", Message = "Profile name is required." });
            }

            if (StringUtils.IsNullOrWhiteSpace(profile.EdgeVersionId))
            {
                result.Errors.Add(new ProfileValidationError { Code = "Profile.EdgeVersion.Required", Message = "Edge version is required." });
            }

            if (!StringUtils.IsNullOrWhiteSpace(profile.Name) &&
                existingNames.Any(n => string.Equals(n, profile.Name, StringComparison.OrdinalIgnoreCase)))
            {
                result.Errors.Add(new ProfileValidationError { Code = "Profile.Name.Duplicate", Message = "Profile name must be unique." });
            }

            if (StringUtils.IsNullOrWhiteSpace(profile.SupernodeHost))
            {
                result.Errors.Add(new ProfileValidationError { Code = "Profile.Supernode.Required", Message = "Supernode host is required." });
            }

            if (profile.SupernodePort <= 0 || profile.SupernodePort > 65535)
            {
                result.Errors.Add(new ProfileValidationError { Code = "Profile.SupernodePort.Invalid", Message = "Supernode port must be between 1 and 65535." });
            }

            if (StringUtils.IsNullOrWhiteSpace(profile.Community))
            {
                result.Errors.Add(new ProfileValidationError { Code = "Profile.Community.Required", Message = "Community is required." });
            }

            return result;
        }
    }
}
