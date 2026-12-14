using DiskFormatter.Core.Enums;
using DiskFormatter.Core.Models;
using DiskFormatter.Core.Validators;
using Xunit;

namespace DiskFormatter.Tests.Validators
{
    public sealed class VolumeLabelValidatorTests
    {
        [Theory]
        [InlineData("BackupDados", FileSystemType.Ntfs, true)]
        [InlineData("PENDRIVE01", FileSystemType.Fat32, true)]
        [InlineData("EXFAT_DISK", FileSystemType.ExFat, true)]
        public void Validate_ValidLabels_ReturnsSuccess(string label, FileSystemType fs, bool allowEmpty)
        {
            ValidationResult result = VolumeLabelValidator.Validate(label, fs, allowEmpty);
            Assert.True(result.IsValid);
        }

        [Fact]
        public void Validate_Fat32Exceeding11Chars_ReturnsFailure()
        {
            ValidationResult result = VolumeLabelValidator.Validate("LABEL_MUITO_LONGO", FileSystemType.Fat32);
            Assert.False(result.IsValid);
        }

        [Fact]
        public void Validate_Fat32WithNonAscii_ReturnsFailure()
        {
            ValidationResult result = VolumeLabelValidator.Validate("Áudio", FileSystemType.Fat32);
            Assert.False(result.IsValid);
        }

        [Theory]
        [InlineData("Meu&Disco")]
        [InlineData("Teste|Cmd")]
        [InlineData("Caminho\\Errado")]
        [InlineData("Aspas\"Ruim")]
        public void Validate_ForbiddenOrInjectionChars_ReturnsFailure(string dangerousLabel)
        {
            ValidationResult result = VolumeLabelValidator.Validate(dangerousLabel, FileSystemType.Ntfs);
            Assert.False(result.IsValid);
        }
    }
}
