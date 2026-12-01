namespace VetCare.Notificacoes.Contracts;

/// <summary>Dados necessários para o e-mail de confirmação de agendamento.</summary>
public record ConfirmacaoConsultaDto(
    Guid ConsultaId,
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
    string? EmailTutor,
    bool TutorAceitaEmails,
    string NomeTutor,
    string NomeAnimal,
    string TipoVacina,
    DateOnly ProximaDose);

/// <summary>
/// Envio de notificações (REQ 16). Nesta sprint a implementação apenas registra em log;
/// o envio real por SMTP (MailKit) e o BackgroundService de vacinas entram na próxima etapa
/// sem mudar este contrato.
/// </summary>
public interface INotificacaoService
{
    Task EnviarConfirmacaoConsultaAsync(ConfirmacaoConsultaDto dados, CancellationToken ct = default);

    /// <summary>Lembrete de vacina (REQ 16), disparado pelo processo diário do módulo Prontuário.</summary>
    Task EnviarLembreteVacinaAsync(LembreteVacinaDto dados, CancellationToken ct = default);
}
