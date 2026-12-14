namespace DiskFormatter.Core.Enums
{
    /// <summary>
    /// Sistemas de arquivos reconhecidos e suportados pelo aplicativo.
    /// </summary>
    public enum FileSystemType
    {
        Unknown = 0,
        Ntfs = 1,
        ExFat = 2,
        Fat32 = 3,
        Refs = 4
    }
}
