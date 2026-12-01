using VetCare.Financeiro.DTOs;
using VetCare.Shared.Paginacao;

namespace VetCare.Financeiro.Contracts;

/// <summary>REQ 14 — pagamentos das consultas.</summary>
public interface IPagamentoService
{
    Task<PaginaResultado<PagamentoDto>> ListarAsync(FiltroPagamentos filtro, PaginaQuery pagina, CancellationToken ct = default);
    Task<PaginaResultado<PendentePagamentoDto>> ListarPendentesAsync(PaginaQuery pagina, CancellationToken ct = default);
    Task<PagamentoDto> RegistrarAsync(RegistrarPagamentoDto dto, CancellationToken ct = default);
    Task<PagamentoDto> EstornarAsync(Guid id, string motivo, CancellationToken ct = default);
}

/// <summary>REQ 14 — despesas da clínica.</summary>
public interface IDespesaService
{
    Task<PaginaResultado<DespesaDto>> ListarAsync(FiltroDespesas filtro, PaginaQuery pagina, CancellationToken ct = default);
    Task<DespesaDto> ObterAsync(Guid id, CancellationToken ct = default);
    Task<DespesaDto> CriarAsync(SalvarDespesaDto dto, CancellationToken ct = default);
    Task<DespesaDto> AtualizarAsync(Guid id, SalvarDespesaDto dto, CancellationToken ct = default);
    Task ExcluirAsync(Guid id, CancellationToken ct = default);
}
