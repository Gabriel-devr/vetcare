using Microsoft.EntityFrameworkCore;
using VetCare.Cadastros.DTOs;
using VetCare.Cadastros.Entities;
using VetCare.Shared.Paginacao;

namespace VetCare.Cadastros.Repositories;

internal interface ITutorRepository
{
    Task<PaginaResultado<TutorDto>> ListarAsync(PaginaQuery pagina, string? busca, CancellationToken ct);
    Task<TutorDto?> ObterDtoAsync(Guid id, CancellationToken ct);
    Task<TutorDto?> ObterDtoPorUsuarioAsync(Guid usuarioId, CancellationToken ct);
    Task<Tutor?> ObterAsync(Guid id, CancellationToken ct);
    Task<bool> CpfEmUsoAsync(string cpf, Guid? ignorarId, CancellationToken ct);
    Task<bool> UsuarioEmUsoAsync(Guid usuarioId, Guid? ignorarId, CancellationToken ct);
    Task<bool> PossuiAnimaisAsync(Guid id, CancellationToken ct);
    void Adicionar(Tutor tutor);
    void Remover(Tutor tutor);
    Task SalvarAsync(CancellationToken ct);
}

internal sealed class TutorRepository(DbContext db) : ITutorRepository
{
    private IQueryable<Tutor> Tutores => db.Set<Tutor>();

    private static IQueryable<TutorDto> Projetar(IQueryable<Tutor> q) =>
        q.Select(t => new TutorDto(t.Id, t.Nome, t.Cpf, t.Telefone, t.Email, t.Endereco,
            t.AceitaEmails, t.UsuarioId, t.Animais.Count));

    public async Task<PaginaResultado<TutorDto>> ListarAsync(PaginaQuery pagina, string? busca, CancellationToken ct)
    {
        var q = Tutores.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(busca))
        {
            var termo = busca.Trim().ToLower();
            var digitos = new string(busca.Where(char.IsDigit).ToArray());
            q = digitos.Length > 0
                ? q.Where(t => t.Nome.ToLower().Contains(termo) || t.Cpf.Contains(digitos))
                : q.Where(t => t.Nome.ToLower().Contains(termo));
        }

        var total = await q.CountAsync(ct);
        var itens = await Projetar(q.OrderBy(t => t.Nome).Skip(pagina.Pular).Take(pagina.TamanhoPagina)).ToListAsync(ct);
        return new PaginaResultado<TutorDto>(itens, pagina.Pagina, pagina.TamanhoPagina, total);
    }

    public Task<TutorDto?> ObterDtoAsync(Guid id, CancellationToken ct) =>
        Projetar(Tutores.AsNoTracking().Where(t => t.Id == id)).FirstOrDefaultAsync(ct);

    public Task<TutorDto?> ObterDtoPorUsuarioAsync(Guid usuarioId, CancellationToken ct) =>
        Projetar(Tutores.AsNoTracking().Where(t => t.UsuarioId == usuarioId)).FirstOrDefaultAsync(ct);

    public Task<Tutor?> ObterAsync(Guid id, CancellationToken ct) => Tutores.FirstOrDefaultAsync(t => t.Id == id, ct);

    public Task<bool> CpfEmUsoAsync(string cpf, Guid? ignorarId, CancellationToken ct) =>
        Tutores.AnyAsync(t => t.Cpf == cpf && t.Id != ignorarId, ct);

    public Task<bool> UsuarioEmUsoAsync(Guid usuarioId, Guid? ignorarId, CancellationToken ct) =>
        Tutores.AnyAsync(t => t.UsuarioId == usuarioId && t.Id != ignorarId, ct);

    public Task<bool> PossuiAnimaisAsync(Guid id, CancellationToken ct) =>
        db.Set<Animal>().AnyAsync(a => a.TutorId == id, ct);

    public void Adicionar(Tutor tutor) => db.Add(tutor);
    public void Remover(Tutor tutor) => db.Remove(tutor);
    public Task SalvarAsync(CancellationToken ct) => db.SaveChangesAsync(ct);
}

internal interface IAnimalRepository
{
    Task<PaginaResultado<AnimalDto>> ListarAsync(PaginaQuery pagina, string? busca, Guid? tutorId, CancellationToken ct);
    Task<AnimalDto?> ObterDtoAsync(Guid id, CancellationToken ct);
    Task<Animal?> ObterAsync(Guid id, CancellationToken ct);
    Task<bool> TutorExisteAsync(Guid tutorId, CancellationToken ct);
    void Adicionar(Animal animal);
    void Remover(Animal animal);
    Task SalvarAsync(CancellationToken ct);
}

internal sealed class AnimalRepository(DbContext db) : IAnimalRepository
{
    private IQueryable<Animal> Animais => db.Set<Animal>();

    private static IQueryable<AnimalDto> Projetar(IQueryable<Animal> q) =>
        q.Select(a => new AnimalDto(a.Id, a.Nome, a.Especie, a.Raca, a.Sexo, a.DataNascimento,
            a.Peso, a.Observacoes, a.TutorId, a.Tutor.Nome));

    public async Task<PaginaResultado<AnimalDto>> ListarAsync(
        PaginaQuery pagina, string? busca, Guid? tutorId, CancellationToken ct)
    {
        var q = Animais.AsNoTracking();
        if (tutorId is not null) q = q.Where(a => a.TutorId == tutorId);
        if (!string.IsNullOrWhiteSpace(busca))
        {
            var termo = busca.Trim().ToLower();
            q = q.Where(a => a.Nome.ToLower().Contains(termo) || a.Tutor.Nome.ToLower().Contains(termo));
        }

        var total = await q.CountAsync(ct);
        var itens = await Projetar(q.OrderBy(a => a.Nome).Skip(pagina.Pular).Take(pagina.TamanhoPagina)).ToListAsync(ct);
        return new PaginaResultado<AnimalDto>(itens, pagina.Pagina, pagina.TamanhoPagina, total);
    }

