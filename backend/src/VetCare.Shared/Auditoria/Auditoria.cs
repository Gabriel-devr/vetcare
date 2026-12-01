namespace VetCare.Shared.Auditoria;

/// <summary>
/// Registro da trilha de auditoria (característica Auditabilidade / ADR 005).
/// As alterações de dados são gravadas automaticamente por um SaveChangesInterceptor do EF Core;
/// eventos que não alteram entidades (login, recuperação de senha) são gravados por <see cref="IAuditoria"/>.
/// </summary>
public class RegistroAuditoria
{
    public long Id { get; set; }

    /// <summary>Momento do registro (UTC).</summary>
    public DateTime DataHora { get; set; }

    /// <summary>Usuário logado que fez a operação (null para o sistema, seed ou acesso anônimo).</summary>
    public Guid? UsuarioId { get; set; }

    /// <summary>Uma das constantes de <see cref="AcoesAuditoria"/>.</summary>
    public string Acao { get; set; } = string.Empty;

    /// <summary>Nome da entidade alterada (ex.: Tutor, Consulta). Null para eventos.</summary>
    public string? Entidade { get; set; }

    public string? EntidadeId { get; set; }

    /// <summary>JSON com os valores (criação/exclusão) ou com o "de → para" de cada campo alterado.</summary>
    public string? Detalhes { get; set; }

    public string? Ip { get; set; }
}

public static class AcoesAuditoria
{
    public const string Criado = "Criado";
    public const string Alterado = "Alterado";
    public const string Excluido = "Excluido";
    public const string LoginSucesso = "LoginSucesso";
    public const string LoginFalha = "LoginFalha";
    public const string RecuperacaoSenhaSolicitada = "RecuperacaoSenhaSolicitada";
    public const string SenhaRedefinida = "SenhaRedefinida";
}

/// <summary>Grava eventos de auditoria que não são alterações de entidades (implementado no host).</summary>
public interface IAuditoria
{
    Task RegistrarEventoAsync(string acao, Guid? usuarioId, object? detalhes = null, CancellationToken ct = default);
}
