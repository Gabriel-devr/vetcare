using Microsoft.AspNetCore.Identity;
using VetCare.Contas.Contracts;
using VetCare.Contas.DTOs;
using VetCare.Contas.Entities;
using VetCare.Shared.Erros;

namespace VetCare.Contas.Services;

internal sealed class AuthService(UserManager<Usuario> usuarios, ITokenService tokens) : IAuthService
{
    public async Task<LoginRespostaDto> LoginAsync(LoginDto dto, CancellationToken ct = default)
    {
        var usuario = await usuarios.FindByEmailAsync(dto.Email.Trim());

        // Mesma mensagem para "não existe" e "senha errada": não revela quais e-mails estão cadastrados.
        if (usuario is null) throw new NaoAutorizadoException();

        if (await usuarios.IsLockedOutAsync(usuario))
            throw new NaoAutorizadoException("Conta bloqueada temporariamente por excesso de tentativas. Tente mais tarde.");

        if (!await usuarios.CheckPasswordAsync(usuario, dto.Senha))
        {
            await usuarios.AccessFailedAsync(usuario);
            throw new NaoAutorizadoException();
        }

        if (!usuario.Ativo) throw new NaoAutorizadoException("Usuário inativo. Procure o administrador.");

        await usuarios.ResetAccessFailedCountAsync(usuario);

        var perfil = (await usuarios.GetRolesAsync(usuario)).FirstOrDefault()
                     ?? throw new NaoAutorizadoException("Usuário sem perfil de acesso. Procure o administrador.");

        var (token, expiraEm) = tokens.Gerar(usuario, perfil);
        return new LoginRespostaDto(token, expiraEm,
            new UsuarioDto(usuario.Id, usuario.Nome, usuario.Email!, perfil, usuario.Ativo));
    }
}
