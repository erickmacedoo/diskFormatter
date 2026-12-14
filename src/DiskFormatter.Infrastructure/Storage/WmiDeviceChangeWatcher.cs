using System;
using System.Management;
using System.Threading;
using DiskFormatter.Core.Interfaces;

namespace DiskFormatter.Infrastructure.Storage
{
    /// <summary>
    /// Monitora eventos Win32_DeviceChangeEvent (hot-swap) com debounce para atualizar
    /// automaticamente a lista ao conectar ou desconectar discos no Windows 7/10/11.
    /// </summary>
    public sealed class WmiDeviceChangeWatcher : IDeviceChangeWatcher
    {
        private const int DebounceDelayMs = 750;

        private readonly object _syncLock = new object();
        private readonly Timer _debounceTimer;
        private ManagementEventWatcher? _watcher;
        private bool _isRunning;
        private bool _disposed;

        public WmiDeviceChangeWatcher()
        {
            _debounceTimer = new Timer(OnDebounceElapsed, null, Timeout.Infinite, Timeout.Infinite);
        }

        public event EventHandler? DevicesChanged;

        public void Start()
        {
            lock (_syncLock)
            {
                if (_disposed || _isRunning)
                {
                    return;
                }

                try
                {
                    // EventType: 1 = Configuration Changed, 2 = Device Arrival, 3 = Device Removal
                    var query = new WqlEventQuery(
                        "SELECT * FROM Win32_DeviceChangeEvent WHERE EventType = 1 OR EventType = 2 OR EventType = 3");
                    _watcher = new ManagementEventWatcher(query);
                    _watcher.EventArrived += OnDeviceEventArrived;
                    _watcher.Start();
                    _isRunning = true;
                }
                catch
                {
                    CleanupWatcher();
                }
            }
        }

        public void StopMonitoring()
        {
            lock (_syncLock)
            {
                _debounceTimer.Change(Timeout.Infinite, Timeout.Infinite);
                CleanupWatcher();
                _isRunning = false;
            }
        }

        public void Dispose()
        {
            lock (_syncLock)
            {
                if (_disposed)
                {
                    return;
                }

                _disposed = true;
                _debounceTimer.Change(Timeout.Infinite, Timeout.Infinite);
                CleanupWatcher();
                _debounceTimer.Dispose();
                _isRunning = false;
            }
        }

        private void OnDeviceEventArrived(object sender, EventArrivedEventArgs e)
        {
            lock (_syncLock)
            {
                if (_disposed || !_isRunning)
                {
                    return;
                }

                _debounceTimer.Change(DebounceDelayMs, Timeout.Infinite);
            }
        }

        private void OnDebounceElapsed(object? state)
        {
            if (_disposed)
            {
                return;
            }

            DevicesChanged?.Invoke(this, EventArgs.Empty);
        }

        private void CleanupWatcher()
        {
            if (_watcher == null)
            {
                return;
            }

            try
            {
                _watcher.EventArrived -= OnDeviceEventArrived;
                _watcher.Stop();
            }
            catch
            {
                // Ignora falhas de encerramento do watcher WMI ao fechar a aplicação.
            }
            finally
            {
                _watcher.Dispose();
                _watcher = null;
            }
        }
    }
}
