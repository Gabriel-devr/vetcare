using VetCare.Shared.Entities;

namespace VetCare.Notificacoes.Entities;

public enum TipoNotificacao
{
    Confirmacao,
    Lembrete,
}

public enum StatusNotificacao
{
    Enviada,
    Falhou,
    Ignorada,
}

/// <summary>
/// Registro de uma tentativa de e-mail para o tutor. Liga com Tutor e com a Consulta (confirmação)
/// ou a Vacina (lembrete). Guarda só os ids (sem navegação) para o módulo não depender dos outros.
/// </summary>
public class Notificacao : Entidade
{
    public TipoNotificacao Tipo { get; set; }
    public StatusNotificacao Status { get; set; }

    /// <summary>Quando o e-mail foi entregue ao servidor de saída (UTC). Vazio se não foi enviado.</summary>
    public DateTime? DataEnvio { get; set; }

    public Guid TutorId { get; set; }
    public Guid? ConsultaId { get; set; }
    public Guid? VacinaId { get; set; }

    public string? Destinatario { get; set; }
    public string? Assunto { get; set; }

    /// <summary>Por que foi ignorada ou falhou (sem detalhes internos do servidor).</summary>
    public string? Detalhe { get; set; }
}
