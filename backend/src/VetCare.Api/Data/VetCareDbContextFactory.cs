using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace VetCare.Api.Data;

/// <summary>
/// Usada só pelas ferramentas do EF (dotnet ef migrations / database update).
/// Lê a connection string do Supabase de appsettings, User Secrets ou da variável
/// de ambiente ConnectionStrings__Supabase.
/// </summary>
public class VetCareDbContextFactory : IDesignTimeDbContextFactory<VetCareDbContext>
{
    public VetCareDbContext CreateDbContext(string[] args)
    {
        var config = new ConfigurationBuilder()
            .SetBasePath(Directory.GetCurrentDirectory())
            .AddJsonFile("appsettings.json", optional: true)
            .AddJsonFile("appsettings.Development.json", optional: true)
            .AddUserSecrets<VetCareDbContextFactory>(optional: true)
            .AddEnvironmentVariables()
            .Build();

        // "migrations add" não conecta no banco, então um valor provisório basta;
        // "database update" precisa da connection string real.
        var cs = config.GetConnectionString("Supabase") ?? "Host=localhost;Database=vetcare";

        var options = new DbContextOptionsBuilder<VetCareDbContext>()
            .UseNpgsql(cs, npg => npg.MigrationsHistoryTable("__EFMigrationsHistory"))
            .Options;
        return new VetCareDbContext(options);
    }
}
