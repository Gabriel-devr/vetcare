using Microsoft.EntityFrameworkCore;
using VetCare.Agenda.Entities;
using VetCare.Financeiro.Entities;
using VetCare.Relatorios.DTOs;

namespace VetCare.Relatorios.Repositories;

internal record TotalMes(int Ano, int Mes, decimal Total);

internal interface IRelatorioRepository
{
    Task<List<TotalMes>> ReceitaPorMesAsync(DateTime inicio, DateTime fimExclusivo, CancellationToken ct);
    Task<List<TotalMes>> DespesaPorMesAsync(DateOnly de, DateOnly ate, CancellationToken ct);
    Task<List<(FormaPagamento Forma, decimal Total)>> ReceitaPorFormaAsync(DateTime inicio, DateTime fimExclusivo, CancellationToken ct);
    Task<List<(CategoriaDespesa Categoria, decimal Total)>> DespesaPorCategoriaAsync(DateOnly de, DateOnly ate, CancellationToken ct);
    Task<int> ContarRealizadasAsync(DateTime inicio, DateTime fimExclusivo, CancellationToken ct);
    Task<(int Quantidade, decimal Valor)> AReceberAsync(DateTime inicio, DateTime fimExclusivo, CancellationToken ct);
    Task<List<LinhaConsultasDto>> ConsultasPorStatusAsync(DateTime inicio, DateTime fimExclusivo, CancellationToken ct);
    Task<List<LinhaConsultasDto>> ConsultasPorVeterinarioAsync(DateTime inicio, DateTime fimExclusivo, CancellationToken ct);
    Task<List<LinhaConsultasDto>> ConsultasPorServicoAsync(DateTime inicio, DateTime fimExclusivo, CancellationToken ct);
    Task<List<MovimentoFinanceiroDto>> EntradasAsync(DateTime inicio, DateTime fimExclusivo, CancellationToken ct);
    Task<List<MovimentoFinanceiroDto>> SaidasAsync(DateOnly de, DateOnly ate, CancellationToken ct);
}

/// <summary>Consultas de leitura (AsNoTracking). Nada aqui grava no banco.</summary>
internal sealed class RelatorioRepository(DbContext db) : IRelatorioRepository
{
    private IQueryable<Pagamento> Receitas(DateTime inicio, DateTime fim) =>
        db.Set<Pagamento>().AsNoTracking()
            .Where(p => p.Status == StatusPagamento.Confirmado && p.DataPagamento >= inicio && p.DataPagamento < fim);

    private IQueryable<Despesa> Despesas(DateOnly de, DateOnly ate) =>
        db.Set<Despesa>().AsNoTracking().Where(d => d.Data >= de && d.Data <= ate);

    private IQueryable<Consulta> Consultas(DateTime inicio, DateTime fim) =>
        db.Set<Consulta>().AsNoTracking().Where(c => c.DataHora >= inicio && c.DataHora < fim);

    public Task<List<TotalMes>> ReceitaPorMesAsync(DateTime inicio, DateTime fim, CancellationToken ct) =>
        Receitas(inicio, fim)
            .GroupBy(p => new { p.DataPagamento.Year, p.DataPagamento.Month })
            .Select(g => new TotalMes(g.Key.Year, g.Key.Month, g.Sum(p => p.Valor)))
            .ToListAsync(ct);

    public Task<List<TotalMes>> DespesaPorMesAsync(DateOnly de, DateOnly ate, CancellationToken ct) =>
        Despesas(de, ate)
            .GroupBy(d => new { d.Data.Year, d.Data.Month })
            .Select(g => new TotalMes(g.Key.Year, g.Key.Month, g.Sum(d => d.Valor)))
            .ToListAsync(ct);

    public async Task<List<(FormaPagamento Forma, decimal Total)>> ReceitaPorFormaAsync(DateTime inicio, DateTime fim, CancellationToken ct) =>
        (await Receitas(inicio, fim).GroupBy(p => p.Forma)
            .Select(g => new { Forma = g.Key, Total = g.Sum(p => p.Valor) }).ToListAsync(ct))
        .Select(x => (x.Forma, x.Total)).ToList();

