using System;
using DiskFormatter.Core.Enums;
using DiskFormatter.Core.Models;

namespace DiskFormatter.Core.Validators
{
    /// <summary>
    /// Valida rótulos (apelidos) de volumes contra limites dos sistemas de arquivos e caracteres perigosos.
    /// </summary>
    public static class VolumeLabelValidator
    {
        private const string ForbiddenChars = "\\/:*?\"<>|&;^%$`'";

        public static ValidationResult Validate(
            string? label,
            FileSystemType fileSystem,
            bool allowEmpty = true)
        {
            if (string.IsNullOrEmpty(label))
            {
                return allowEmpty
                    ? ValidationResult.Success()
                    : ValidationResult.Failure("Informe um rótulo válido para o dispositivo.");
            }

            string normalized = label!.Trim();
            if (normalized.Length == 0)
            {
                return allowEmpty
                    ? ValidationResult.Success()
                    : ValidationResult.Failure("O rótulo não pode conter apenas espaços.");
            }

            int maxLength = GetMaxLength(fileSystem);
            if (normalized.Length > maxLength)
            {
                return ValidationResult.Failure(
                    $"O rótulo para {fileSystem} deve ter no máximo {maxLength} caracteres.");
            }

            foreach (char ch in normalized)
            {
                if (char.IsControl(ch))
                {
                    return ValidationResult.Failure("O rótulo não pode conter caracteres de controle.");
                }

                if (ForbiddenChars.IndexOf(ch) >= 0)
                {
                    return ValidationResult.Failure($"O caractere '{ch}' não é permitido no rótulo.");
                }

                if (fileSystem == FileSystemType.Fat32 && ch > 127)
                {
                    return ValidationResult.Failure(
                        "Rótulos FAT32 aceitam apenas caracteres ASCII padrão (sem acentos).");
                }
            }

            return ValidationResult.Success();
        }

        public static int GetMaxLength(FileSystemType fileSystem)
        {
            switch (fileSystem)
            {
                case FileSystemType.Ntfs:
                case FileSystemType.Refs:
                    return 32;
                case FileSystemType.ExFat:
                case FileSystemType.Fat32:
                    return 11;
                default:
                    return 11;
            }
        }
    }
}
