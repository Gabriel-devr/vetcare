using System.Text.Encodings.Web;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using VetCare.Notificacoes.Contracts;
using VetCare.Notificacoes.DTOs;
using VetCare.Notificacoes.Entities;
using VetCare.Shared.Paginacao;
using VetCare.Shared.Tempo;

namespace VetCare.Notificacoes.Services;

/// <summary>
/// Monta o e-mail, entrega ao transporte (SMTP ou log) e registra o resultado na tabela Notificacoes.
/// Uma falha de envio vira status "Falhou" e não derruba o agendamento nem a rotina de vacinas.
/// </summary>
internal sealed class NotificacaoService(
    DbContext db,
    IEmailTransporte transporte,
    IRelogioClinica relogio,
    ILogger<NotificacaoService> log) : INotificacaoService, INotificacaoHistorico
{
    public Task<ResultadoNotificacao> EnviarConfirmacaoConsultaAsync(ConfirmacaoConsultaDto d, CancellationToken ct = default) =>
        EntregarAsync(
            new Notificacao { Tipo = TipoNotificacao.Confirmacao, TutorId = d.TutorId, ConsultaId = d.ConsultaId },
            d.EmailTutor, d.TutorAceitaEmails, para => MontarConfirmacaoPara(para, d), ct);

    public Task<ResultadoNotificacao> EnviarLembreteVacinaAsync(LembreteVacinaDto d, CancellationToken ct = default) =>
        EntregarAsync(
            new Notificacao { Tipo = TipoNotificacao.Lembrete, TutorId = d.TutorId, VacinaId = d.VacinaId },
            d.EmailTutor, d.TutorAceitaEmails, para => MontarLembretePara(para, d), ct);

    public async Task<PaginaResultado<NotificacaoDto>> ListarAsync(FiltroNotificacoes f, PaginaQuery pagina, CancellationToken ct = default)
    {
        var q = db.Set<Notificacao>().AsNoTracking();
        if (f.Tipo is { } tipo) q = q.Where(n => n.Tipo == tipo);
        if (f.Status is { } status) q = q.Where(n => n.Status == status);
        if (f.TutorId is { } tutor) q = q.Where(n => n.TutorId == tutor);
        if (f.De is { } de) q = q.Where(n => n.CriadoEm >= DateTime.SpecifyKind(de.ToDateTime(TimeOnly.MinValue), DateTimeKind.Utc));
        if (f.Ate is { } ate) q = q.Where(n => n.CriadoEm < DateTime.SpecifyKind(ate.AddDays(1).ToDateTime(TimeOnly.MinValue), DateTimeKind.Utc));

        var total = await q.CountAsync(ct);
        var itens = await q.OrderByDescending(n => n.CriadoEm)
            .Skip(pagina.Pular).Take(pagina.TamanhoPagina)
            .Select(n => new NotificacaoDto(n.Id, n.Tipo, n.Status, n.DataEnvio, n.CriadoEm, n.TutorId,
                n.ConsultaId, n.VacinaId, n.Destinatario, n.Assunto, n.Detalhe))
            .ToListAsync(ct);
        return new PaginaResultado<NotificacaoDto>(itens, pagina.Pagina, pagina.TamanhoPagina, total);
    }

    private async Task<ResultadoNotificacao> EntregarAsync(
        Notificacao n, string? email, bool aceitaEmails, Func<string, MensagemEmail> montar, CancellationToken ct)
    {
        n.Destinatario = email;

        if (string.IsNullOrWhiteSpace(email) || !aceitaEmails)
        {
            n.Status = StatusNotificacao.Ignorada;
            n.Detalhe = string.IsNullOrWhiteSpace(email) ? "Tutor sem e-mail cadastrado." : "Tutor não aceita receber e-mails.";
        }
        else
        {
            try
            {
                var mensagem = montar(email);
                n.Assunto = mensagem.Assunto;
                await transporte.EnviarAsync(mensagem, ct);
                n.Status = StatusNotificacao.Enviada;
                n.DataEnvio = relogio.AgoraUtc;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // O detalhe técnico fica só no log; o registro guarda apenas o tipo do erro.
                log.LogWarning(ex, "Falha ao enviar a notificação {Tipo} para o tutor {TutorId}.", n.Tipo, n.TutorId);
                n.Status = StatusNotificacao.Falhou;
                n.Detalhe = $"Falha no envio ({ex.GetType().Name}).";
            }
        }

        db.Add(n);
        await db.SaveChangesAsync(ct);

        return n.Status switch
        {
            StatusNotificacao.Enviada => ResultadoNotificacao.Enviada,
            StatusNotificacao.Ignorada => ResultadoNotificacao.Ignorada,
            _ => ResultadoNotificacao.Falhou,
        };
    }

    // ---------- Textos ----------

    internal static MensagemEmail MontarConfirmacaoPara(string para, ConfirmacaoConsultaDto d)
    {
        var h = HtmlEncoder.Default;
        var quando = $"{d.DataHora:dd/MM/yyyy} às {d.DataHora:HH:mm}";

        var html = $"""
            <p>Olá, {h.Encode(d.NomeTutor)}.</p>
            <p>A consulta de <strong>{h.Encode(d.NomeAnimal)}</strong> está confirmada.</p>
            <ul>
              <li>Serviço: {h.Encode(d.NomeServico)}</li>
              <li>Veterinário: {h.Encode(d.NomeVeterinario)}</li>
              <li>Data e hora: {quando}</li>
            </ul>
            <p>Se precisar remarcar ou cancelar, fale com a recepção da clínica.</p>
            """;

        var texto = $"""
            Olá, {d.NomeTutor}.

            A consulta de {d.NomeAnimal} está confirmada.
            Serviço: {d.NomeServico}
            Veterinário: {d.NomeVeterinario}
            Data e hora: {quando}

            Se precisar remarcar ou cancelar, fale com a recepção da clínica.
            """;

        return new MensagemEmail(para, "VetCare — consulta confirmada", html, texto);
    }

    internal static MensagemEmail MontarLembretePara(string para, LembreteVacinaDto d)
    {
        var h = HtmlEncoder.Default;
        var data = d.ProximaDose.ToString("dd/MM/yyyy");

        var html = $"""
            <p>Olá, {h.Encode(d.NomeTutor)}.</p>
            <p>A próxima dose da vacina <strong>{h.Encode(d.TipoVacina)}</strong> de <strong>{h.Encode(d.NomeAnimal)}</strong> está prevista para <strong>{data}</strong>.</p>
            <p>Fale com a recepção da clínica para agendar.</p>
            """;

        var texto = $"""
            Olá, {d.NomeTutor}.

            A próxima dose da vacina {d.TipoVacina} de {d.NomeAnimal} está prevista para {data}.
            Fale com a recepção da clínica para agendar.
            """;

        return new MensagemEmail(para, "VetCare — lembrete de vacina", html, texto);
    }
}
