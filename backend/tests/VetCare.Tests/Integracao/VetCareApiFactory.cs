using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using VetCare.Api.Data;
using VetCare.Api.Data.Auditoria;
using VetCare.Contas.Contracts;
using VetCare.Shared.Modulos;

namespace VetCare.Tests.Integracao;

/// <summary>Relógio fixo: segunda-feira, 07/01/2030 09:00 UTC (06:00 em Salvador).</summary>
public sealed class RelogioFixo : TimeProvider
{
    public static readonly DateTimeOffset Agora = new(2030, 1, 7, 9, 0, 0, TimeSpan.Zero);
    public override DateTimeOffset GetUtcNow() => Agora;
}

/// <summary>
/// Sobe a API inteira em memória, trocando o Supabase pelo provedor InMemory do EF Core
/// (os testes nunca tocam no banco compartilhado) e populando com os seeders dos módulos.
/// </summary>
public sealed class VetCareApiFactory : WebApplicationFactory<Program>
{
    public const string Senha = "Teste@2030";
    private readonly string _banco = $"vetcare-testes-{Guid.NewGuid()}";

    public EmailsCapturados Emails { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("Jwt:Chave", "chave-de-teste-com-mais-de-32-caracteres-123456");
        builder.UseSetting("Seed:Habilitado", "false"); // o seed é feito abaixo, sem checar migrations
        builder.UseSetting("Seed:SenhaPadrao", Senha);

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<VetCareDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<VetCareDbContext>>();
            services.AddDbContext<VetCareDbContext>((sp, o) => o
                .UseInMemoryDatabase(_banco)
                .AddInterceptors(sp.GetRequiredService<AuditoriaInterceptor>())
                .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning)));

            // E-mails ficam guardados em memória para os testes lerem o link de recuperação.
            services.RemoveAll<IEmailContas>();
            services.AddSingleton<IEmailContas>(Emails);

            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(new RelogioFixo());
        });
    }

    public async Task PopularAsync()
    {
        using var scope = Services.CreateScope();
        foreach (var seeder in scope.ServiceProvider.GetServices<IModuloSeeder>().OrderBy(s => s.Ordem))
            await seeder.ExecutarAsync();
    }
}

/// <summary>Substitui o envio de e-mail nos testes.</summary>
public sealed class EmailsCapturados : IEmailContas
{
    public List<EmailRecuperacaoSenhaDto> Recuperacoes { get; } = [];

    public Task EnviarRecuperacaoSenhaAsync(EmailRecuperacaoSenhaDto dados, CancellationToken ct = default)
    {
        Recuperacoes.Add(dados);
        return Task.CompletedTask;
    }
}
