using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MimeKit;

namespace VetCare.Notificacoes.Services;

/// <summary>
/// Configuração "Smtp". Host, usuário e senha ficam em User Secrets (desenvolvimento) ou em
/// variáveis de ambiente (Smtp__Host, Smtp__Usuario, Smtp__Senha...) — nunca no repositório.
/// Sem Smtp:Host o sistema só registra os e-mails no log.
/// </summary>
public class SmtpOptions
{
    public const string Secao = "Smtp";

    public string Host { get; set; } = string.Empty;
    public int Porta { get; set; } = 587;
    public string? Usuario { get; set; }
    public string? Senha { get; set; }

    /// <summary>Endereço do remetente (ex.: nao-responda@suaclinica.com.br).</summary>
    public string Remetente { get; set; } = string.Empty;
    public string NomeRemetente { get; set; } = "VetCare";

    /// <summary>StartTls (porta 587), SslOnConnect (porta 465) ou None (somente servidores locais de teste).</summary>
    public SecureSocketOptions Seguranca { get; set; } = SecureSocketOptions.StartTls;
}

public record MensagemEmail(string Para, string Assunto, string Html, string Texto);

/// <summary>Meio de entrega do e-mail (SMTP real ou log).</summary>
internal interface IEmailTransporte
{
    Task EnviarAsync(MensagemEmail mensagem, CancellationToken ct = default);
}

/// <summary>Envio real por SMTP usando MailKit.</summary>
internal sealed class SmtpEmailTransporte(IOptions<SmtpOptions> opcoes, ILogger<SmtpEmailTransporte> log) : IEmailTransporte
{
    public async Task EnviarAsync(MensagemEmail m, CancellationToken ct = default)
    {
        var cfg = opcoes.Value;

        var email = new MimeMessage();
        email.From.Add(new MailboxAddress(cfg.NomeRemetente, cfg.Remetente));
        email.To.Add(MailboxAddress.Parse(m.Para));
        email.Subject = m.Assunto;
        email.Body = new BodyBuilder { HtmlBody = m.Html, TextBody = m.Texto }.ToMessageBody();

        using var smtp = new SmtpClient();
        await smtp.ConnectAsync(cfg.Host, cfg.Porta, cfg.Seguranca, ct);
        if (!string.IsNullOrEmpty(cfg.Usuario))
            await smtp.AuthenticateAsync(cfg.Usuario, cfg.Senha ?? string.Empty, ct);
        await smtp.SendAsync(email, ct);
        await smtp.DisconnectAsync(true, ct);

        log.LogInformation("E-mail \"{Assunto}\" enviado.", m.Assunto);
    }
}

/// <summary>
/// Usado quando o SMTP não está configurado. Só registra no log; o conteúdo (que pode ter links
/// com token) só aparece em ambiente de desenvolvimento.
/// </summary>
internal sealed class LogEmailTransporte(IHostEnvironment ambiente, ILogger<LogEmailTransporte> log) : IEmailTransporte
{
    public Task EnviarAsync(MensagemEmail m, CancellationToken ct = default)
    {
        if (ambiente.IsDevelopment())
            log.LogInformation("[E-MAIL SIMULADO] Para: {Para} | {Assunto}\n{Texto}", m.Para, m.Assunto, m.Texto);
        else
            log.LogWarning("SMTP não configurado: e-mail \"{Assunto}\" não foi enviado. Configure a seção Smtp.", m.Assunto);
        return Task.CompletedTask;
    }
}
