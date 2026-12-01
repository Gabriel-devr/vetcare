using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using VetCare.Cadastros.Contracts;
using VetCare.Notificacoes.Contracts;
using VetCare.Prontuario.Contracts;
using VetCare.Prontuario.Repositories;
using VetCare.Shared.Tempo;

namespace VetCare.Prontuario.Services;

/// <summary>
/// Envia o lembrete da próxima dose de vacina quando faltam, no máximo, os dias de antecedência
/// definidos na configuração da clínica. Cada dose recebe um único lembrete (LembreteEnviadoEm).
/// </summary>
internal sealed class LembreteVacinaProcessador(
    IProntuarioRepository repo,
    IAnimalService animais,
    ITutorService tutores,
    IConfiguracaoService configuracao,
    INotificacaoService notificacoes,
    IRelogioClinica relogio,
    ILogger<LembreteVacinaProcessador> log) : ILembreteVacinaProcessador
{
    public async Task<int> ProcessarAsync(CancellationToken ct = default)
    {
        var cfg = await configuracao.ObterAsync(ct);
        var hoje = DateOnly.FromDateTime(relogio.AgoraLocal);
        var limite = hoje.AddDays(cfg.DiasAntecedenciaLembreteVacina);

        var pendentes = await repo.VacinasParaLembreteAsync(hoje, limite, ct);
        var enviados = 0;

        foreach (var vacina in pendentes)
        {
            try
            {
                var animal = await animais.ObterAsync(vacina.AnimalId, ct);
                var tutor = await tutores.ObterAsync(animal.TutorId, ct);

                var resultado = await notificacoes.EnviarLembreteVacinaAsync(new LembreteVacinaDto(
                    vacina.Id, tutor.Id, tutor.Email, tutor.AceitaEmails, tutor.Nome, animal.Nome,
                    vacina.Tipo, vacina.ProximaDose!.Value), ct);

                // Falhou: a dose continua pendente e entra na próxima rodada. Ignorada (tutor sem e-mail
                // ou que não aceita e-mails): não adianta repetir, então também sai da fila.
                if (resultado == ResultadoNotificacao.Falhou) continue;

                vacina.LembreteEnviadoEm = relogio.AgoraUtc;
                await repo.SalvarAsync(ct);
                if (resultado == ResultadoNotificacao.Enviada) enviados++;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Uma falha não impede os demais; a dose continua pendente e entra na próxima rodada.
                log.LogWarning(ex, "Falha ao enviar o lembrete da vacina {VacinaId}.", vacina.Id);
            }
        }

        if (enviados > 0) log.LogInformation("{Quantidade} lembrete(s) de vacina enviado(s).", enviados);
        return enviados;
    }
}

/// <summary>Processo diário (BackgroundService do ASP.NET Core, sem fila de tarefas). Roda ao subir e depois a cada 24 h.</summary>
internal sealed class LembreteVacinaBackgroundService(
    IServiceScopeFactory escopos,
    ILogger<LembreteVacinaBackgroundService> log) : BackgroundService
{
    private static readonly TimeSpan Intervalo = TimeSpan.FromHours(24);

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        try { await Task.Delay(TimeSpan.FromSeconds(30), ct); }
        catch (OperationCanceledException) { return; }

        using var timer = new PeriodicTimer(Intervalo);
        do
        {
            try
            {
                await using var escopo = escopos.CreateAsyncScope();
                await escopo.ServiceProvider.GetRequiredService<ILembreteVacinaProcessador>().ProcessarAsync(ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                log.LogError(ex, "Falha na rotina diária de lembretes de vacina.");
            }
        }
        while (await WaitAsync(timer, ct));
    }

    private static async Task<bool> WaitAsync(PeriodicTimer timer, CancellationToken ct)
    {
        try { return await timer.WaitForNextTickAsync(ct); }
        catch (OperationCanceledException) { return false; }
    }
}
