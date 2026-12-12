using System.Security.Cryptography;
using System.Text;

namespace LocalPasswordVault.Services
{
    /// <summary>
    /// DPAPI（CurrentUser 作用域）加解密封装，仅存储服务使用，界面层不直接接触 DPAPI。
    /// </summary>
    public static class DpapiProtector
    {
        public static byte[] Protect(string plainText)
        {
            var bytes = Encoding.UTF8.GetBytes(plainText ?? string.Empty);
            try
            {
                return ProtectedData.Protect(bytes, null, DataProtectionScope.CurrentUser);
            }
            finally
            {
                // 编码后的明文副本用完即擦除，避免托管堆上多留一份密码
                CryptographicOperations.ZeroMemory(bytes);
            }
        }

        public static string Unprotect(byte[] cipher)
        {
            var bytes = ProtectedData.Unprotect(cipher, null, DataProtectionScope.CurrentUser);
            try
            {
                return Encoding.UTF8.GetString(bytes);
            }
            finally
            {
                // 托管字符串无法可靠擦除，但至少擦除解密得到的 byte[]
                CryptographicOperations.ZeroMemory(bytes);
            }
        }
    }
}
