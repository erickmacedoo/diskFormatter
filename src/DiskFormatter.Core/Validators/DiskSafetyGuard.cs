using System;
using System.IO;
using System.Linq;
using DiskFormatter.Core.Entities;
using DiskFormatter.Core.Enums;
using DiskFormatter.Core.Models;

namespace DiskFormatter.Core.Validators
{
    /// <summary>
    /// Guardião central de segurança contra alteração ou formatação acidental do disco do Sistema Operacional.
    /// </summary>
    public static class DiskSafetyGuard
    {
        public static ValidationResult ValidateDeviceMutable(StorageDevice? device, string? targetVolume)
        {
            if (device == null)
            {
                return ValidationResult.Failure("Dispositivo de armazenamento não selecionado.");
            }

            if (device.ContainsOperatingSystem || device.IsProtected)
            {
                return ValidationResult.Failure(
                    "Operação bloqueada: o armazenamento do Sistema Operacional é protegido.");
            }

            string normalizedTarget = NormalizeDriveToken(targetVolume);
            string osRoot = NormalizeDriveToken(Path.GetPathRoot(Environment.SystemDirectory));

            if (!string.IsNullOrEmpty(normalizedTarget) &&
                string.Equals(normalizedTarget, osRoot, StringComparison.OrdinalIgnoreCase))
            {
                return ValidationResult.Failure(
                    "Operação bloqueada: a unidade informada pertence ao Sistema Operacional.");
            }

            if (!string.IsNullOrEmpty(normalizedTarget))
            {
                PartitionInfo? matchingPartition = device.Partitions.FirstOrDefault(p =>
                    string.Equals(NormalizeDriveToken(p.DriveLetter), normalizedTarget, StringComparison.OrdinalIgnoreCase));

                if (matchingPartition != null && (matchingPartition.IsBootOrOsVolume || matchingPartition.IsSystemReserved))
                {
                    return ValidationResult.Failure(
                        "Operação bloqueada: partições de boot ou reservadas pelo sistema são somente leitura.");
                }
            }

            return ValidationResult.Success();
        }

        /// <summary>
        /// Valida alteração de rótulo (apelido): permite renomear volumes montados inclusive do disco
        /// do Sistema Operacional, mantendo bloqueadas partições ocultas/reservadas pelo sistema.
        /// </summary>
        public static ValidationResult ValidateLabelMutable(StorageDevice? device, string? targetVolume)
        {
            if (device == null)
            {
                return ValidationResult.Failure("Dispositivo de armazenamento não selecionado.");
            }

            string normalizedTarget = NormalizeDriveToken(targetVolume);
            if (string.IsNullOrEmpty(normalizedTarget) ||
                normalizedTarget.Length != 1 ||
                !char.IsLetter(normalizedTarget[0]))
            {
                return ValidationResult.Failure(
                    "Para adicionar um rótulo sem formatar, o disco precisa possuir uma unidade montada (ex.: C:, D:).");
            }

            PartitionInfo? matchingPartition = device.Partitions.FirstOrDefault(p =>
                string.Equals(NormalizeDriveToken(p.DriveLetter), normalizedTarget, StringComparison.OrdinalIgnoreCase));

            if (matchingPartition != null && matchingPartition.IsSystemReserved)
            {
                return ValidationResult.Failure(
                    "Operação bloqueada: partições ocultas reservadas pelo sistema não podem ser renomeadas.");
            }

            return ValidationResult.Success();
        }

        public static ValidationResult ValidateFormatRequest(StorageDevice? device, FormatRequest? request)
        {
            if (request == null)
            {
                return ValidationResult.Failure("Solicitação de formatação inválida.");
            }

            ValidationResult deviceValidation = ValidateDeviceMutable(device, request.TargetVolume);
            if (!deviceValidation.IsValid)
            {
                return deviceValidation;
            }

            if (request.TargetFileSystem != FileSystemType.Ntfs &&
                request.TargetFileSystem != FileSystemType.ExFat &&
                request.TargetFileSystem != FileSystemType.Fat32)
            {
                return ValidationResult.Failure("Sistema de arquivos de destino não suportado para formatação.");
            }

            ValidationResult labelValidation = VolumeLabelValidator.Validate(
                request.NewLabel,
                request.TargetFileSystem,
                allowEmpty: true);

            if (!labelValidation.IsValid)
            {
                return labelValidation;
            }

            if (!MatchesDoubleConfirmation(device!, request))
            {
                return ValidationResult.Failure(
                    $"Confirmação dupla inválida. Digite '{GetExpectedConfirmationToken(device!, request.TargetVolume)}' para prosseguir.");
            }

            return ValidationResult.Success();
        }

        public static string GetExpectedConfirmationToken(StorageDevice device, string? targetVolume)
        {
            if (!string.IsNullOrWhiteSpace(device.CurrentLabel))
            {
                return device.CurrentLabel.Trim();
            }

            string normalizedTarget = NormalizeDriveToken(targetVolume);
            if (!string.IsNullOrEmpty(normalizedTarget))
            {
                return normalizedTarget + ":";
            }

            return $"DISCO {device.DiskIndex}";
        }

        private static bool MatchesDoubleConfirmation(StorageDevice device, FormatRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.ConfirmationText))
            {
                return false;
            }

            string provided = request.ConfirmationText.Trim();
            string expected = GetExpectedConfirmationToken(device, request.TargetVolume);
            if (string.Equals(provided, expected, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            string diskToken = $"DISCO {device.DiskIndex}";
            return string.Equals(provided, diskToken, StringComparison.OrdinalIgnoreCase);
        }

        private static string NormalizeDriveToken(string? volume)
        {
            if (string.IsNullOrWhiteSpace(volume))
            {
                return string.Empty;
            }

            return volume!.Trim().TrimEnd('\\', '/').TrimEnd(':').ToUpperInvariant();
        }
    }
}
