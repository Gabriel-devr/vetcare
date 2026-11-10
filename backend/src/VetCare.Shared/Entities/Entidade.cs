namespace VetCare.Shared.Entities;

/// <summary>
/// Classe base de todas as entidades de domínio do VetCare.
/// </summary>
public abstract class Entidade
{
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>Preenchido automaticamente pelo DbContext (UTC).</summary>
    public DateTime CriadoEm { get; set; }

    /// <summary>Preenchido automaticamente pelo DbContext (UTC).</summary>
    public DateTime? AtualizadoEm { get; set; }

    /// <summary>
    /// Token de concorrência otimista. No PostgreSQL é mapeado para a coluna de sistema <c>xmin</c>.
    /// </summary>
    public uint Versao { get; set; }
}
