using System;
using DiskFormatter.Core.Enums;

namespace DiskFormatter.Core.Models
{
    /// <summary>
    /// Entrada de auditoria local anonimizada em conformidade com a LGPD (sem PII ou serial bruto).
    /// </summary>
    public sealed class LgpdAuditEntry
    {
        public LgpdAuditEntry(
            DateTime timestampUtc,
            AuditActionType action,
            string maskedDeviceId,
            FileSystemType targetFileSystem,
            bool success,
            string? sanitizedErrorCode = null)
        {
            TimestampUtc = timestampUtc;
            Action = action;
            MaskedDeviceId = string.IsNullOrWhiteSpace(maskedDeviceId) ? "N/D" : maskedDeviceId;
            TargetFileSystem = targetFileSystem;
            Success = success;
            SanitizedErrorCode = sanitizedErrorCode;
        }

        public DateTime TimestampUtc { get; }
        public AuditActionType Action { get; }
        public string MaskedDeviceId { get; }
        public FileSystemType TargetFileSystem { get; }
        public bool Success { get; }
        public string? SanitizedErrorCode { get; }
    }
}
