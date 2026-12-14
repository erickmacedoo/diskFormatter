using System.Threading;
using System.Threading.Tasks;
using DiskFormatter.Core.Entities;
using DiskFormatter.Core.Models;

namespace DiskFormatter.Core.Interfaces
{
    /// <summary>
    /// Contrato para operações de escrita em disco executadas com elevação UAC sob demanda.
    /// </summary>
    public interface IElevatedDiskOperations
    {
        Task<OperationResult> RenameLabelAsync(
            StorageDevice targetDevice,
            RenameLabelRequest request,
            CancellationToken cancellationToken = default);

        Task<OperationResult> FormatVolumeAsync(
            StorageDevice targetDevice,
            FormatRequest request,
            CancellationToken cancellationToken = default);
    }
}
