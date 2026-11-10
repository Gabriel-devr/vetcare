using Microsoft.Extensions.DependencyInjection;
using VetCare.Notificacoes.Contracts;
using VetCare.Notificacoes.Services;

namespace VetCare.Notificacoes;

public static class NotificacoesModule
{
    public static IServiceCollection AddNotificacoesModule(this IServiceCollection services)
    {
        services.AddScoped<INotificacaoService, LogNotificacaoService>();
        return services;
    }
}
