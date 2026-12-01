namespace VetCare.Contas.Contracts;

/// <summary>Dados do e-mail de recuperação de senha.</summary>
public record EmailRecuperacaoSenhaDto(string Email, string Nome, string Link, int ValidadeMinutos);

/// <summary>
/// E-mails enviados pelo módulo de Contas. O contrato fica aqui e a implementação fica no módulo
/// Notificações (que já depende de Contas). Assim Contas continua sem depender de nenhum outro módulo.
/// </summary>
public interface IEmailContas
{
    Task EnviarRecuperacaoSenhaAsync(EmailRecuperacaoSenhaDto dados, CancellationToken ct = default);
}
