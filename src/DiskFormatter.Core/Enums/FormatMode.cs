namespace DiskFormatter.Core.Enums
{
    /// <summary>
    /// Modo de formatação selecionado pelo usuário.
    /// </summary>
    public enum FormatMode
    {
        /// <summary>
        /// Formatação rápida (padrão): recria estruturas do sistema de arquivos sem sobrescrever setores.
        /// </summary>
        Quick = 0,

        /// <summary>
        /// Formatação total: sobrescreve setores do volume, recomendada para descarte seguro sob LGPD.
        /// </summary>
        Full = 1
    }
}
