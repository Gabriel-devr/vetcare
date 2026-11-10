using Microsoft.EntityFrameworkCore;
using VetCare.Api.Data;
using VetCare.Contas.Seed;
using VetCare.Shared.Modulos;

namespace VetCare.Api.Infra;

public static class SeedExtensions
{
    /// <summary>
    /// Executa os seeders de todos os módulos (se "Seed:Habilitado" = true).
    /// As tabelas precisam existir: rode "dotnet ef database update" antes.
    /// </summary>
    public static async Task ExecutarSeedAsync(this WebApplication app)
    {
        var opcoes = app.Configuration.GetSection(SeedOptions.Secao).Get<SeedOptions>() ?? new SeedOptions();
        if (!opcoes.Habilitado) return;

        using var scope = app.Services.CreateScope();
        var log = scope.ServiceProvider.GetRequiredService<ILogger<VetCareDbContext>>();
        var db = scope.ServiceProvider.GetRequiredService<VetCareDbContext>();

        try
        {
            if ((await db.Database.GetPendingMigrationsAsync()).Any())
            {
                log.LogWarning("Seed ignorado: há migrations pendentes. Rode 'dotnet ef database update' (ver README).");
                return;
            }

            foreach (var seeder in scope.ServiceProvider.GetServices<IModuloSeeder>().OrderBy(s => s.Ordem))
                await seeder.ExecutarAsync();
        }
        catch (Exception ex)
        {
            log.LogError(ex, "Falha ao executar o seed. Verifique a connection string do Supabase e as migrations.");
        }
    }
}
