using VetCare.Relatorios.DTOs;

namespace VetCare.Relatorios.Contracts;

/// <summary>REQ 15 e 17 — dashboard e relatórios. Somente leitura.</summary>
public interface IRelatorioService
{
    Task<DashboardFinanceiroDto> DashboardAsync(FiltroPeriodo periodo, CancellationToken ct = default);
    Task<RelatorioConsultasDto> ConsultasAsync(FiltroPeriodo periodo, CancellationToken ct = default);
    Task<RelatorioFinanceiroDto> FinanceiroAsync(FiltroPeriodo periodo, CancellationToken ct = default);
    Task<ArquivoRelatorio> ConsultasCsvAsync(FiltroPeriodo periodo, CancellationToken ct = default);
    Task<ArquivoRelatorio> FinanceiroCsvAsync(FiltroPeriodo periodo, CancellationToken ct = default);
}
