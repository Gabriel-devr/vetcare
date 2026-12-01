using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VetCare.Contas.Contracts;
using VetCare.Notificacoes.Contracts;
using VetCare.Notificacoes.DTOs;
using VetCare.Shared.Paginacao;

namespace VetCare.Notificacoes.Controllers;

/// <summary>REQ 16 — histórico dos e-mails enviados (confirmações e lembretes), com o status de cada um.</summary>
[ApiController]
[Route("api/notificacoes")]
[Authorize(Roles = Perfis.Admin)]
[Produces("application/json")]
public class NotificacoesController(INotificacaoHistorico historico) : ControllerBase
{
    /// <summary>Filtros: tipo (Confirmacao, Lembrete), status (Enviada, Falhou, Ignorada), tutorId, de e ate.</summary>
    [HttpGet]
    public async Task<ActionResult<PaginaResultado<NotificacaoDto>>> Listar(
        [FromQuery] FiltroNotificacoes filtro, [FromQuery] PaginaQuery pagina, CancellationToken ct) =>
        Ok(await historico.ListarAsync(filtro, pagina, ct));
}
