using VetCare.Agenda.DTOs;
using VetCare.Shared.Paginacao;

namespace VetCare.Agenda.Contracts;

/// <summary>REQ 07 (agendar), REQ 08 (cancelar) e REQ 09 (consultar agenda/horários).</summary>
public interface IAgendaService
{
    Task<ConsultaDto> AgendarAsync(AgendarConsultaDto dto, CancellationToken ct = default);

    /// <summary>Se o usuário logado for Veterinário, só vê as próprias consultas.</summary>
    Task<PaginaResultado<ConsultaDto>> ListarAsync(FiltroConsultas filtro, PaginaQuery pagina, CancellationToken ct = default);

    Task<ConsultaDto> ObterAsync(Guid id, CancellationToken ct = default);

    Task<IReadOnlyList<HorarioDisponivelDto>> HorariosDisponiveisAsync(
        Guid veterinarioId, DateOnly data, Guid servicoId, CancellationToken ct = default);

    /// <summary>Consultas dos animais do tutor logado.</summary>
    Task<PaginaResultado<ConsultaDto>> ListarDoTutorLogadoAsync(PaginaQuery pagina, CancellationToken ct = default);

    Task<ConsultaDto> CancelarAsync(Guid id, string motivo, CancellationToken ct = default);

    /// <summary>Usado pelo Prontuário ao registrar o atendimento: Agendada → Realizada (idempotente).</summary>
    Task MarcarRealizadaAsync(Guid id, CancellationToken ct = default);
}
