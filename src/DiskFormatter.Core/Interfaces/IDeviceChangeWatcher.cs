using System;

namespace DiskFormatter.Core.Interfaces
{
    /// <summary>
    /// Monitora eventos de conexão e desconexão (hot-swap) de dispositivos de armazenamento no sistema.
    /// </summary>
    public interface IDeviceChangeWatcher : IDisposable
    {
        event EventHandler? DevicesChanged;
        void Start();
        void StopMonitoring();
    }
}
