using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VetCare.Contas.Contracts;
using VetCare.Contas.Entities;
using VetCare.Shared.Modulos;

namespace VetCare.Contas.Seed;

/// <summary>Configuração "Seed" (usuários de demonstração). Ver appsettings.Development.json.</summary>
public class SeedOptions
{
    public const string Secao = "Seed";

    public bool Habilitado { get; set; }

    /// <summary>Senha dos usuários de demonstração. Apenas para desenvolvimento.</summary>
    public string SenhaPadrao { get; set; } = string.Empty;

    /// <summary>
    /// Só para desenvolvimento: ao subir, volta a senha dos usuários de demonstração que já existem para
    /// <see cref="SenhaPadrao"/> (útil quando o banco foi criado com outra senha). Desligue depois de usar.
    /// </summary>
    public bool ResetarSenhas { get; set; }
}

/// <summary>Cria os perfis (roles) e os usuários de demonstração Admin e Recepcionista.</summary>
internal sealed class ContasSeeder(
    RoleManager<IdentityRole<Guid>> roles,
    UserManager<Usuario> usuarios,
    IOptions<SeedOptions> opcoes,
    ILogger<ContasSeeder> log) : IModuloSeeder
{
    public int Ordem => 10;

    public async Task ExecutarAsync(CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(opcoes.Value.SenhaPadrao))
            throw new InvalidOperationException(
                "Seed: defina a senha dos usuários de demonstração com " +
                "'dotnet user-secrets set \"Seed:SenhaPadrao\" \"...\"' (ver README).");

        foreach (var perfil in Perfis.Todos)
            if (!await roles.RoleExistsAsync(perfil))
                await roles.CreateAsync(new IdentityRole<Guid>(perfil));

        await CriarSeNaoExistirAsync("Administrador VetCare", "admin@vetcare.local", Perfis.Admin);
        await CriarSeNaoExistirAsync("Recepção VetCare", "recepcao@vetcare.local", Perfis.Recepcionista);

        if (opcoes.Value.ResetarSenhas)
            foreach (var email in EmailsDemonstracao)
                await ResetarSenhaAsync(email);
    }

    private static readonly string[] EmailsDemonstracao =
    [
        "admin@vetcare.local", "recepcao@vetcare.local", "ana.vet@vetcare.local",
        "carlos.vet@vetcare.local", "maria.tutor@vetcare.local",
    ];

    private async Task ResetarSenhaAsync(string email)
    {
        var usuario = await usuarios.FindByEmailAsync(email);
        if (usuario is null) return;

        var token = await usuarios.GeneratePasswordResetTokenAsync(usuario);
        var resultado = await usuarios.ResetPasswordAsync(usuario, token, opcoes.Value.SenhaPadrao);
        if (!resultado.Succeeded)
            throw new InvalidOperationException(
                $"Seed: não foi possível redefinir a senha de {email}: {string.Join(" ", resultado.Errors.Select(e => e.Description))}");

        await usuarios.ResetAccessFailedCountAsync(usuario);
        await usuarios.SetLockoutEndDateAsync(usuario, null);
        log.LogInformation("Seed: senha de {Email} redefinida para a senha padrão.", email);
    }

    private async Task CriarSeNaoExistirAsync(string nome, string email, string perfil)
    {
        if (await usuarios.FindByEmailAsync(email) is not null) return;

        var usuario = new Usuario { Nome = nome, Email = email, UserName = email, EmailConfirmed = true };
        var resultado = await usuarios.CreateAsync(usuario, opcoes.Value.SenhaPadrao);
        if (!resultado.Succeeded)
            throw new InvalidOperationException(
                $"Seed: não foi possível criar {email}: {string.Join(" ", resultado.Errors.Select(e => e.Description))}");

        await usuarios.AddToRoleAsync(usuario, perfil);
        log.LogInformation("Seed: usuário {Email} ({Perfil}) criado.", email, perfil);
    }
}
