using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using VetCare.Contas.Contracts;
using VetCare.Financeiro.Contracts;
using VetCare.Financeiro.DTOs;
using VetCare.Shared.Paginacao;

namespace VetCare.Financeiro.Controllers;

/// <summary>REQ 14 — pagamentos. A Recepcionista registra; só o Admin estorna.</summary>
[ApiController]
[Route("api/pagamentos")]
[Authorize(Roles = Perfis.Equipe)]
[Produces("application/json")]
public class PagamentosController(IPagamentoService pagamentos) : ControllerBase
{
    /// <summary>Filtros: consultaId, status (Confirmado, Estornado), de e ate (dia do recebimento).</summary>
    [HttpGet]
    public async Task<ActionResult<PaginaResultado<PagamentoDto>>> Listar(
        [FromQuery] FiltroPagamentos filtro, [FromQuery] PaginaQuery pagina, CancellationToken ct) =>
        Ok(await pagamentos.ListarAsync(filtro, pagina, ct));

    /// <summary>Consultas realizadas que ainda não têm pagamento confirmado, com o valor sugerido (preço do serviço).</summary>
    [HttpGet("pendentes")]
    public async Task<ActionResult<PaginaResultado<PendentePagamentoDto>>> Pendentes(
        [FromQuery] PaginaQuery pagina, CancellationToken ct) =>
        Ok(await pagamentos.ListarPendentesAsync(pagina, ct));

    /// <summary>Registra o recebimento. Retorna 409 se a consulta já tem pagamento confirmado.</summary>
    [HttpPost]
    [ProducesResponseType<PagamentoDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<PagamentoDto>> Registrar(RegistrarPagamentoDto dto, CancellationToken ct)
    {
        var pagamento = await pagamentos.RegistrarAsync(dto, ct);
        return Created($"api/pagamentos?consultaId={pagamento.ConsultaId}", pagamento);
    }

    /// <summary>Estorna um pagamento confirmado (libera a consulta para uma nova cobrança).</summary>
    [HttpPatch("{id:guid}/estornar")]
    [Authorize(Roles = Perfis.Admin)]
    public async Task<ActionResult<PagamentoDto>> Estornar(Guid id, EstornarPagamentoDto dto, CancellationToken ct) =>
        Ok(await pagamentos.EstornarAsync(id, dto.Motivo, ct));
}

/// <summary>REQ 14 — despesas da clínica (somente Admin).</summary>
[ApiController]
[Route("api/despesas")]
[Authorize(Roles = Perfis.Admin)]
[Produces("application/json")]
public class DespesasController(IDespesaService despesas) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PaginaResultado<DespesaDto>>> Listar(
        [FromQuery] FiltroDespesas filtro, [FromQuery] PaginaQuery pagina, CancellationToken ct) =>
        Ok(await despesas.ListarAsync(filtro, pagina, ct));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<DespesaDto>> Obter(Guid id, CancellationToken ct) =>
        Ok(await despesas.ObterAsync(id, ct));

    [HttpPost]
    [ProducesResponseType<DespesaDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<DespesaDto>> Criar(SalvarDespesaDto dto, CancellationToken ct)
    {
        var despesa = await despesas.CriarAsync(dto, ct);
        return CreatedAtAction(nameof(Obter), new { id = despesa.Id }, despesa);
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<DespesaDto>> Atualizar(Guid id, SalvarDespesaDto dto, CancellationToken ct) =>
        Ok(await despesas.AtualizarAsync(id, dto, ct));

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Excluir(Guid id, CancellationToken ct)
    {
        await despesas.ExcluirAsync(id, ct);
        return NoContent();
    }
}
