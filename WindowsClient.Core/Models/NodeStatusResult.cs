namespace WindowsClient.Core.Models
{
    /// <summary>
    /// 节点状态查询结果。
    /// </summary>
    public sealed class NodeStatusResult
    {
        private readonly bool _succeeded;
        private readonly string _responseText;
        private readonly string _errorMessage;

        public NodeStatusResult(bool succeeded, string responseText, string errorMessage)
        {
            _succeeded = succeeded;
            _responseText = responseText;
            _errorMessage = errorMessage;
        }

        public bool Succeeded { get { return _succeeded; } }

        public string ResponseText { get { return _responseText; } }

        public string ErrorMessage { get { return _errorMessage; } }

        /// <summary>
        /// 创建成功结果。
        /// </summary>
        public static NodeStatusResult Success(string responseText)
        {
            return new NodeStatusResult(true, responseText, null);
        }

        /// <summary>
        /// 创建失败结果。
        /// </summary>
        public static NodeStatusResult Failure(string errorMessage)
        {
            return new NodeStatusResult(false, string.Empty, errorMessage);
        }
    }
}
