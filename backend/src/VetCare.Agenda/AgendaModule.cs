using Microsoft.Extensions.DependencyInjection;
using VetCare.Agenda.Contracts;
using VetCare.Agenda.Repositories;
using VetCare.Agenda.Services;

namespace VetCare.Agenda;

public static class AgendaModule
{
    public static IServiceCollection AddAgendaModule(this IServiceCollection services)
    {
        services.AddScoped<IConsultaRepository, ConsultaRepository>();
        services.AddScoped<IAgendaService, AgendaService>();

        services.AddControllers().AddApplicationPart(typeof(AgendaModule).Assembly);
        return services;
    }
}
