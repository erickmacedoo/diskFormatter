using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Management;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using DiskFormatter.Core.Enums;
using DiskFormatter.Core.Models;
using DiskFormatter.Core.Validators;

namespace DiskFormatter.ElevatedHelper.Execution
{
    /// <summary>
    /// Implementação nativa Windows 7 SP1 / 10 / 11 usando SetVolumeLabelW, Win32_Volume.Format
    /// e fallback controlado de diskpart apenas para discos sem letra de unidade atribuída.
    /// </summary>
    public sealed class WindowsNativeVolumeExecutor : INativeVolumeExecutor
    {
        private static readonly Regex DriveLetterRegex = new Regex("^[A-Za-z]:$", RegexOptions.Compiled);

        public HelperExitCode RenameVolumeLabel(string driveLetter, string newLabel)
        {
            if (!TryNormalizeDriveLetter(driveLetter, out string normalizedDrive))
            {
                return HelperExitCode.InvalidArguments;
            }

            string rootPath = normalizedDrive + "\\";
            string? volumeName = string.IsNullOrWhiteSpace(newLabel) ? null : newLabel.Trim();

            bool success = NativeMethods.SetVolumeLabelW(rootPath, volumeName);
            if (success)
            {
                return HelperExitCode.Success;
            }

            int win32Error = Marshal.GetLastWin32Error();
            switch (win32Error)
            {
                case 5:
                    return HelperExitCode.AccessDenied;
                case 32:
                case 33:
                    return HelperExitCode.VolumeInUseOrLocked;
                case 2:
                case 3:
                case 21:
                    return HelperExitCode.DeviceOrVolumeNotFound;
                default:
                    return HelperExitCode.NativeOperationFailed;
            }
        }

        public HelperExitCode FormatMountedVolume(
            string driveLetter,
            FileSystemType fileSystem,
            bool quickFormat,
            string label)
        {
            if (!TryNormalizeDriveLetter(driveLetter, out string normalizedDrive))
            {
                return HelperExitCode.InvalidArguments;
            }

            if (!TryGetWmiFileSystemName(fileSystem, out string wmiFsName))
            {
                return HelperExitCode.UnsupportedFileSystem;
            }

            string query = $"SELECT * FROM Win32_Volume WHERE DriveLetter = '{normalizedDrive}'";
            using (var searcher = new ManagementObjectSearcher(query))
            using (ManagementObjectCollection volumes = searcher.Get())
            {
                foreach (ManagementObject volume in volumes)
                {
                    using (volume)
                    {
                        ManagementBaseObject inParams = volume.GetMethodParameters("Format");
                        inParams["FileSystem"] = wmiFsName;
                        inParams["QuickFormat"] = quickFormat;
                        inParams["ClusterSize"] = 0;
                        inParams["Label"] = string.IsNullOrWhiteSpace(label) ? string.Empty : label.Trim();
                        inParams["EnableCompression"] = false;

                        ManagementBaseObject outParams = volume.InvokeMethod("Format", inParams, null);
                        uint returnCode = outParams != null && outParams["ReturnValue"] != null
                            ? Convert.ToUInt32(outParams["ReturnValue"], CultureInfo.InvariantCulture)
                            : 99u;

                        return MapWmiFormatReturnCode(returnCode, fileSystem);
                    }
                }
            }

            return HelperExitCode.DeviceOrVolumeNotFound;
        }

