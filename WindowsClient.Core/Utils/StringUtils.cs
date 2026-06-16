using System;

namespace WindowsClient.Core.Utils
{
    /// <summary>
    /// 字符串公用工具类。
    /// </summary>
    public static class StringUtils
    {
        /// <summary>
        /// 指示指定的字符串是 null、空还是仅由空白字符组成。
        /// 采用无内存分配的字符扫描实现。
        /// </summary>
        public static bool IsNullOrWhiteSpace(string value)
        {
            if (value == null)
            {
                return true;
            }
            for (int i = 0; i < value.Length; i++)
            {
                if (!char.IsWhiteSpace(value[i]))
                {
                    return false;
                }
            }
            return true;
        }
    }
}
