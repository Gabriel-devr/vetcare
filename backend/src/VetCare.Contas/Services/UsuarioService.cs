using Microsoft.AspNetCore.Identity;
using VetCare.Contas.Contracts;
using VetCare.Contas.DTOs;
using VetCare.Contas.Entities;
using VetCare.Contas.Repositories;
using VetCare.Shared.Erros;
using VetCare.Shared.Paginacao;

namespace VetCare.Contas.Services;

internal sealed class UsuarioService(
    UserManager<Usuario> usuarios,
    IUsuarioRepository repositorio,
    IUsuarioAtual usuarioAtual) : IUsuarioService
{
    public Task<PaginaResultado<UsuarioDto>> ListarAsync(
        PaginaQuery pagina, string? busca, string? perfil, CancellationToken ct = default) =>
        repositorio.ListarAsync(pagina, busca, Perfis.Normalizar(perfil) ?? perfil, ct);

    public async Task<UsuarioDto> ObterAsync(Guid id, CancellationToken ct = default) =>
        await BuscarAsync(id, ct) ?? throw NaoEncontradoException.Para("Usuário", id);

    public async Task<UsuarioDto?> BuscarAsync(Guid id, CancellationToken ct = default)
    {
        var usuario = await usuarios.FindByIdAsync(id.ToString());
        return usuario is null ? null : await ParaDtoAsync(usuario);
    }

    public async Task<UsuarioDto> CriarAsync(CriarUsuarioDto dto, CancellationToken ct = default)
    {
        var perfil = ValidarPerfil(dto.Perfil);
        var email = dto.Email.Trim().ToLowerInvariant();

        if (await usuarios.FindByEmailAsync(email) is not null)
            throw new ConflitoException($"Já existe um usuário com o e-mail '{email}'.");

        var usuario = new Usuario { Nome = dto.Nome.Trim(), Email = email, UserName = email, EmailConfirmed = true };

        Verificar(await usuarios.CreateAsync(usuario, dto.Senha));
        Verificar(await usuarios.AddToRoleAsync(usuario, perfil));

        return new UsuarioDto(usuario.Id, usuario.Nome, email, perfil, usuario.Ativo);
    }

    public async Task<UsuarioDto> AtualizarAsync(Guid id, AtualizarUsuarioDto dto, CancellationToken ct = default)
    {
        var usuario = await usuarios.FindByIdAsync(id.ToString()) ?? throw NaoEncontradoException.Para("Usuário", id);
        var perfilNovo = ValidarPerfil(dto.Perfil);
        var email = dto.Email.Trim().ToLowerInvariant();

        var outro = await usuarios.FindByEmailAsync(email);
        if (outro is not null && outro.Id != id)
            throw new ConflitoException($"Já existe um usuário com o e-mail '{email}'.");

        var perfisAtuais = await usuarios.GetRolesAsync(usuario);
        if (usuarioAtual.Autenticado && usuarioAtual.Id == id && !perfisAtuais.Contains(perfilNovo))
            throw new RegraNegocioException("Você não pode alterar o seu próprio perfil.");

        // O veterinário tem CRMV e consultas ligadas ao usuário: o perfil não pode ser trocado.
        if (perfisAtuais.Contains(Perfis.Veterinario) != (perfilNovo == Perfis.Veterinario))
            throw new RegraNegocioException(
                "O perfil Veterinário não pode ser trocado por outro, nem o contrário. " +
                "Desative este usuário e crie um novo com o perfil correto.");

        usuario.Nome = dto.Nome.Trim();
        usuario.Email = email;
        usuario.UserName = email;
        Verificar(await usuarios.UpdateAsync(usuario));

        if (!perfisAtuais.SequenceEqual([perfilNovo]))
        {
            Verificar(await usuarios.RemoveFromRolesAsync(usuario, perfisAtuais));
            Verificar(await usuarios.AddToRoleAsync(usuario, perfilNovo));
        }

        return new UsuarioDto(usuario.Id, usuario.Nome, email, perfilNovo, usuario.Ativo);
    }

    public async Task<UsuarioDto> DefinirAtivoAsync(Guid id, bool ativo, CancellationToken ct = default)
    {
        var usuario = await usuarios.FindByIdAsync(id.ToString()) ?? throw NaoEncontradoException.Para("Usuário", id);

        if (!ativo && usuarioAtual.Autenticado && usuarioAtual.Id == id)
            throw new RegraNegocioException("Você não pode desativar o seu próprio usuário.");

        usuario.Ativo = ativo;
        Verificar(await usuarios.UpdateAsync(usuario));
        return await ParaDtoAsync(usuario);
    }

    private async Task<UsuarioDto> ParaDtoAsync(Usuario u) =>
        new(u.Id, u.Nome, u.Email!, (await usuarios.GetRolesAsync(u)).FirstOrDefault() ?? string.Empty, u.Ativo);

    private static string ValidarPerfil(string perfil) =>
        Perfis.Normalizar(perfil)
        ?? throw new RegraNegocioException($"Perfil inválido. Use um destes: {string.Join(", ", Perfis.Todos)}.");

    /// <summary>Converte os erros do Identity (senha fraca, e-mail duplicado...) em exceções de domínio.</summary>
    private static void Verificar(IdentityResult resultado)
    {
        if (resultado.Succeeded) return;

        var mensagem = string.Join(" ", resultado.Errors.Select(e => e.Description));
        if (resultado.Errors.Any(e => e.Code is "DuplicateEmail" or "DuplicateUserName"))
            throw new ConflitoException(mensagem);
        throw new RegraNegocioException(mensagem);
    }
}
