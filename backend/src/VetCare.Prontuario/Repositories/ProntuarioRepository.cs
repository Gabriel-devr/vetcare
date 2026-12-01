using System.Data;
using Microsoft.EntityFrameworkCore;
using VetCare.Prontuario.DTOs;
using VetCare.Prontuario.Entities;
using VetCare.Shared.Paginacao;

namespace VetCare.Prontuario.Repositories;

internal interface IProntuarioRepository
{
    Task<bool> ExisteParaConsultaAsync(Guid consultaId, CancellationToken ct);
    void Adicionar(Atendimento atendimento);
    void Adicionar(Adendo adendo);
    void Adicionar(Anexo anexo);
    void Adicionar(Vacina vacina);
    Task SalvarAsync(CancellationToken ct);

    Task<Atendimento?> ObterAsync(Guid id, CancellationToken ct);
    Task<AtendimentoDto?> ObterDtoAsync(Guid id, CancellationToken ct);
    Task<AtendimentoDto?> ObterDtoPorConsultaAsync(Guid consultaId, CancellationToken ct);
    Task<Anexo?> ObterAnexoAsync(Guid atendimentoId, Guid anexoId, CancellationToken ct);
    Task<PaginaResultado<HistoricoItemDto>> HistoricoAsync(Guid animalId, PaginaQuery pagina, CancellationToken ct);

    Task<List<Vacina>> VacinasDoAnimalAsync(Guid animalId, CancellationToken ct);
    Task<List<Vacina>> VacinasParaLembreteAsync(DateOnly hoje, DateOnly limite, CancellationToken ct);

    Task<T> EmTransacaoAsync<T>(Func<Task<T>> acao, CancellationToken ct);
}

internal sealed class ProntuarioRepository(DbContext db) : IProntuarioRepository
{
    private IQueryable<Atendimento> Atendimentos => db.Set<Atendimento>();
    private IQueryable<Vacina> Vacinas => db.Set<Vacina>();

    public Task<bool> ExisteParaConsultaAsync(Guid consultaId, CancellationToken ct) =>
        Atendimentos.AnyAsync(a => a.ConsultaId == consultaId, ct);

    public void Adicionar(Atendimento atendimento) => db.Add(atendimento);
    public void Adicionar(Adendo adendo) => db.Add(adendo);
    public void Adicionar(Anexo anexo) => db.Add(anexo);
    public void Adicionar(Vacina vacina) => db.Add(vacina);
    public Task SalvarAsync(CancellationToken ct) => db.SaveChangesAsync(ct);

    public Task<Atendimento?> ObterAsync(Guid id, CancellationToken ct) =>
        Atendimentos.FirstOrDefaultAsync(a => a.Id == id, ct);

    private static IQueryable<AtendimentoDto> Projetar(IQueryable<Atendimento> q) =>
        q.Select(a => new AtendimentoDto(
            a.Id, a.ConsultaId, a.DataAtendimento,
            a.AnimalId, a.Animal.Nome, a.VeterinarioId, a.Veterinario.Usuario.Nome,
            a.Queixa, a.Diagnostico, a.Procedimentos, a.Observacoes, a.Peso, a.Temperatura,
            a.Prescricoes.OrderBy(p => p.CriadoEm).ThenBy(p => p.Medicamento)
                .Select(p => new PrescricaoItemDto(p.Id, p.Medicamento, p.Dose, p.Frequencia, p.Duracao)).ToList(),
            a.Adendos.OrderBy(x => x.CriadoEm)
                .Select(x => new AdendoDto(x.Id, x.Texto, x.UsuarioId, x.AutorNome, x.CriadoEm)).ToList(),
            a.Anexos.OrderBy(x => x.CriadoEm)
                .Select(x => new AnexoDto(x.Id, x.AtendimentoId, x.NomeArquivo, x.TipoConteudo, x.TamanhoBytes, x.CriadoEm)).ToList()));

    public Task<AtendimentoDto?> ObterDtoAsync(Guid id, CancellationToken ct) =>
        Projetar(Atendimentos.AsNoTracking().Where(a => a.Id == id)).FirstOrDefaultAsync(ct);

    public Task<AtendimentoDto?> ObterDtoPorConsultaAsync(Guid consultaId, CancellationToken ct) =>
        Projetar(Atendimentos.AsNoTracking().Where(a => a.ConsultaId == consultaId)).FirstOrDefaultAsync(ct);

    public Task<Anexo?> ObterAnexoAsync(Guid atendimentoId, Guid anexoId, CancellationToken ct) =>
        db.Set<Anexo>().AsNoTracking().FirstOrDefaultAsync(a => a.Id == anexoId && a.AtendimentoId == atendimentoId, ct);

    public async Task<PaginaResultado<HistoricoItemDto>> HistoricoAsync(Guid animalId, PaginaQuery pagina, CancellationToken ct)
    {
        var q = Atendimentos.AsNoTracking().Where(a => a.AnimalId == animalId);
        var total = await q.CountAsync(ct);
        var itens = await q
            .OrderByDescending(a => a.DataAtendimento)
            .Skip(pagina.Pular).Take(pagina.TamanhoPagina)
            .Select(a => new HistoricoItemDto(
                a.Id, a.ConsultaId, a.DataAtendimento, a.Veterinario.Usuario.Nome,
                a.Queixa, a.Diagnostico, a.Prescricoes.Count, a.Adendos.Count))
            .ToListAsync(ct);
        return new PaginaResultado<HistoricoItemDto>(itens, pagina.Pagina, pagina.TamanhoPagina, total);
    }

    public Task<List<Vacina>> VacinasDoAnimalAsync(Guid animalId, CancellationToken ct) =>
        Vacinas.AsNoTracking()
            .Include(v => v.Animal).Include(v => v.Veterinario).ThenInclude(x => x.Usuario)
            .Where(v => v.AnimalId == animalId)
            .OrderByDescending(v => v.DataAplicacao).ThenByDescending(v => v.CriadoEm)
            .ToListAsync(ct);

    /// <summary>
    /// Doses com próxima dose até o limite, ainda sem lembrete, e que não foram substituídas por
    /// uma aplicação mais recente do mesmo tipo.
    /// </summary>
    public Task<List<Vacina>> VacinasParaLembreteAsync(DateOnly hoje, DateOnly limite, CancellationToken ct) =>
        Vacinas
            .Where(v => v.ProximaDose != null && v.ProximaDose >= hoje && v.ProximaDose <= limite &&
                        v.LembreteEnviadoEm == null &&
                        !db.Set<Vacina>().Any(o => o.AnimalId == v.AnimalId && o.Tipo == v.Tipo && o.DataAplicacao > v.DataAplicacao))
            .ToListAsync(ct);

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
