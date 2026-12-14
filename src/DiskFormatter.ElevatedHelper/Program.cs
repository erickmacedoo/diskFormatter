using System;
using DiskFormatter.Core.Models;
using DiskFormatter.ElevatedHelper.Execution;
using DiskFormatter.Infrastructure.Storage;

namespace DiskFormatter.ElevatedHelper
{
    /// <summary>
    /// Executor CLI isolado para operações que exigem privilégios elevados sob demanda (UAC).
    /// </summary>
    internal static class Program
    {
        private static int Main(string[] args)
        {
            try
            {
                var handler = new ElevatedOperationHandler(
                    new WmiDiskDiscoveryService(),
                    new WindowsNativeVolumeExecutor());

                HelperExitCode exitCode = handler.ExecuteAsync(args).GetAwaiter().GetResult();
                return (int)exitCode;
            }
            catch (UnauthorizedAccessException)
            {
                return (int)HelperExitCode.AccessDenied;
            }
            catch
            {
                return (int)HelperExitCode.NativeOperationFailed;
            }
        }
    }
}
