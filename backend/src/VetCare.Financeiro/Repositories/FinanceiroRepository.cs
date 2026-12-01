using System.Data;
using Microsoft.EntityFrameworkCore;
using VetCare.Agenda.Entities;
using VetCare.Financeiro.DTOs;
using VetCare.Financeiro.Entities;
using VetCare.Shared.Paginacao;

namespace VetCare.Financeiro.Repositories;

internal interface IFinanceiroRepository
{
    Task<bool> ExistePagamentoConfirmadoAsync(Guid consultaId, CancellationToken ct);
    void Adicionar(Pagamento pagamento);
    Task<Pagamento?> ObterPagamentoAsync(Guid id, CancellationToken ct);
    Task<PagamentoDto?> ObterPagamentoDtoAsync(Guid id, CancellationToken ct);
    Task<PaginaResultado<PagamentoDto>> ListarPagamentosAsync(FiltroPagamentos filtro, PaginaQuery pagina, CancellationToken ct);
    Task<PaginaResultado<PendentePagamentoDto>> ListarPendentesAsync(PaginaQuery pagina, CancellationToken ct);

    void Adicionar(Despesa despesa);
    void Remover(Despesa despesa);
    Task<Despesa?> ObterDespesaAsync(Guid id, CancellationToken ct);
    Task<PaginaResultado<DespesaDto>> ListarDespesasAsync(FiltroDespesas filtro, PaginaQuery pagina, CancellationToken ct);

    Task SalvarAsync(CancellationToken ct);
    Task<T> EmTransacaoAsync<T>(Func<Task<T>> acao, CancellationToken ct);
}

internal sealed class FinanceiroRepository(DbContext db) : IFinanceiroRepository
{
    private IQueryable<Pagamento> Pagamentos => db.Set<Pagamento>();
    private IQueryable<Despesa> Despesas => db.Set<Despesa>();

    public Task<bool> ExistePagamentoConfirmadoAsync(Guid consultaId, CancellationToken ct) =>
        Pagamentos.AnyAsync(p => p.ConsultaId == consultaId && p.Status == StatusPagamento.Confirmado, ct);

    public void Adicionar(Pagamento pagamento) => db.Add(pagamento);
    public void Adicionar(Despesa despesa) => db.Add(despesa);
    public void Remover(Despesa despesa) => db.Remove(despesa);

    public Task<Pagamento?> ObterPagamentoAsync(Guid id, CancellationToken ct) =>
        Pagamentos.FirstOrDefaultAsync(p => p.Id == id, ct);

    private static IQueryable<PagamentoDto> Projetar(IQueryable<Pagamento> q) =>
        q.Select(p => new PagamentoDto(
            p.Id, p.ConsultaId, p.Consulta.DataHora, p.Consulta.Animal.Nome, p.Consulta.Animal.Tutor.Nome,
            p.Consulta.Servico.Nome, p.Valor, p.Forma, p.DataPagamento, p.Status, p.MotivoEstorno,
            p.RegistradoPorUsuarioId));

    public Task<PagamentoDto?> ObterPagamentoDtoAsync(Guid id, CancellationToken ct) =>
        Projetar(Pagamentos.AsNoTracking().Where(p => p.Id == id)).FirstOrDefaultAsync(ct);

    public async Task<PaginaResultado<PagamentoDto>> ListarPagamentosAsync(FiltroPagamentos f, PaginaQuery pagina, CancellationToken ct)
    {
        var q = Pagamentos.AsNoTracking();
        if (f.ConsultaId is { } consulta) q = q.Where(p => p.ConsultaId == consulta);
        if (f.Status is { } status) q = q.Where(p => p.Status == status);
        if (f.De is { } de) q = q.Where(p => p.DataPagamento >= de.ToDateTime(TimeOnly.MinValue));
        if (f.Ate is { } ate) q = q.Where(p => p.DataPagamento < ate.AddDays(1).ToDateTime(TimeOnly.MinValue));

        var total = await q.CountAsync(ct);
        var itens = await Projetar(q.OrderByDescending(p => p.DataPagamento).Skip(pagina.Pular).Take(pagina.TamanhoPagina)).ToListAsync(ct);
        return new PaginaResultado<PagamentoDto>(itens, pagina.Pagina, pagina.TamanhoPagina, total);
    }

    public async Task<PaginaResultado<PendentePagamentoDto>> ListarPendentesAsync(PaginaQuery pagina, CancellationToken ct)
    {
        var q = db.Set<Consulta>().AsNoTracking()
            .Where(c => c.Status == StatusConsulta.Realizada &&
                        !db.Set<Pagamento>().Any(p => p.ConsultaId == c.Id && p.Status == StatusPagamento.Confirmado));

        var total = await q.CountAsync(ct);
        var itens = await q.OrderBy(c => c.DataHora)
            .Skip(pagina.Pular).Take(pagina.TamanhoPagina)
            .Select(c => new PendentePagamentoDto(c.Id, c.DataHora, c.Animal.Nome, c.Animal.Tutor.Nome, c.Servico.Nome, c.Servico.Preco))
            .ToListAsync(ct);
        return new PaginaResultado<PendentePagamentoDto>(itens, pagina.Pagina, pagina.TamanhoPagina, total);
    }

    public Task<Despesa?> ObterDespesaAsync(Guid id, CancellationToken ct) =>
        Despesas.FirstOrDefaultAsync(d => d.Id == id, ct);

    public async Task<PaginaResultado<DespesaDto>> ListarDespesasAsync(FiltroDespesas f, PaginaQuery pagina, CancellationToken ct)
    {
        var q = Despesas.AsNoTracking();
        if (f.Categoria is { } categoria) q = q.Where(d => d.Categoria == categoria);
        if (f.De is { } de) q = q.Where(d => d.Data >= de);
        if (f.Ate is { } ate) q = q.Where(d => d.Data <= ate);

        var total = await q.CountAsync(ct);
        var itens = await q.OrderByDescending(d => d.Data).ThenByDescending(d => d.CriadoEm)
            .Skip(pagina.Pular).Take(pagina.TamanhoPagina)
            .Select(d => new DespesaDto(d.Id, d.Descricao, d.Categoria, d.Valor, d.Data, d.RegistradoPorUsuarioId))
            .ToListAsync(ct);
        return new PaginaResultado<DespesaDto>(itens, pagina.Pagina, pagina.TamanhoPagina, total);
    }

    public Task SalvarAsync(CancellationToken ct) => db.SaveChangesAsync(ct);

    public Task<T> EmTransacaoAsync<T>(Func<Task<T>> acao, CancellationToken ct)
    {
        var estrategia = db.Database.CreateExecutionStrategy();
        return estrategia.ExecuteAsync(async () =>
        {
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
            var resultado = await acao();
            await tx.CommitAsync(ct);
            return resultado;
        });
    }
}
