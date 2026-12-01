using System.Text.Encodings.Web;
using VetCare.Contas.Contracts;

namespace VetCare.Notificacoes.Services;

/// <summary>Monta e envia os e-mails do módulo Contas (recuperação de senha — REQ 03).</summary>
internal sealed class EmailContasService(IEmailTransporte transporte) : IEmailContas
{
    public Task EnviarRecuperacaoSenhaAsync(EmailRecuperacaoSenhaDto d, CancellationToken ct = default)
    {
        var nome = HtmlEncoder.Default.Encode(d.Nome);
        var link = HtmlEncoder.Default.Encode(d.Link);

        var html = $"""
            <p>Olá, {nome}.</p>
            <p>Recebemos um pedido para redefinir a sua senha do VetCare.</p>
            <p><a href="{link}">Clique aqui para criar uma nova senha</a>. O link vale por {d.ValidadeMinutos} minutos.</p>
            <p>Se não foi você, ignore este e-mail: a sua senha atual continua valendo.</p>
            """;

        var texto = $"""
            Olá, {d.Nome}.

            Recebemos um pedido para redefinir a sua senha do VetCare.
            Abra o link abaixo para criar uma nova senha (vale por {d.ValidadeMinutos} minutos):
            {d.Link}

            Se não foi você, ignore este e-mail: a sua senha atual continua valendo.
            """;

        return transporte.EnviarAsync(new MensagemEmail(d.Email, "VetCare — redefinição de senha", html, texto), ct);
    }
}
