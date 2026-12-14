namespace DiskFormatter.Core.Models
{
    /// <summary>
    /// Solicitação validada para alteração de rótulo (apelido) de um volume.
    /// </summary>
    public sealed class RenameLabelRequest
    {
        public RenameLabelRequest(int diskIndex, string targetVolume, string newLabel)
        {
            DiskIndex = diskIndex;
            TargetVolume = targetVolume;
            NewLabel = newLabel;
        }

        public int DiskIndex { get; }
        public string TargetVolume { get; }
        public string NewLabel { get; }
    }
}
