using System.Data;
using Microsoft.EntityFrameworkCore;
using VetCare.Agenda.DTOs;
using VetCare.Agenda.Entities;
using VetCare.Shared.Paginacao;

namespace VetCare.Agenda.Repositories;

internal interface IConsultaRepository
{
    Task<bool> ExisteConflitoAsync(Guid veterinarioId, DateTime inicio, DateTime fim, Guid? ignorarId, CancellationToken ct);
    Task<IReadOnlyList<(DateTime Inicio, DateTime Fim)>> HorariosOcupadosAsync(Guid veterinarioId, DateOnly data, CancellationToken ct);
    Task<PaginaResultado<ConsultaDto>> ListarAsync(FiltroConsultas filtro, PaginaQuery pagina, CancellationToken ct);
    Task<ConsultaDto?> ObterDtoAsync(Guid id, CancellationToken ct);
    Task<Consulta?> ObterAsync(Guid id, CancellationToken ct);
    void Adicionar(Consulta consulta);
    Task SalvarAsync(CancellationToken ct);

    /// <summary>
    /// Executa a ação numa transação SERIALIZABLE: a checagem de conflito e o INSERT acontecem juntos,
    /// então dois agendamentos simultâneos sobrepostos não passam.
    /// </summary>
    Task<T> EmTransacaoAsync<T>(Func<Task<T>> acao, CancellationToken ct);
}

internal sealed class ConsultaRepository(DbContext db) : IConsultaRepository
{
    private IQueryable<Consulta> Consultas => db.Set<Consulta>();

    public Task<bool> ExisteConflitoAsync(Guid veterinarioId, DateTime inicio, DateTime fim, Guid? ignorarId, CancellationToken ct) =>
        Consultas.AnyAsync(c =>
            c.VeterinarioId == veterinarioId &&
            c.Status == StatusConsulta.Agendada &&
            c.Id != ignorarId &&
            c.DataHora < fim && c.DataHoraFim > inicio, ct);

    public async Task<IReadOnlyList<(DateTime Inicio, DateTime Fim)>> HorariosOcupadosAsync(
        Guid veterinarioId, DateOnly data, CancellationToken ct)
    {
        var inicioDia = data.ToDateTime(TimeOnly.MinValue);
        var fimDia = inicioDia.AddDays(1);
        var lista = await Consultas.AsNoTracking()
            .Where(c => c.VeterinarioId == veterinarioId && c.Status == StatusConsulta.Agendada &&
                        c.DataHora < fimDia && c.DataHoraFim > inicioDia)
            .Select(c => new { c.DataHora, c.DataHoraFim })
            .ToListAsync(ct);
        return lista.Select(c => (c.DataHora, c.DataHoraFim)).ToList();
    }

    private static IQueryable<ConsultaDto> Projetar(IQueryable<Consulta> q) =>
        q.Select(c => new ConsultaDto(
            c.Id, c.DataHora, c.DataHoraFim, c.Status, c.MotivoCancelamento,
            c.AnimalId, c.Animal.Nome, c.Animal.TutorId, c.Animal.Tutor.Nome,
            c.VeterinarioId, c.Veterinario.Usuario.Nome,
            c.ServicoId, c.Servico.Nome));

    public async Task<PaginaResultado<ConsultaDto>> ListarAsync(FiltroConsultas f, PaginaQuery pagina, CancellationToken ct)
    {
        var q = Consultas.AsNoTracking();

        var inicio = f.Data ?? f.DataInicio;
        var fim = f.Data ?? f.DataFim;
        if (inicio is { } di) q = q.Where(c => c.DataHora >= di.ToDateTime(TimeOnly.MinValue));
        if (fim is { } df) q = q.Where(c => c.DataHora < df.AddDays(1).ToDateTime(TimeOnly.MinValue));
        if (f.VeterinarioId is { } vet) q = q.Where(c => c.VeterinarioId == vet);
        if (f.AnimalId is { } animal) q = q.Where(c => c.AnimalId == animal);
        if (f.TutorId is { } tutor) q = q.Where(c => c.Animal.TutorId == tutor);
        if (f.Status is { } status) q = q.Where(c => c.Status == status);

        var total = await q.CountAsync(ct);
        var itens = await Projetar(q.OrderBy(c => c.DataHora).Skip(pagina.Pular).Take(pagina.TamanhoPagina)).ToListAsync(ct);
        return new PaginaResultado<ConsultaDto>(itens, pagina.Pagina, pagina.TamanhoPagina, total);
    }

    public Task<ConsultaDto?> ObterDtoAsync(Guid id, CancellationToken ct) =>
        Projetar(Consultas.AsNoTracking().Where(c => c.Id == id)).FirstOrDefaultAsync(ct);

    public Task<Consulta?> ObterAsync(Guid id, CancellationToken ct) => Consultas.FirstOrDefaultAsync(c => c.Id == id, ct);

    public void Adicionar(Consulta consulta) => db.Add(consulta);

    public Task SalvarAsync(CancellationToken ct) => db.SaveChangesAsync(ct);

    public Task<T> EmTransacaoAsync<T>(Func<Task<T>> acao, CancellationToken ct)
    {
        // A estratégia de execução (retry em falhas transitórias de rede) exige que a transação
        // seja aberta dentro dela.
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
