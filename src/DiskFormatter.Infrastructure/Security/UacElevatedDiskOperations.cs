using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using DiskFormatter.Core.Entities;
using DiskFormatter.Core.Enums;
using DiskFormatter.Core.Interfaces;
using DiskFormatter.Core.Models;
using DiskFormatter.Core.Validators;

namespace DiskFormatter.Infrastructure.Security
{
    /// <summary>
    /// Orquestra a execução privilegiada sob demanda acionando DiskFormatter.ElevatedHelper.exe via UAC (runas),
    /// sem bloquear a thread de interface durante formatações totais.
    /// </summary>
    public sealed class UacElevatedDiskOperations : IElevatedDiskOperations
    {
        private readonly ILgpdAuditLogger _auditLogger;
        private readonly string _helperExecutablePath;

        public UacElevatedDiskOperations(ILgpdAuditLogger auditLogger, string? helperExecutablePath = null)
        {
            _auditLogger = auditLogger ?? throw new ArgumentNullException(nameof(auditLogger));
            _helperExecutablePath = string.IsNullOrWhiteSpace(helperExecutablePath)
                ? Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "DiskFormatter.ElevatedHelper.exe")
                : helperExecutablePath!;
        }

        public async Task<OperationResult> RenameLabelAsync(
            StorageDevice targetDevice,
            RenameLabelRequest request,
            CancellationToken cancellationToken = default)
        {
            ValidationResult safety = DiskSafetyGuard.ValidateLabelMutable(targetDevice, request?.TargetVolume);
            if (!safety.IsValid)
            {
                return OperationResult.Fail(safety.ErrorMessage!, "SAFETY_BLOCKED");
            }

            if (request == null)
            {
                return OperationResult.Fail("Solicitação de rótulo inválida.", "INVALID_REQUEST");
            }

            FileSystemType targetFileSystem = ResolveTargetPartitionFileSystem(targetDevice, request.TargetVolume);
            ValidationResult labelValidation = VolumeLabelValidator.Validate(
                request.NewLabel,
                targetFileSystem,
                allowEmpty: true);

            if (!labelValidation.IsValid)
            {
                return OperationResult.Fail(labelValidation.ErrorMessage!, "INVALID_LABEL");
            }

            string args = BuildRenameArguments(request);
            OperationResult execResult = await RunHelperElevatedAsync(args, cancellationToken).ConfigureAwait(false);

            await _auditLogger.LogAsync(
                new LgpdAuditEntry(
                    DateTime.UtcNow,
                    AuditActionType.RenameLabel,
                    targetDevice.MaskedSerial,
                    targetFileSystem,
                    execResult.IsSuccess,
                    execResult.ErrorCode),
                cancellationToken).ConfigureAwait(false);

            return execResult;
        }

        public async Task<OperationResult> FormatVolumeAsync(
            StorageDevice targetDevice,
            FormatRequest request,
            CancellationToken cancellationToken = default)
        {
            ValidationResult validation = DiskSafetyGuard.ValidateFormatRequest(targetDevice, request);
            if (!validation.IsValid)
            {
                return OperationResult.Fail(validation.ErrorMessage!, "SAFETY_BLOCKED");
            }

            string args = BuildFormatArguments(request);
            OperationResult execResult = await RunHelperElevatedAsync(args, cancellationToken).ConfigureAwait(false);

            AuditActionType action = request.Mode == FormatMode.Quick
                ? AuditActionType.QuickFormat
                : AuditActionType.FullFormat;

            await _auditLogger.LogAsync(
                new LgpdAuditEntry(
                    DateTime.UtcNow,
                    action,
                    targetDevice.MaskedSerial,
                    request.TargetFileSystem,
                    execResult.IsSuccess,
                    execResult.ErrorCode),
                cancellationToken).ConfigureAwait(false);

            return execResult;
        }

        public static string BuildRenameArguments(RenameLabelRequest request)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            string safeVolume = EnsureSafeCliValue(request.TargetVolume, nameof(request.TargetVolume));
            string safeLabel = EnsureSafeCliValue(request.NewLabel?.Trim() ?? string.Empty, nameof(request.NewLabel));
            return $"--action rename-label --disk {request.DiskIndex} --volume \"{safeVolume}\" --label \"{safeLabel}\"";
        }

        public static string BuildFormatArguments(FormatRequest request)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            string modeFlag = request.Mode == FormatMode.Quick ? "quick" : "full";
            string safeVolume = EnsureSafeCliValue(request.TargetVolume, nameof(request.TargetVolume));
            string safeLabel = EnsureSafeCliValue(request.NewLabel?.Trim() ?? string.Empty, nameof(request.NewLabel));
            return $"--action format-volume --disk {request.DiskIndex} --volume \"{safeVolume}\" --fs {request.TargetFileSystem} --mode {modeFlag} --label \"{safeLabel}\"";
        }

        private static string EnsureSafeCliValue(string value, string paramName)
        {
            foreach (char ch in value)
            {
                if (char.IsControl(ch) || ch == '"' || ch == '\\')
                {
                    throw new ArgumentException("Valor contém caracteres não permitidos para linha de comando.", paramName);
                }
            }

            return value;
        }

        private static FileSystemType ResolveTargetPartitionFileSystem(StorageDevice device, string targetVolume)
        {
            string normalizedTarget = (targetVolume ?? string.Empty).Trim().TrimEnd('\\', '/');
            PartitionInfo? matchingPartition = device.Partitions.FirstOrDefault(p =>
                !string.IsNullOrWhiteSpace(p.DriveLetter) &&
                string.Equals(p.DriveLetter!.Trim().TrimEnd('\\', '/'), normalizedTarget, StringComparison.OrdinalIgnoreCase));

            return matchingPartition?.FileSystem ?? device.PrimaryFileSystem;
        }

        public static OperationResult MapExitCodeToResult(int exitCode)
        {
            if (exitCode == (int)HelperExitCode.Success)
            {
                return OperationResult.Ok(HelperExitCodeMapper.ToFriendlyMessage(exitCode));
            }

            return OperationResult.Fail(
                HelperExitCodeMapper.ToFriendlyMessage(exitCode),
                $"HELPER_EXIT_{exitCode}");
        }

        private Task<OperationResult> RunHelperElevatedAsync(string arguments, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (!File.Exists(_helperExecutablePath))
            {
                return Task.FromResult(OperationResult.Fail(
                    "Módulo auxiliar elevado (DiskFormatter.ElevatedHelper.exe) não encontrado no diretório da aplicação.",
                    "HELPER_NOT_FOUND"));
            }

            return Task.Run(() =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                try
                {
                    var startInfo = new ProcessStartInfo
                    {
                        FileName = _helperExecutablePath,
                        Arguments = arguments,
                        UseShellExecute = true,
                        Verb = "runas",
                        WindowStyle = ProcessWindowStyle.Hidden
                    };

                    using (Process? process = Process.Start(startInfo))
                    {
                        if (process == null)
                        {
                            return OperationResult.Fail(
                                "Não foi possível iniciar o módulo de elevação UAC.",
                                "UAC_START_FAILED");
                        }

                        process.WaitForExit();
                        return MapExitCodeToResult(process.ExitCode);
                    }
                }
                catch (System.ComponentModel.Win32Exception)
                {
                    return OperationResult.Fail(
                        "Elevação de administrador (UAC) cancelada pelo usuário.",
                        "UAC_CANCELLED");
                }
            }, cancellationToken);
        }
    }
}