    public Task<AnimalDto?> ObterDtoAsync(Guid id, CancellationToken ct) =>
        Projetar(Animais.AsNoTracking().Where(a => a.Id == id)).FirstOrDefaultAsync(ct);

    public Task<Animal?> ObterAsync(Guid id, CancellationToken ct) => Animais.FirstOrDefaultAsync(a => a.Id == id, ct);

    public Task<bool> TutorExisteAsync(Guid tutorId, CancellationToken ct) => db.Set<Tutor>().AnyAsync(t => t.Id == tutorId, ct);

    public void Adicionar(Animal animal) => db.Add(animal);
    public void Remover(Animal animal) => db.Remove(animal);
    public Task SalvarAsync(CancellationToken ct) => db.SaveChangesAsync(ct);
}

/// <summary>Veterinários, serviços e configuração da clínica (REQ 06).</summary>
internal interface ICatalogoRepository
{
    Task<List<VeterinarioDto>> ListarVeterinariosAsync(Func<IQueryable<Veterinario>, IQueryable<Veterinario>> filtro, CancellationToken ct);
    Task<Veterinario?> ObterVeterinarioAsync(Guid id, CancellationToken ct);
    Task<bool> CrmvEmUsoAsync(string crmv, Guid? ignorarId, CancellationToken ct);

    Task<List<ServicoDto>> ListarServicosAsync(bool somenteAtivos, Guid? id, CancellationToken ct);
    Task<Servico?> ObterServicoAsync(Guid id, CancellationToken ct);
    Task<bool> NomeServicoEmUsoAsync(string nome, Guid? ignorarId, CancellationToken ct);

    Task<Configuracao?> ObterConfiguracaoAsync(CancellationToken ct);
    Task<Configuracao?> ObterConfiguracaoParaEdicaoAsync(CancellationToken ct);

    void Adicionar(object entidade);
    Task SalvarAsync(CancellationToken ct);
    Task<T> EmTransacaoAsync<T>(Func<Task<T>> acao, CancellationToken ct);
}

internal sealed class CatalogoRepository(DbContext db) : ICatalogoRepository
{
    public Task<List<VeterinarioDto>> ListarVeterinariosAsync(
        Func<IQueryable<Veterinario>, IQueryable<Veterinario>> filtro, CancellationToken ct) =>
        filtro(db.Set<Veterinario>().AsNoTracking())
            .OrderBy(v => v.Usuario.Nome)
            .Select(v => new VeterinarioDto(v.Id, v.UsuarioId, v.Usuario.Nome, v.Usuario.Email!, v.Crmv,
                v.Especialidade, v.Usuario.Ativo))
            .ToListAsync(ct);

    public Task<Veterinario?> ObterVeterinarioAsync(Guid id, CancellationToken ct) =>
        db.Set<Veterinario>().FirstOrDefaultAsync(v => v.Id == id, ct);

    public Task<bool> CrmvEmUsoAsync(string crmv, Guid? ignorarId, CancellationToken ct) =>
        db.Set<Veterinario>().AnyAsync(v => v.Crmv == crmv && v.Id != ignorarId, ct);

    public Task<List<ServicoDto>> ListarServicosAsync(bool somenteAtivos, Guid? id, CancellationToken ct)
    {
        var q = db.Set<Servico>().AsNoTracking();
        if (somenteAtivos) q = q.Where(s => s.Ativo);
        if (id is not null) q = q.Where(s => s.Id == id);
        return q.OrderBy(s => s.Nome)
            .Select(s => new ServicoDto(s.Id, s.Nome, s.Preco, s.DuracaoMinutos, s.Ativo))
            .ToListAsync(ct);
    }

    public Task<Servico?> ObterServicoAsync(Guid id, CancellationToken ct) =>
        db.Set<Servico>().FirstOrDefaultAsync(s => s.Id == id, ct);

    public Task<bool> NomeServicoEmUsoAsync(string nome, Guid? ignorarId, CancellationToken ct)
    {
        var minusculo = nome.ToLower();
        return db.Set<Servico>().AnyAsync(s => s.Nome.ToLower() == minusculo && s.Id != ignorarId, ct);
    }

    public Task<Configuracao?> ObterConfiguracaoAsync(CancellationToken ct) =>
        db.Set<Configuracao>().AsNoTracking().OrderBy(c => c.CriadoEm).FirstOrDefaultAsync(ct);

    public Task<Configuracao?> ObterConfiguracaoParaEdicaoAsync(CancellationToken ct) =>
        db.Set<Configuracao>().OrderBy(c => c.CriadoEm).FirstOrDefaultAsync(ct);

    public void Adicionar(object entidade) => db.Add(entidade);

    public Task SalvarAsync(CancellationToken ct) => db.SaveChangesAsync(ct);

    public Task<T> EmTransacaoAsync<T>(Func<Task<T>> acao, CancellationToken ct)
    {
        // A estratégia de execução (retry em falhas transitórias) exige abrir a transação dentro dela.
        var estrategia = db.Database.CreateExecutionStrategy();
        return estrategia.ExecuteAsync(async () =>
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var resultado = await acao();
            await tx.CommitAsync(ct);
            return resultado;
        });
    }
}
