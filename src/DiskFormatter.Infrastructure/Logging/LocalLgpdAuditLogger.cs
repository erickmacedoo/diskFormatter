using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using DiskFormatter.Core.Enums;
using DiskFormatter.Core.Interfaces;
using DiskFormatter.Core.Models;

namespace DiskFormatter.Infrastructure.Logging
{
    /// <summary>
    /// Logger de auditoria estritamente local e anonimizado em formato JSON Lines (.jsonl),
    /// sem dados pessoais (PII) e com eliminação integral sob controle do usuário (LGPD).
    /// </summary>
    public sealed class LocalLgpdAuditLogger : ILgpdAuditLogger, IDisposable
    {
        private readonly string _logFilePath;
        private readonly SemaphoreSlim _syncLock = new SemaphoreSlim(1, 1);

        public LocalLgpdAuditLogger(string? logDirectoryPath = null)
        {
            string baseDir = string.IsNullOrWhiteSpace(logDirectoryPath)
                ? Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "DiskFormatter",
                    "logs")
                : logDirectoryPath!;

            _logFilePath = Path.Combine(baseDir, "audit.jsonl");
        }

        public string LogFilePath => _logFilePath;

        public async Task LogAsync(LgpdAuditEntry entry, CancellationToken cancellationToken = default)
        {
            if (entry == null)
            {
                throw new ArgumentNullException(nameof(entry));
            }

            await _syncLock.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                string? directory = Path.GetDirectoryName(_logFilePath);
                if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                var record = new AuditRecordDto
                {
                    TimestampUtc = entry.TimestampUtc.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture),
                    Action = entry.Action.ToString(),
                    MaskedDeviceId = SanitizeSingleLineToken(entry.MaskedDeviceId, 32, "N/D"),
                    TargetFileSystem = entry.TargetFileSystem.ToString(),
                    Success = entry.Success,
                    SanitizedErrorCode = string.IsNullOrWhiteSpace(entry.SanitizedErrorCode)
                        ? null
                        : SanitizeSingleLineToken(entry.SanitizedErrorCode!, 64, "ERROR")
                };

                string line = SerializeDto(record);
                using (var stream = new FileStream(_logFilePath, FileMode.Append, FileAccess.Write, FileShare.Read))
                using (var writer = new StreamWriter(stream, new UTF8Encoding(false)))
                {
                    await writer.WriteLineAsync(line).ConfigureAwait(false);
                }
            }
            finally
            {
                _syncLock.Release();
            }
        }

        public async Task<IReadOnlyList<LgpdAuditEntry>> GetEntriesAsync(CancellationToken cancellationToken = default)
        {
            await _syncLock.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                if (!File.Exists(_logFilePath))
                {
                    return Array.Empty<LgpdAuditEntry>();
                }

                var entries = new List<LgpdAuditEntry>();
                using (var stream = new FileStream(_logFilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (var reader = new StreamReader(stream, Encoding.UTF8))
                {
                    string? line;
                    while ((line = await reader.ReadLineAsync().ConfigureAwait(false)) != null)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        if (string.IsNullOrWhiteSpace(line))
                        {
                            continue;
                        }

                        LgpdAuditEntry? parsed = TryParseLine(line);
                        if (parsed != null)
                        {
                            entries.Add(parsed);
                        }
                    }
                }

                return entries;
            }
            finally
            {
                _syncLock.Release();
            }
        }

        public async Task ClearAllLogsAsync(CancellationToken cancellationToken = default)
        {
            await _syncLock.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (File.Exists(_logFilePath))
                {
                    File.Delete(_logFilePath);
                }
            }
            finally
            {
                _syncLock.Release();
            }
        }

        public void Dispose()
        {
            _syncLock.Dispose();
        }

        private static string SanitizeSingleLineToken(string value, int maxLength, string fallback)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return fallback;
            }

            string cleaned = value.Replace("\r", string.Empty).Replace("\n", string.Empty).Trim();
            if (cleaned.Length == 0)
            {
                return fallback;
            }

            return cleaned.Length > maxLength ? cleaned.Substring(0, maxLength) : cleaned;
        }

        private static string SerializeDto(AuditRecordDto dto)
        {
            var serializer = new DataContractJsonSerializer(typeof(AuditRecordDto));
            using (var ms = new MemoryStream())
            {
                serializer.WriteObject(ms, dto);
                return Encoding.UTF8.GetString(ms.ToArray());
            }
        }

        private static LgpdAuditEntry? TryParseLine(string line)
        {
            try
            {
                var serializer = new DataContractJsonSerializer(typeof(AuditRecordDto));
                byte[] bytes = Encoding.UTF8.GetBytes(line);
                using (var ms = new MemoryStream(bytes))
                {
                    if (!(serializer.ReadObject(ms) is AuditRecordDto dto))
                    {
                        return null;
                    }

                    DateTime timestamp = DateTime.TryParse(
                        dto.TimestampUtc,
                        CultureInfo.InvariantCulture,
                        DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal,
                        out DateTime parsedDate)
                        ? parsedDate
                        : DateTime.UtcNow;

                    AuditActionType action = Enum.TryParse(dto.Action, true, out AuditActionType parsedAction)
                        ? parsedAction
                        : AuditActionType.RenameLabel;

                    FileSystemType fileSystem = Enum.TryParse(dto.TargetFileSystem, true, out FileSystemType parsedFs)
                        ? parsedFs
                        : FileSystemType.Unknown;

                    return new LgpdAuditEntry(
                        timestamp,
                        action,
                        dto.MaskedDeviceId ?? "N/D",
                        fileSystem,
                        dto.Success,
                        dto.SanitizedErrorCode);
                }
            }
            catch
            {
                return null;
            }
        }

        [DataContract]
        private sealed class AuditRecordDto
        {
            [DataMember(Name = "timestampUtc", Order = 1)]
            public string? TimestampUtc { get; set; }

            [DataMember(Name = "action", Order = 2)]
            public string? Action { get; set; }

            [DataMember(Name = "maskedDeviceId", Order = 3)]
            public string? MaskedDeviceId { get; set; }

            [DataMember(Name = "targetFileSystem", Order = 4)]
            public string? TargetFileSystem { get; set; }

            [DataMember(Name = "success", Order = 5)]
            public bool Success { get; set; }

            [DataMember(Name = "sanitizedErrorCode", Order = 6, EmitDefaultValue = false)]
            public string? SanitizedErrorCode { get; set; }
        }
    }
}
