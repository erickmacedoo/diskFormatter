using System;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace DiskFormatter.Core.Security
{
    /// <summary>
    /// Utilitário de anonimização e mascaramento de identificadores em conformidade com a LGPD.
    /// </summary>
    public static class DataMaskingHelper
    {
        /// <summary>
        /// Converte um número de série de hardware em identificador pseudonimizado via SHA-256 truncado,
        /// impedindo a exposição do serial bruto em logs locais ou relatórios.
        /// </summary>
        public static string MaskSerial(string? rawSerial)
        {
            if (string.IsNullOrWhiteSpace(rawSerial))
            {
                return "ID-ANONIMO";
            }

            string normalized = rawSerial!.Trim();
            using (SHA256 sha256 = SHA256.Create())
            {
                byte[] hash = sha256.ComputeHash(Encoding.UTF8.GetBytes(normalized));
                var builder = new StringBuilder("ID-", 11);
                for (int i = 0; i < 4; i++)
                {
                    builder.Append(hash[i].ToString("X2", CultureInfo.InvariantCulture));
                }

                return builder.ToString();
            }
        }
    }
}
