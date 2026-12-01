using System.Globalization;
using System.Text;
using VetCare.Relatorios.Contracts;
using VetCare.Relatorios.DTOs;
using VetCare.Relatorios.Repositories;
using VetCare.Shared.Erros;
using VetCare.Shared.Tempo;

namespace VetCare.Relatorios.Services;

internal sealed class RelatorioService(IRelatorioRepository repo, IRelogioClinica relogio) : IRelatorioService
{
    private const int MaximoDias = 366;
    private static readonly CultureInfo Pt = new("pt-BR");

    /// <summary>Valida o período. Padrão do dashboard: últimos 6 meses; dos relatórios: o mês atual.</summary>
    private (DateOnly De, DateOnly Ate, DateTime Inicio, DateTime Fim) Periodo(FiltroPeriodo f, bool seisMeses)
    {
        var hoje = DateOnly.FromDateTime(relogio.AgoraLocal);
        var ate = f.Ate ?? hoje;
        var de = f.De ?? (seisMeses ? new DateOnly(ate.Year, ate.Month, 1).AddMonths(-5) : new DateOnly(ate.Year, ate.Month, 1));

        if (de > ate) throw new RegraNegocioException("A data inicial não pode ser depois da data final.");
        if (ate.DayNumber - de.DayNumber + 1 > MaximoDias)
            throw new RegraNegocioException($"O período pode ter no máximo {MaximoDias} dias.");

        return (de, ate, de.ToDateTime(TimeOnly.MinValue), ate.AddDays(1).ToDateTime(TimeOnly.MinValue));
    }

    public async Task<DashboardFinanceiroDto> DashboardAsync(FiltroPeriodo filtro, CancellationToken ct = default)
    {
        var (de, ate, inicio, fim) = Periodo(filtro, seisMeses: true);

        var receitaMes = await repo.ReceitaPorMesAsync(inicio, fim, ct);
        var despesaMes = await repo.DespesaPorMesAsync(de, ate, ct);
        var porForma = await repo.ReceitaPorFormaAsync(inicio, fim, ct);
        var porCategoria = await repo.DespesaPorCategoriaAsync(de, ate, ct);
        var realizadas = await repo.ContarRealizadasAsync(inicio, fim, ct);
        var (aReceberQtd, aReceberValor) = await repo.AReceberAsync(inicio, fim, ct);

        // Todos os meses do período aparecem na série, mesmo sem movimento (o gráfico não "pula" meses).
        var mensal = new List<PontoMensalDto>();
        for (var m = new DateOnly(de.Year, de.Month, 1); m <= ate; m = m.AddMonths(1))
        {
            var r = receitaMes.Where(x => x.Ano == m.Year && x.Mes == m.Month).Sum(x => x.Total);
            var d = despesaMes.Where(x => x.Ano == m.Year && x.Mes == m.Month).Sum(x => x.Total);
            mensal.Add(new PontoMensalDto($"{m.Year:D4}-{m.Month:D2}", r, d));
        }

        var receita = mensal.Sum(p => p.Receita);
        var despesas = mensal.Sum(p => p.Despesa);
        return new DashboardFinanceiroDto(
            de, ate, receita, despesas, receita - despesas, realizadas, aReceberQtd, aReceberValor, mensal,
            porForma.Select(x => new ValorPorRotuloDto(Rotulos.Forma(x.Forma), x.Total)).OrderByDescending(x => x.Valor).ToList(),
            porCategoria.Select(x => new ValorPorRotuloDto(Rotulos.Categoria(x.Categoria), x.Total)).OrderByDescending(x => x.Valor).ToList());
    }

    public async Task<RelatorioConsultasDto> ConsultasAsync(FiltroPeriodo filtro, CancellationToken ct = default)
    {
        var (de, ate, inicio, fim) = Periodo(filtro, seisMeses: false);
        var status = await repo.ConsultasPorStatusAsync(inicio, fim, ct);
        return new RelatorioConsultasDto(
            de, ate, status.Sum(s => s.Quantidade), status,
            await repo.ConsultasPorVeterinarioAsync(inicio, fim, ct),
            await repo.ConsultasPorServicoAsync(inicio, fim, ct));
    }

    public async Task<RelatorioFinanceiroDto> FinanceiroAsync(FiltroPeriodo filtro, CancellationToken ct = default)
    {
        var (de, ate, inicio, fim) = Periodo(filtro, seisMeses: false);
        var entradas = await repo.EntradasAsync(inicio, fim, ct);
        var saidas = await repo.SaidasAsync(de, ate, ct);
        var movimentos = entradas.Concat(saidas).OrderBy(m => m.Data).ThenBy(m => m.Tipo).ToList();

        var totalEntradas = entradas.Sum(m => m.Valor);
        var totalSaidas = saidas.Sum(m => m.Valor);
        return new RelatorioFinanceiroDto(de, ate, totalEntradas, totalSaidas, totalEntradas - totalSaidas, movimentos);
    }

    public async Task<ArquivoRelatorio> ConsultasCsvAsync(FiltroPeriodo filtro, CancellationToken ct = default)
    {
        var r = await ConsultasAsync(filtro, ct);
        var csv = new Csv("Grupo", "Item", "Quantidade");
        foreach (var l in r.PorStatus) csv.Linha("Status", l.Rotulo, l.Quantidade.ToString(Pt));
        foreach (var l in r.PorVeterinario) csv.Linha("Veterinário", l.Rotulo, l.Quantidade.ToString(Pt));
        foreach (var l in r.PorServico) csv.Linha("Serviço", l.Rotulo, l.Quantidade.ToString(Pt));
        return new ArquivoRelatorio($"consultas_{r.De:yyyyMMdd}_{r.Ate:yyyyMMdd}.csv", csv.Bytes());
    }

    public async Task<ArquivoRelatorio> FinanceiroCsvAsync(FiltroPeriodo filtro, CancellationToken ct = default)
    {
        var r = await FinanceiroAsync(filtro, ct);
        var csv = new Csv("Data", "Tipo", "Descrição", "Forma/Categoria", "Valor");
        foreach (var m in r.Movimentos)
            csv.Linha(m.Data.ToString("dd/MM/yyyy", Pt), m.Tipo, m.Descricao, m.Detalhe, m.Valor.ToString("0.00", Pt));
        csv.Linha("", "Saldo", "", "", r.Saldo.ToString("0.00", Pt));
        return new ArquivoRelatorio($"financeiro_{r.De:yyyyMMdd}_{r.Ate:yyyyMMdd}.csv", csv.Bytes());
    }

    /// <summary>
    /// CSV para abrir no Excel em português (separador ';', BOM UTF-8). Textos que começam com
    /// = + - @ ganham um apóstrofo na frente, para a planilha não executá-los como fórmula.
    /// </summary>
    private sealed class Csv
    {
        private readonly StringBuilder _texto = new();

        public Csv(params string[] cabecalho) => Linha(cabecalho);

        public void Linha(params string[] campos) =>
            _texto.Append(string.Join(';', campos.Select(Campo))).Append("\r\n");

        private static string Campo(string valor)
        {
            if (valor.Length > 0 && "=+-@\t\r".Contains(valor[0]) && !decimal.TryParse(valor, NumberStyles.Any, Pt, out _))
                valor = "'" + valor;
            return valor.IndexOfAny([';', '"', '\r', '\n']) >= 0 ? $"\"{valor.Replace("\"", "\"\"")}\"" : valor;
        }

        public byte[] Bytes() => [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(_texto.ToString())];
    }
}
