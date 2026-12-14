namespace DiskFormatter.Core.Models
{
    /// <summary>
    /// Códigos de saída padronizados entre DiskFormatter.ElevatedHelper e UacElevatedDiskOperations,
    /// permitindo feedback detalhado sem redirecionar stdout/stderr durante elevação UAC.
    /// </summary>
    public enum HelperExitCode
    {
        Success = 0,
        InvalidArguments = 2,
        MissingTargetVolume = 3,
        OperatingSystemDiskBlocked = 4,
        InvalidLabel = 5,
        DeviceOrVolumeNotFound = 6,
        VolumeInUseOrLocked = 7,
        Fat32VolumeTooLarge = 8,
        UnsupportedFileSystem = 9,
        AccessDenied = 10,
        NativeOperationFailed = 11
    }

    public static class HelperExitCodeMapper
    {
        public static string ToFriendlyMessage(int exitCode)
        {
            switch ((HelperExitCode)exitCode)
            {
                case HelperExitCode.Success:
                    return "Operação concluída com sucesso.";
                case HelperExitCode.InvalidArguments:
                    return "Parâmetros inválidos enviados ao módulo elevado.";
                case HelperExitCode.MissingTargetVolume:
                    return "Volume ou disco de destino não informado.";
                case HelperExitCode.OperatingSystemDiskBlocked:
                    return "Operação bloqueada: o armazenamento do Sistema Operacional é protegido.";
                case HelperExitCode.InvalidLabel:
                    return "O rótulo informado é inválido para o sistema de arquivos selecionado.";
                case HelperExitCode.DeviceOrVolumeNotFound:
                    return "Dispositivo ou volume não localizado no sistema.";
                case HelperExitCode.VolumeInUseOrLocked:
                    return "O volume está em uso por outro processo. Feche pastas ou programas abertos nele e tente novamente.";
                case HelperExitCode.Fat32VolumeTooLarge:
                    return "O Windows não permite formatar volumes maiores que 32 GB em FAT32 nativamente. Escolha exFAT ou NTFS.";
                case HelperExitCode.UnsupportedFileSystem:
                    return "Sistema de arquivos não suportado para este dispositivo.";
                case HelperExitCode.AccessDenied:
                    return "Acesso negado ao dispositivo de armazenamento.";
                default:
                    return $"Falha na operação de disco (código técnico: {exitCode}).";
            }
        }
    }
}
