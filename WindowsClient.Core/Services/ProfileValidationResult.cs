using System.Collections.Generic;

namespace WindowsClient.Core.Services
{
    /// <summary>
    /// 配置文件验证结果。
    /// </summary>
    public sealed class ProfileValidationResult
    {
        public ProfileValidationResult()
        {
            Errors = new List<ProfileValidationError>();
        }

        public List<ProfileValidationError> Errors { get; private set; }

        public bool IsValid
        {
            get { return Errors.Count == 0; }
        }
    }

    /// <summary>
    /// 配置文件验证错误。
    /// </summary>
    public sealed class ProfileValidationError
    {
        public string Code { get; set; }

        public string Message { get; set; }
    }
}
