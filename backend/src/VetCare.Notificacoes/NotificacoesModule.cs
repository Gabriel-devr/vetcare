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

        // REQ 16: confirmação de consulta e lembrete de vacina, com registro de cada tentativa.
        services.AddScoped<NotificacaoService>();
        services.AddScoped<INotificacaoService>(sp => sp.GetRequiredService<NotificacaoService>());
        services.AddScoped<INotificacaoHistorico>(sp => sp.GetRequiredService<NotificacaoService>());

        services.AddControllers().AddApplicationPart(typeof(NotificacoesModule).Assembly);
        return services;
    }
}
