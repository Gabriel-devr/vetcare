using VetCare.Cadastros.Contracts;
using VetCare.Cadastros.DTOs;
using VetCare.Cadastros.Entities;
using VetCare.Cadastros.Repositories;
using VetCare.Contas.Contracts;
using VetCare.Shared.Erros;
using VetCare.Shared.Paginacao;
using VetCare.Shared.Validacao;

namespace VetCare.Cadastros.Services;

internal sealed class TutorService(ITutorRepository repositorio, IUsuarioService usuarios) : ITutorService
{
    public Task<PaginaResultado<TutorDto>> ListarAsync(PaginaQuery pagina, string? busca, CancellationToken ct = default) =>
        repositorio.ListarAsync(pagina, busca, ct);

    public async Task<TutorDto> ObterAsync(Guid id, CancellationToken ct = default) =>
        await repositorio.ObterDtoAsync(id, ct) ?? throw NaoEncontradoException.Para("Tutor", id);

    public Task<TutorDto?> BuscarPorUsuarioAsync(Guid usuarioId, CancellationToken ct = default) =>
        repositorio.ObterDtoPorUsuarioAsync(usuarioId, ct);

    public async Task<TutorDto> CriarAsync(SalvarTutorDto dto, CancellationToken ct = default)
    {
        var tutor = new Tutor();
        await AplicarAsync(tutor, dto, idExistente: null, ct);
        repositorio.Adicionar(tutor);
        await repositorio.SalvarAsync(ct);
        return await ObterAsync(tutor.Id, ct);
    }

    public async Task<TutorDto> AtualizarAsync(Guid id, SalvarTutorDto dto, CancellationToken ct = default)
    {
        var tutor = await repositorio.ObterAsync(id, ct) ?? throw NaoEncontradoException.Para("Tutor", id);
        await AplicarAsync(tutor, dto, idExistente: id, ct);
        await repositorio.SalvarAsync(ct);
        return await ObterAsync(id, ct);
    }

    public async Task ExcluirAsync(Guid id, CancellationToken ct = default)
    {
        var tutor = await repositorio.ObterAsync(id, ct) ?? throw NaoEncontradoException.Para("Tutor", id);
        if (await repositorio.PossuiAnimaisAsync(id, ct))
            throw new ConflitoException("Não é possível excluir um tutor que possui animais cadastrados.");

        repositorio.Remover(tutor);
        await repositorio.SalvarAsync(ct);
    }

    private async Task AplicarAsync(Tutor tutor, SalvarTutorDto dto, Guid? idExistente, CancellationToken ct)
    {
        var cpf = Cpf.Normalizar(dto.Cpf);
        if (!Cpf.EhValido(cpf)) throw new RegraNegocioException("CPF inválido.");

        if (await repositorio.CpfEmUsoAsync(cpf, idExistente, ct))
            throw new ConflitoException("Já existe um tutor cadastrado com este CPF.");

        if (dto.UsuarioId is { } usuarioId)
        {
            var usuario = await usuarios.BuscarAsync(usuarioId, ct)
                          ?? throw new RegraNegocioException("Usuário informado para acesso do tutor não existe.");
            if (usuario.Perfil != Perfis.Tutor)
                throw new RegraNegocioException("O usuário vinculado ao tutor precisa ter o perfil Tutor.");
            if (await repositorio.UsuarioEmUsoAsync(usuarioId, idExistente, ct))
                throw new ConflitoException("Este usuário já está vinculado a outro tutor.");
        }

        tutor.Nome = dto.Nome.Trim();
        tutor.Cpf = cpf;
        tutor.Telefone = dto.Telefone.Trim();
        tutor.Email = string.IsNullOrWhiteSpace(dto.Email) ? null : dto.Email.Trim().ToLowerInvariant();
        tutor.Endereco = dto.Endereco?.Trim();
        tutor.AceitaEmails = dto.AceitaEmails;
        tutor.UsuarioId = dto.UsuarioId;
    }
}