    public async Task<List<(CategoriaDespesa Categoria, decimal Total)>> DespesaPorCategoriaAsync(DateOnly de, DateOnly ate, CancellationToken ct) =>
        (await Despesas(de, ate).GroupBy(d => d.Categoria)
            .Select(g => new { Categoria = g.Key, Total = g.Sum(d => d.Valor) }).ToListAsync(ct))
        .Select(x => (x.Categoria, x.Total)).ToList();

    public Task<int> ContarRealizadasAsync(DateTime inicio, DateTime fim, CancellationToken ct) =>
        Consultas(inicio, fim).CountAsync(c => c.Status == StatusConsulta.Realizada, ct);

    public async Task<(int Quantidade, decimal Valor)> AReceberAsync(DateTime inicio, DateTime fim, CancellationToken ct)
    {
        var precos = await Consultas(inicio, fim)
            .Where(c => c.Status == StatusConsulta.Realizada &&
                        !db.Set<Pagamento>().Any(p => p.ConsultaId == c.Id && p.Status == StatusPagamento.Confirmado))
            .Select(c => c.Servico.Preco)
            .ToListAsync(ct);
        return (precos.Count, precos.Sum());
    }

    public async Task<List<LinhaConsultasDto>> ConsultasPorStatusAsync(DateTime inicio, DateTime fim, CancellationToken ct) =>
        (await Consultas(inicio, fim).GroupBy(c => c.Status)
            .Select(g => new { Status = g.Key, Qtd = g.Count() }).ToListAsync(ct))
        .Select(x => new LinhaConsultasDto(Rotulos.Status(x.Status), x.Qtd)).OrderBy(l => l.Rotulo).ToList();

    public async Task<List<LinhaConsultasDto>> ConsultasPorVeterinarioAsync(DateTime inicio, DateTime fim, CancellationToken ct) =>
        (await Consultas(inicio, fim).Where(c => c.Status != StatusConsulta.Cancelada)
            .GroupBy(c => c.Veterinario.Usuario.Nome)
            .Select(g => new { Nome = g.Key, Qtd = g.Count() }).ToListAsync(ct))
        .Select(x => new LinhaConsultasDto(x.Nome, x.Qtd)).OrderByDescending(l => l.Quantidade).ThenBy(l => l.Rotulo).ToList();

    public async Task<List<LinhaConsultasDto>> ConsultasPorServicoAsync(DateTime inicio, DateTime fim, CancellationToken ct) =>
        (await Consultas(inicio, fim).Where(c => c.Status != StatusConsulta.Cancelada)
            .GroupBy(c => c.Servico.Nome)
            .Select(g => new { Nome = g.Key, Qtd = g.Count() }).ToListAsync(ct))
        .Select(x => new LinhaConsultasDto(x.Nome, x.Qtd)).OrderByDescending(l => l.Quantidade).ThenBy(l => l.Rotulo).ToList();

    public async Task<List<MovimentoFinanceiroDto>> EntradasAsync(DateTime inicio, DateTime fim, CancellationToken ct) =>
        (await Receitas(inicio, fim)
            .Select(p => new { p.DataPagamento, Animal = p.Consulta.Animal.Nome, Servico = p.Consulta.Servico.Nome, p.Forma, p.Valor })
            .ToListAsync(ct))
        .Select(p => new MovimentoFinanceiroDto(p.DataPagamento, "Entrada", $"{p.Servico} — {p.Animal}", Rotulos.Forma(p.Forma), p.Valor))
        .ToList();

    public async Task<List<MovimentoFinanceiroDto>> SaidasAsync(DateOnly de, DateOnly ate, CancellationToken ct) =>
        (await Despesas(de, ate).Select(d => new { d.Data, d.Descricao, d.Categoria, d.Valor }).ToListAsync(ct))
        .Select(d => new MovimentoFinanceiroDto(d.Data.ToDateTime(TimeOnly.MinValue), "Saída", d.Descricao, Rotulos.Categoria(d.Categoria), d.Valor))
        .ToList();
}
