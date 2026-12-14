using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using DiskFormatter.Core.Models;

namespace DiskFormatter.Core.Interfaces
{
    /// <summary>
    /// Serviço de auditoria local anonimizada conforme LGPD, com direito de consulta e eliminação pelo titular.
    /// </summary>
    public interface ILgpdAuditLogger
    {
        Task LogAsync(LgpdAuditEntry entry, CancellationToken cancellationToken = default);
        Task<IReadOnlyList<LgpdAuditEntry>> GetEntriesAsync(CancellationToken cancellationToken = default);
        Task ClearAllLogsAsync(CancellationToken cancellationToken = default);
    }
}