        public HelperExitCode InitializeAndFormatRawDisk(
            int diskIndex,
            FileSystemType fileSystem,
            bool quickFormat,
            string label)
        {
            if (diskIndex < 0)
            {
                return HelperExitCode.InvalidArguments;
            }

            ValidationResult labelValidation = VolumeLabelValidator.Validate(label, fileSystem, allowEmpty: true);
            if (!labelValidation.IsValid)
            {
                return HelperExitCode.InvalidLabel;
            }

            string scriptContent = BuildDiskPartScript(diskIndex, fileSystem, quickFormat, label);
            string tempScript = Path.Combine(
                Path.GetTempPath(),
                "df_script_" + Guid.NewGuid().ToString("N") + ".txt");

            try
            {
                // FileMode.CreateNew evita ataques de pré-criação/symlink no diretório temporário (CWE-377)
                using (var fs = new FileStream(tempScript, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                using (var writer = new StreamWriter(fs, Encoding.ASCII))
                {
                    writer.Write(scriptContent);
                }

                var startInfo = new ProcessStartInfo
                {
                    FileName = Path.Combine(Environment.SystemDirectory, "diskpart.exe"),
                    Arguments = $"/s \"{tempScript}\"",
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = false,
                    RedirectStandardError = false
                };

                using (Process? process = Process.Start(startInfo))
                {
                    if (process == null)
                    {
                        return HelperExitCode.NativeOperationFailed;
                    }

                    process.WaitForExit();
                    return process.ExitCode == 0
                        ? HelperExitCode.Success
                        : HelperExitCode.NativeOperationFailed;
                }
            }
            catch (UnauthorizedAccessException)
            {
                return HelperExitCode.AccessDenied;
            }
            catch
            {
                return HelperExitCode.NativeOperationFailed;
            }
            finally
            {
                if (File.Exists(tempScript))
                {
                    try
                    {
                        File.Delete(tempScript);
                    }
                    catch
                    {
                        // Limpeza melhor esforço de arquivo temporário sem mascarar resultado principal.
                    }
                }
            }
        }

        public static string BuildDiskPartScript(
            int diskIndex,
            FileSystemType fileSystem,
            bool quickFormat,
            string label)
        {
            if (diskIndex < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(diskIndex));
            }

            if (!TryGetWmiFileSystemName(fileSystem, out string fsToken))
            {
                throw new ArgumentException("Sistema de arquivos não suportado.", nameof(fileSystem));
            }

            ValidationResult labelCheck = VolumeLabelValidator.Validate(label, fileSystem, allowEmpty: true);
            if (!labelCheck.IsValid)
            {
                throw new ArgumentException(labelCheck.ErrorMessage, nameof(label));
            }

            string cleanLabel = string.IsNullOrWhiteSpace(label) ? string.Empty : label.Trim();
            string labelOption = string.IsNullOrEmpty(cleanLabel) ? string.Empty : $" label=\"{cleanLabel}\"";
            string quickOption = quickFormat ? " quick" : string.Empty;

            var sb = new StringBuilder();
            sb.AppendLine($"select disk {diskIndex}");
            sb.AppendLine("clean");
            sb.AppendLine("create partition primary");
            sb.AppendLine($"format fs={fsToken.ToLowerInvariant()}{labelOption}{quickOption}");
            sb.AppendLine("assign");
            return sb.ToString();
        }

        public static HelperExitCode MapWmiFormatReturnCode(uint returnCode, FileSystemType fileSystem)
        {
            switch (returnCode)
            {
                case 0:
                    return HelperExitCode.Success;
                case 1:
                case 5:
                    return HelperExitCode.UnsupportedFileSystem;
                case 2:
                    return HelperExitCode.VolumeInUseOrLocked;
                case 3:
                    return HelperExitCode.AccessDenied;
                case 4:
                    return HelperExitCode.OperatingSystemDiskBlocked;
                case 10:
                    return fileSystem == FileSystemType.Fat32
                        ? HelperExitCode.Fat32VolumeTooLarge
                        : HelperExitCode.NativeOperationFailed;
                default:
                    return HelperExitCode.NativeOperationFailed;
            }
        }

        public static bool TryNormalizeDriveLetter(string? rawVolume, out string normalized)
        {
            normalized = string.Empty;
            if (string.IsNullOrWhiteSpace(rawVolume))
            {
                return false;
            }

            string trimmed = rawVolume!.Trim().TrimEnd('\\', '/').ToUpperInvariant();
            if (!DriveLetterRegex.IsMatch(trimmed))
            {
                return false;
            }

            normalized = trimmed;
            return true;
        }

        private static bool TryGetWmiFileSystemName(FileSystemType fs, out string name)
        {
            switch (fs)
            {
                case FileSystemType.Ntfs:
                    name = "NTFS";
                    return true;
                case FileSystemType.ExFat:
                    name = "exFAT";
                    return true;
                case FileSystemType.Fat32:
                    name = "FAT32";
                    return true;
                default:
                    name = string.Empty;
                    return false;
            }
        }

        private static class NativeMethods
        {
            [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
            [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
            [return: MarshalAs(UnmanagedType.Bool)]
            public static extern bool SetVolumeLabelW(string lpRootPathName, string? lpVolumeName);
        }
    }
}
