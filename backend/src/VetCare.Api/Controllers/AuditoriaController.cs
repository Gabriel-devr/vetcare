using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetCare.Api.Data;
using VetCare.Contas.Contracts;
using VetCare.Shared.Paginacao;

namespace VetCare.Api.Controllers;

public record RegistroAuditoriaDto(
    long Id, DateTime DataHora, Guid? UsuarioId, string Acao, string? Entidade, string? EntidadeId, string? Detalhes, string? Ip);

/// <summary>Consulta da trilha de auditoria (somente Admin, somente leitura).</summary>
[ApiController]
[Route("api/auditoria")]
[Authorize(Roles = Perfis.Admin)]
[Produces("application/json")]
public class AuditoriaController(VetCareDbContext db) : ControllerBase
{
    /// <summary>
    /// Lista os registros mais recentes primeiro. Filtros opcionais: entidade (ex.: Tutor),
    /// entidadeId, usuarioId, acao (Criado, Alterado, Excluido, LoginSucesso...) e período (UTC).
    /// </summary>
    [HttpGet]
    public async Task<ActionResult<PaginaResultado<RegistroAuditoriaDto>>> Listar(
        [FromQuery] PaginaQuery pagina,
        [FromQuery] string? entidade,
        [FromQuery] string? entidadeId,
        [FromQuery] Guid? usuarioId,
        [FromQuery] string? acao,
        [FromQuery] DateTime? de,
        [FromQuery] DateTime? ate,
        CancellationToken ct)
    {
        var q = db.Auditoria.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(entidade)) q = q.Where(r => r.Entidade == entidade);
        if (!string.IsNullOrWhiteSpace(entidadeId)) q = q.Where(r => r.EntidadeId == entidadeId);
        if (usuarioId is not null) q = q.Where(r => r.UsuarioId == usuarioId);
        if (!string.IsNullOrWhiteSpace(acao)) q = q.Where(r => r.Acao == acao);
        if (de is not null) q = q.Where(r => r.DataHora >= DateTime.SpecifyKind(de.Value, DateTimeKind.Utc));
        if (ate is not null) q = q.Where(r => r.DataHora <= DateTime.SpecifyKind(ate.Value, DateTimeKind.Utc));

        var total = await q.CountAsync(ct);
        var itens = await q
            .OrderByDescending(r => r.Id)
            .Skip(pagina.Pular)
            .Take(pagina.TamanhoPagina)
            .Select(r => new RegistroAuditoriaDto(r.Id, r.DataHora, r.UsuarioId, r.Acao, r.Entidade, r.EntidadeId, r.Detalhes, r.Ip))
            .ToListAsync(ct);

        return Ok(new PaginaResultado<RegistroAuditoriaDto>(itens, pagina.Pagina, pagina.TamanhoPagina, total));
    }
}
