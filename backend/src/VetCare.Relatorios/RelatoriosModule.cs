using Microsoft.Extensions.DependencyInjection;
using VetCare.Relatorios.Contracts;
using VetCare.Relatorios.Repositories;
using VetCare.Relatorios.Services;

namespace VetCare.Relatorios;

public static class RelatoriosModule
{
    public static IServiceCollection AddRelatoriosModule(this IServiceCollection services)
    {
        services.AddScoped<IRelatorioRepository, RelatorioRepository>();
        services.AddScoped<IRelatorioService, RelatorioService>();

        services.AddControllers().AddApplicationPart(typeof(RelatoriosModule).Assembly);
        return services;
    }
}
