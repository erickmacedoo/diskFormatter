namespace DiskFormatter.Core.Enums
{
    /// <summary>
    /// Tipos de eventos registrados na auditoria local anonimizada (LGPD).
    /// </summary>
    public enum AuditActionType
    {
        RenameLabel = 0,
        QuickFormat = 1,
        FullFormat = 2,
        LogsCleared = 3
    }
}
