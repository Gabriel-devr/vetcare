using VetCare.Cadastros.Contracts;
using VetCare.Cadastros.DTOs;
using VetCare.Cadastros.Entities;
using VetCare.Cadastros.Repositories;
using VetCare.Shared.Erros;
using VetCare.Shared.Paginacao;
using VetCare.Shared.Tempo;

namespace VetCare.Cadastros.Services;

internal sealed class AnimalService(IAnimalRepository repositorio, IRelogioClinica relogio) : IAnimalService
{
    public Task<PaginaResultado<AnimalDto>> ListarAsync(
        PaginaQuery pagina, string? busca, Guid? tutorId, CancellationToken ct = default) =>
        repositorio.ListarAsync(pagina, busca, tutorId, ct);

    public async Task<AnimalDto> ObterAsync(Guid id, CancellationToken ct = default) =>
        await repositorio.ObterDtoAsync(id, ct) ?? throw NaoEncontradoException.Para("Animal", id);

    public Task<AnimalDto?> BuscarAsync(Guid id, CancellationToken ct = default) => repositorio.ObterDtoAsync(id, ct);

    public async Task<AnimalDto> CriarAsync(SalvarAnimalDto dto, CancellationToken ct = default)
    {
        var animal = new Animal();
        await AplicarAsync(animal, dto, ct);
        repositorio.Adicionar(animal);
        await repositorio.SalvarAsync(ct);
        return await ObterAsync(animal.Id, ct);
    }

    public async Task<AnimalDto> AtualizarAsync(Guid id, SalvarAnimalDto dto, CancellationToken ct = default)
    {
        var animal = await repositorio.ObterAsync(id, ct) ?? throw NaoEncontradoException.Para("Animal", id);
        await AplicarAsync(animal, dto, ct);
        await repositorio.SalvarAsync(ct);
        return await ObterAsync(id, ct);
    }

    /// <summary>
    /// Se o animal tiver consultas, a chave estrangeira do banco impede a exclusão
    /// e a API devolve 409 (o Cadastros não conhece a Agenda, para não criar dependência circular).
    /// </summary>
    public async Task ExcluirAsync(Guid id, CancellationToken ct = default)
    {
        var animal = await repositorio.ObterAsync(id, ct) ?? throw NaoEncontradoException.Para("Animal", id);
        repositorio.Remover(animal);
        await repositorio.SalvarAsync(ct);
    }

    private async Task AplicarAsync(Animal animal, SalvarAnimalDto dto, CancellationToken ct)
    {
        if (!await repositorio.TutorExisteAsync(dto.TutorId, ct))
            throw new RegraNegocioException("Tutor informado não existe.");

        if (dto.DataNascimento is { } nascimento && nascimento > DateOnly.FromDateTime(relogio.AgoraLocal))
            throw new RegraNegocioException("A data de nascimento não pode estar no futuro.");

        animal.Nome = dto.Nome.Trim();
        animal.Especie = dto.Especie.Trim();
        animal.Raca = dto.Raca?.Trim();
        animal.Sexo = dto.Sexo;
        animal.DataNascimento = dto.DataNascimento;
        animal.Peso = dto.Peso;
        animal.Observacoes = dto.Observacoes?.Trim();
        animal.TutorId = dto.TutorId;
    }
}
