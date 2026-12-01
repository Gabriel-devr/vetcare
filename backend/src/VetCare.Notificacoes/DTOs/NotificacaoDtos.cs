using VetCare.Notificacoes.Entities;

namespace VetCare.Notificacoes.DTOs;

public record NotificacaoDto(
    Guid Id,
    TipoNotificacao Tipo,
    StatusNotificacao Status,
    DateTime? DataEnvio,
    DateTime CriadoEm,
    Guid TutorId,
    Guid? ConsultaId,
    Guid? VacinaId,
    string? Destinatario,
    string? Assunto,
    string? Detalhe);

public class FiltroNotificacoes
{
    public TipoNotificacao? Tipo { get; set; }
    public StatusNotificacao? Status { get; set; }
    public Guid? TutorId { get; set; }
    public DateOnly? De { get; set; }
    public DateOnly? Ate { get; set; }
}
