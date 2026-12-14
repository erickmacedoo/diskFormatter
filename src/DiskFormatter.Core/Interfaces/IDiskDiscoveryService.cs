using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using DiskFormatter.Core.Entities;

namespace DiskFormatter.Core.Interfaces
{
    /// <summary>
    /// Serviço de leitura não destrutiva dos discos conectados (executa sem privilégios elevados).
    /// </summary>
    public interface IDiskDiscoveryService
    {
        Task<IReadOnlyList<StorageDevice>> GetConnectedDevicesAsync(CancellationToken cancellationToken = default);
    }
}
