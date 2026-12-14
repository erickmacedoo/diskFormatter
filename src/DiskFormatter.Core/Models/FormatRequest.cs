using DiskFormatter.Core.Enums;

namespace DiskFormatter.Core.Models
{
    /// <summary>
    /// Solicitação validada para formatação de dispositivo ou volume.
    /// </summary>
    public sealed class FormatRequest
    {
        public FormatRequest(
            int diskIndex,
            string targetVolume,
            FileSystemType targetFileSystem,
            string newLabel,
            FormatMode mode,
            string confirmationText)
        {
            DiskIndex = diskIndex;
            TargetVolume = targetVolume;
            TargetFileSystem = targetFileSystem;
            NewLabel = newLabel;
            Mode = mode;
            ConfirmationText = confirmationText;
        }

        public int DiskIndex { get; }
        public string TargetVolume { get; }
        public FileSystemType TargetFileSystem { get; }
        public string NewLabel { get; }
        public FormatMode Mode { get; }
        public string ConfirmationText { get; }
    }
}
