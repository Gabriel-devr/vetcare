using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VetCare.Contas.Contracts;
using VetCare.Contas.DTOs;
using VetCare.Contas.Entities;
using VetCare.Shared.Auditoria;
using VetCare.Shared.Erros;

namespace VetCare.Contas.Services;

/// <summary>Configuração "Frontend": endereço usado para montar o link de redefinição de senha.</summary>
public class FrontendOptions
{
    public const string Secao = "Frontend";

    public string Url { get; set; } = "http://localhost:5173";
}

internal sealed class AuthService(
    UserManager<Usuario> usuarios,
    ITokenService tokens,
    IEmailContas emails,
    IAuditoria auditoria,
    IOptions<FrontendOptions> frontend,
    IOptions<DataProtectionTokenProviderOptions> opcoesToken,
    ILogger<AuthService> log) : IAuthService
{
    public async Task<LoginRespostaDto> LoginAsync(LoginDto dto, CancellationToken ct = default)
    {
        var email = dto.Email.Trim().ToLowerInvariant();
        var usuario = await usuarios.FindByEmailAsync(email);

        // Mesma mensagem para "não existe" e "senha errada": não revela quais e-mails estão cadastrados.
        if (usuario is null) throw await FalhaAsync(null, email, "usuario-inexistente", new NaoAutorizadoException(), ct);

        if (await usuarios.IsLockedOutAsync(usuario))
            throw await FalhaAsync(usuario, email, "bloqueado",
                new NaoAutorizadoException("Conta bloqueada temporariamente por excesso de tentativas. Tente mais tarde."), ct);

        if (!await usuarios.CheckPasswordAsync(usuario, dto.Senha))
        {
            await usuarios.AccessFailedAsync(usuario);
            throw await FalhaAsync(usuario, email, "senha-incorreta", new NaoAutorizadoException(), ct);
        }

        if (!usuario.Ativo)
            throw await FalhaAsync(usuario, email, "inativo",
                new NaoAutorizadoException("Usuário inativo. Procure o administrador."), ct);

        await usuarios.ResetAccessFailedCountAsync(usuario);

        var perfil = (await usuarios.GetRolesAsync(usuario)).FirstOrDefault()
                     ?? throw await FalhaAsync(usuario, email, "sem-perfil",
                         new NaoAutorizadoException("Usuário sem perfil de acesso. Procure o administrador."), ct);

        await auditoria.RegistrarEventoAsync(AcoesAuditoria.LoginSucesso, usuario.Id, new { email }, ct);

        var (token, expiraEm) = tokens.Gerar(usuario, perfil);
        return new LoginRespostaDto(token, expiraEm,
            new UsuarioDto(usuario.Id, usuario.Nome, usuario.Email!, perfil, usuario.Ativo));
    }

    public async Task SolicitarRecuperacaoSenhaAsync(RecuperarSenhaDto dto, CancellationToken ct = default)
    {
        var email = dto.Email.Trim().ToLowerInvariant();
        var usuario = await usuarios.FindByEmailAsync(email);

        await auditoria.RegistrarEventoAsync(AcoesAuditoria.RecuperacaoSenhaSolicitada, usuario?.Id,
            new { email, encontrado = usuario is { Ativo: true } }, ct);

        // Usuário inexistente ou inativo: não envia nada, mas responde igual (não revela cadastros).
        if (usuario is not { Ativo: true }) return;

        var token = await usuarios.GeneratePasswordResetTokenAsync(usuario);
        var tokenUrl = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));
        var link = $"{frontend.Value.Url.TrimEnd('/')}/redefinir-senha" +
                   $"?email={Uri.EscapeDataString(email)}&token={tokenUrl}";

        try
        {
            await emails.EnviarRecuperacaoSenhaAsync(new EmailRecuperacaoSenhaDto(
                email, usuario.Nome, link, (int)opcoesToken.Value.TokenLifespan.TotalMinutes), ct);
        }
        catch (Exception ex)
        {
            // A resposta continua a mesma; a falha fica registrada para o administrador.
            log.LogError(ex, "Falha ao enviar o e-mail de recuperação de senha para o usuário {UsuarioId}.", usuario.Id);
        }
    }

    public async Task RedefinirSenhaAsync(RedefinirSenhaDto dto, CancellationToken ct = default)
    {
        const string invalido = "Link de redefinição inválido ou expirado. Solicite um novo.";

        var usuario = await usuarios.FindByEmailAsync(dto.Email.Trim().ToLowerInvariant());
        if (usuario is not { Ativo: true }) throw new RegraNegocioException(invalido);

        string token;
        try
        {
            token = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(dto.Token));
        }
        catch (FormatException)
        {
            throw new RegraNegocioException(invalido);
        }

        var resultado = await usuarios.ResetPasswordAsync(usuario, token, dto.NovaSenha);
        if (!resultado.Succeeded)
            throw new RegraNegocioException(string.Join(" ", resultado.Errors.Select(e => e.Description)));

        // Quem recuperou a senha volta a conseguir entrar mesmo se a conta estava bloqueada.
        await usuarios.SetLockoutEndDateAsync(usuario, null);
        await usuarios.ResetAccessFailedCountAsync(usuario);

        await auditoria.RegistrarEventoAsync(AcoesAuditoria.SenhaRedefinida, usuario.Id, null, ct);
    }

    /// <summary>Registra a tentativa de login que falhou e devolve o erro para ser lançado.</summary>
    private async Task<Exception> FalhaAsync(Usuario? usuario, string email, string motivo, Exception erro, CancellationToken ct)
    {
        await auditoria.RegistrarEventoAsync(AcoesAuditoria.LoginFalha, usuario?.Id, new { email, motivo }, ct);
        return erro;
    }
}
