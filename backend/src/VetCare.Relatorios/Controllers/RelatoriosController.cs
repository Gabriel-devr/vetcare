using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using VetCare.Contas.Contracts;
using VetCare.Relatorios.Contracts;
using VetCare.Relatorios.DTOs;

namespace VetCare.Relatorios.Controllers;

/// <summary>REQ 15 e 17 — dashboard e relatórios. Somente leitura e somente Admin.</summary>
[ApiController]
[Route("api/relatorios")]
[Authorize(Roles = Perfis.Admin)]
[Produces("application/json")]
public class RelatoriosController(IRelatorioService relatorios) : ControllerBase
{
    /// <summary>Receita, despesas, saldo e séries do período (padrão: últimos 6 meses).</summary>
    [HttpGet("dashboard")]
    public async Task<ActionResult<DashboardFinanceiroDto>> Dashboard([FromQuery] FiltroPeriodo periodo, CancellationToken ct) =>
        Ok(await relatorios.DashboardAsync(periodo, ct));

    /// <summary>Consultas do período por status, veterinário e serviço (padrão: mês atual).</summary>
    [HttpGet("consultas")]
    public async Task<ActionResult<RelatorioConsultasDto>> Consultas([FromQuery] FiltroPeriodo periodo, CancellationToken ct) =>
        Ok(await relatorios.ConsultasAsync(periodo, ct));

    [HttpGet("consultas/csv")]
    [Produces("text/csv")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> ConsultasCsv([FromQuery] FiltroPeriodo periodo, CancellationToken ct)
    {
        var arquivo = await relatorios.ConsultasCsvAsync(periodo, ct);
        return File(arquivo.Conteudo, "text/csv; charset=utf-8", arquivo.Nome);
    }

    /// <summary>Entradas (pagamentos confirmados) e saídas (despesas) do período (padrão: mês atual).</summary>
    [HttpGet("financeiro")]
    public async Task<ActionResult<RelatorioFinanceiroDto>> Financeiro([FromQuery] FiltroPeriodo periodo, CancellationToken ct) =>
        Ok(await relatorios.FinanceiroAsync(periodo, ct));

    [HttpGet("financeiro/csv")]
    [Produces("text/csv")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> FinanceiroCsv([FromQuery] FiltroPeriodo periodo, CancellationToken ct)
    {
        var arquivo = await relatorios.FinanceiroCsvAsync(periodo, ct);
        return File(arquivo.Conteudo, "text/csv; charset=utf-8", arquivo.Nome);
    }
}
