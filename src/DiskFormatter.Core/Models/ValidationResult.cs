namespace DiskFormatter.Core.Models
{
    /// <summary>
    /// Resultado padronizado de validação de regras de negócio e segurança.
    /// </summary>
    public sealed class ValidationResult
    {
        private ValidationResult(bool isValid, string? errorMessage)
        {
            IsValid = isValid;
            ErrorMessage = errorMessage;
        }

        public bool IsValid { get; }
        public string? ErrorMessage { get; }

        public static ValidationResult Success() => new ValidationResult(true, null);

        public static ValidationResult Failure(string errorMessage) =>
            new ValidationResult(false, string.IsNullOrWhiteSpace(errorMessage) ? "Validação falhou." : errorMessage);
    }
}
