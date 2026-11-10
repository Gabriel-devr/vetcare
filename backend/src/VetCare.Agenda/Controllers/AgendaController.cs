using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VetCare.Agenda.Contracts;
using VetCare.Agenda.DTOs;
using VetCare.Contas.Contracts;
using VetCare.Shared.Paginacao;

namespace VetCare.Agenda.Controllers;

/// <summary>REQ 07 (agendar), REQ 08 (cancelar) e REQ 09 (consultar agenda).</summary>
[ApiController]
[Route("api/consultas")]
[Authorize(Roles = Perfis.Funcionarios)] // leitura: funcionários (vet vê só as suas); escrita: Admin e Recepcionista
[Produces("application/json")]
public class AgendaController(IAgendaService agenda) : ControllerBase
{
    /// <summary>
    /// Lista a agenda. Filtros: data (um dia) ou dataInicio/dataFim, veterinarioId, animalId, tutorId, status.
    /// </summary>
    [HttpGet]
    public async Task<ActionResult<PaginaResultado<ConsultaDto>>> Listar(
        [FromQuery] FiltroConsultas filtro, [FromQuery] PaginaQuery pagina, CancellationToken ct) =>
        Ok(await agenda.ListarAsync(filtro, pagina, ct));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ConsultaDto>> Obter(Guid id, CancellationToken ct) =>
        Ok(await agenda.ObterAsync(id, ct));

    /// <summary>Horários livres de um veterinário num dia, para um serviço (o passo é a duração do serviço).</summary>
    [HttpGet("horarios-disponiveis")]
    [Authorize(Roles = Perfis.Equipe)]
    public async Task<ActionResult<IReadOnlyList<HorarioDisponivelDto>>> HorariosDisponiveis(
        [FromQuery] Guid veterinarioId, [FromQuery] DateOnly data, [FromQuery] Guid servicoId, CancellationToken ct) =>
        Ok(await agenda.HorariosDisponiveisAsync(veterinarioId, data, servicoId, ct));

    /// <summary>Agenda uma consulta. Retorna 409 se o veterinário já tiver consulta no horário.</summary>
    [HttpPost]
    [Authorize(Roles = Perfis.Equipe)]
    [ProducesResponseType<ConsultaDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ConsultaDto>> Agendar(AgendarConsultaDto dto, CancellationToken ct)
    {
        var consulta = await agenda.AgendarAsync(dto, ct);
        return CreatedAtAction(nameof(Obter), new { id = consulta.Id }, consulta);
    }

    /// <summary>Cancela uma consulta agendada (libera o horário).</summary>
    [HttpPatch("{id:guid}/cancelar")]
    [Authorize(Roles = Perfis.Equipe)]
    public async Task<ActionResult<ConsultaDto>> Cancelar(Guid id, CancelarConsultaDto dto, CancellationToken ct) =>
        Ok(await agenda.CancelarAsync(id, dto.Motivo, ct));
}

/// <summary>Área do tutor logado: consultas dos seus animais.</summary>
[ApiController]
[Route("api/me")]
[Authorize(Roles = Perfis.Tutor)]
[Produces("application/json")]
public class MinhasConsultasController(IAgendaService agenda) : ControllerBase
{
    [HttpGet("consultas")]
    public async Task<ActionResult<PaginaResultado<ConsultaDto>>> MinhasConsultas([FromQuery] PaginaQuery pagina, CancellationToken ct) =>
        Ok(await agenda.ListarDoTutorLogadoAsync(pagina, ct));
}
