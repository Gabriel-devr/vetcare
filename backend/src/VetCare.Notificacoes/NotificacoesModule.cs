using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using VetCare.Contas.Contracts;
using VetCare.Notificacoes.Contracts;
using VetCare.Notificacoes.Services;

namespace VetCare.Notificacoes;

public static class NotificacoesModule
{
    public static IServiceCollection AddNotificacoesModule(this IServiceCollection services, IConfiguration config)
    {
        services.Configure<SmtpOptions>(config.GetSection(SmtpOptions.Secao));

        // Sem servidor SMTP configurado (ex.: máquina de desenvolvimento), os e-mails vão só para o log.
        if (string.IsNullOrWhiteSpace(config[$"{SmtpOptions.Secao}:Host"]))
            services.AddSingleton<IEmailTransporte, LogEmailTransporte>();
        else
            services.AddSingleton<IEmailTransporte, SmtpEmailTransporte>();

        services.AddScoped<IEmailContas, EmailContasService>();

        // Confirmação de consulta: continua só em log até a sprint de Notificações (REQ 16).
        services.AddScoped<INotificacaoService, LogNotificacaoService>();
        return services;
    }
}
