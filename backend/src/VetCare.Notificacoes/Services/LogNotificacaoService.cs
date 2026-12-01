using Microsoft.Extensions.Logging;
using VetCare.Notificacoes.Contracts;

namespace VetCare.Notificacoes.Services;

/// <summary>Implementação provisória: escreve no log o e-mail que seria enviado.</summary>
internal sealed class LogNotificacaoService(ILogger<LogNotificacaoService> log) : INotificacaoService
{
    public Task EnviarConfirmacaoConsultaAsync(ConfirmacaoConsultaDto d, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(d.EmailTutor) || !d.TutorAceitaEmails)
        {
            log.LogInformation("Confirmação da consulta {ConsultaId} não enviada: tutor sem e-mail ou não aceita e-mails.", d.ConsultaId);
            return Task.CompletedTask;
        }

        log.LogInformation(
            "[E-MAIL SIMULADO] Para: {Email} | Olá {Tutor}, a consulta de {Animal} ({Servico}) com {Veterinario} está confirmada para {DataHora:dd/MM/yyyy HH:mm}.",
            d.EmailTutor, d.NomeTutor, d.NomeAnimal, d.NomeServico, d.NomeVeterinario, d.DataHora);
        return Task.CompletedTask;
    }

    public Task EnviarLembreteVacinaAsync(LembreteVacinaDto d, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(d.EmailTutor) || !d.TutorAceitaEmails)
        {
            log.LogInformation("Lembrete da vacina {VacinaId} não enviado: tutor sem e-mail ou não aceita e-mails.", d.VacinaId);
            return Task.CompletedTask;
        }

        log.LogInformation(
            "[E-MAIL SIMULADO] Para: {Email} | Olá {Tutor}, a próxima dose da vacina {Vacina} de {Animal} está prevista para {Data:dd/MM/yyyy}.",
            d.EmailTutor, d.NomeTutor, d.TipoVacina, d.NomeAnimal, d.ProximaDose);
        return Task.CompletedTask;
    }
}
