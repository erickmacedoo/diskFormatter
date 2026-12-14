using System;
using System.IO;
using System.Threading.Tasks;
using DiskFormatter.Core.Enums;
using DiskFormatter.Core.Models;
using DiskFormatter.Infrastructure.Logging;
using Xunit;

namespace DiskFormatter.Tests.Logging
{
    public sealed class LocalLgpdAuditLoggerTests : IDisposable
    {
        private readonly string _tempDir;

        public LocalLgpdAuditLoggerTests()
        {
            _tempDir = Path.Combine(Path.GetTempPath(), "DiskFormatterTests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDir);
        }

        [Fact]
        public async Task LogAndClearAllLogsAsync_PersistsAnonymizedRecordAndDeletesOnRequest()
        {
            var logger = new LocalLgpdAuditLogger(_tempDir);
            var entry = new LgpdAuditEntry(
                DateTime.UtcNow,
                AuditActionType.FullFormat,
                "ID-A1B2C3D4",
                FileSystemType.Ntfs,
                true);

            await logger.LogAsync(entry);
            var loaded = await logger.GetEntriesAsync();

            Assert.Single(loaded);
            Assert.Equal("ID-A1B2C3D4", loaded[0].MaskedDeviceId);
            Assert.Equal(AuditActionType.FullFormat, loaded[0].Action);

            await logger.ClearAllLogsAsync();
            var afterClear = await logger.GetEntriesAsync();

            Assert.Empty(afterClear);
            Assert.False(File.Exists(logger.LogFilePath));
        }

        public void Dispose()
        {
            if (Directory.Exists(_tempDir))
            {
                Directory.Delete(_tempDir, recursive: true);
            }
        }
    }
}
