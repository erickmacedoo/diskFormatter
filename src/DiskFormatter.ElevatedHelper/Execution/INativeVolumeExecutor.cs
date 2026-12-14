using DiskFormatter.Core.Enums;
using DiskFormatter.Core.Models;

namespace DiskFormatter.ElevatedHelper.Execution
{
    /// <summary>
    /// Abstração das chamadas nativas do Windows (P/Invoke, WMI Win32_Volume e DiskPart)
    /// para permitir testes unitários isolados do ElevatedOperationHandler.
    /// </summary>
    public interface INativeVolumeExecutor
    {
        HelperExitCode RenameVolumeLabel(string driveLetter, string newLabel);

        HelperExitCode FormatMountedVolume(
            string driveLetter,
            FileSystemType fileSystem,
            bool quickFormat,
            string label);

        HelperExitCode InitializeAndFormatRawDisk(
            int diskIndex,
            FileSystemType fileSystem,
            bool quickFormat,
            string label);
    }
}
