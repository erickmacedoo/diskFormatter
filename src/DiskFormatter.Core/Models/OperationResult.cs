namespace DiskFormatter.Core.Models
{
    /// <summary>
    /// Resultado padronizado de operações de disco executadas pelo sistema.
    /// </summary>
    public sealed class OperationResult
    {
        private OperationResult(bool isSuccess, string message, string? errorCode)
        {
            IsSuccess = isSuccess;
            Message = message;
            ErrorCode = errorCode;
        }

        public bool IsSuccess { get; }
        public string Message { get; }
        public string? ErrorCode { get; }

        public static OperationResult Ok(string message) =>
            new OperationResult(true, message, null);

        public static OperationResult Fail(string message, string? errorCode = null) =>
            new OperationResult(false, message, errorCode);
    }
}
