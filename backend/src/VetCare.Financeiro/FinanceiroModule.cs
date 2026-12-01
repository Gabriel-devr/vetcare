using Microsoft.Extensions.DependencyInjection;
using VetCare.Financeiro.Contracts;
using VetCare.Financeiro.Repositories;
using VetCare.Financeiro.Services;

namespace VetCare.Financeiro;

public static class FinanceiroModule
{
    public static IServiceCollection AddFinanceiroModule(this IServiceCollection services)
    {
        services.AddScoped<IFinanceiroRepository, FinanceiroRepository>();
        services.AddScoped<IPagamentoService, PagamentoService>();
        services.AddScoped<IDespesaService, DespesaService>();

        services.AddControllers().AddApplicationPart(typeof(FinanceiroModule).Assembly);
        return services;
    }
}
