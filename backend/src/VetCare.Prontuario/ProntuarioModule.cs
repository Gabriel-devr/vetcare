using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using VetCare.Prontuario.Contracts;
using VetCare.Prontuario.Repositories;
using VetCare.Prontuario.Services;

namespace VetCare.Prontuario;

public static class ProntuarioModule
{
    /// <param name="configuration">
    /// Lê <c>Storage</c> (Supabase Storage) e <c>Lembretes:Habilitado</c> (padrão: ligado).
    /// A chave do Storage vem de User Secrets / variável de ambiente, nunca do appsettings.
    /// </param>
    public static IServiceCollection AddProntuarioModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<IProntuarioRepository, ProntuarioRepository>();
        services.AddScoped<IProntuarioService, ProntuarioService>();

        services.Configure<StorageOptions>(configuration.GetSection("Storage"));
        services.AddHttpClient<IArquivoService, SupabaseArquivoService>(c => c.Timeout = TimeSpan.FromSeconds(30));

        services.AddScoped<ILembreteVacinaProcessador, LembreteVacinaProcessador>();
        if (configuration.GetValue("Lembretes:Habilitado", true))
            services.AddHostedService<LembreteVacinaBackgroundService>();

        services.AddControllers().AddApplicationPart(typeof(ProntuarioModule).Assembly);
        return services;
    }
}
