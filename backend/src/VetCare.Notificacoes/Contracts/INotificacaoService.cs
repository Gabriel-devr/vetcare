namespace VetCare.Notificacoes.Contracts;

/// <summary>Dados necessários para o e-mail de confirmação de agendamento.</summary>
public record ConfirmacaoConsultaDto(
    Guid ConsultaId,
    Guid TutorId,
    string? EmailTutor,
    bool TutorAceitaEmails,
    string NomeTutor,
    string NomeAnimal,
    string NomeVeterinario,
    string NomeServico,
    DateTime DataHora);

/// <summary>Dados do lembrete da próxima dose de vacina.</summary>
public record LembreteVacinaDto(
    Guid VacinaId,
    Guid TutorId,
    string? EmailTutor,
    bool TutorAceitaEmails,
    string NomeTutor,
    string NomeAnimal,
    string TipoVacina,
    DateOnly ProximaDose);

/// <summary>O que aconteceu com a notificação. Quem chama decide o que fazer com cada caso.</summary>
public enum ResultadoNotificacao
{
    /// <summary>E-mail entregue ao servidor de saída.</summary>
    Enviada,

    /// <summary>Não havia a quem enviar (tutor sem e-mail ou que não aceita e-mails). Não adianta tentar de novo.</summary>
    Ignorada,

    /// <summary>O envio falhou. Vale tentar de novo depois.</summary>
    Falhou,
}

/// <summary>
/// Envio de notificações por e-mail (REQ 16). Cada tentativa fica registrada (tabela Notificacoes) com
/// tipo, status e data de envio; uma falha de envio nunca lança exceção para quem chamou.
/// </summary>
public interface INotificacaoService
{
    Task<ResultadoNotificacao> EnviarConfirmacaoConsultaAsync(ConfirmacaoConsultaDto dados, CancellationToken ct = default);

    /// <summary>Lembrete de vacina, disparado pelo processo diário do módulo Prontuário.</summary>
    Task<ResultadoNotificacao> EnviarLembreteVacinaAsync(LembreteVacinaDto dados, CancellationToken ct = default);
}
