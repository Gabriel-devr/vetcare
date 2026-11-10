using VetCare.Cadastros.Entities;
using VetCare.Shared.Entities;

namespace VetCare.Agenda.Entities;

public enum StatusConsulta
{
    Agendada,
    Cancelada,
    Realizada,
}

/// <summary>
/// Consulta agendada. O tutor não aparece aqui porque já vem pelo animal.
/// DataHora/DataHoraFim ficam no horário local da clínica.
/// </summary>
public class Consulta : Entidade
{
    public DateTime DataHora { get; set; }

    /// <summary>DataHora + duração do serviço no momento do agendamento (usado na checagem de sobreposição).</summary>
    public DateTime DataHoraFim { get; set; }

    public StatusConsulta Status { get; set; } = StatusConsulta.Agendada;
    public string? MotivoCancelamento { get; set; }

    public Guid AnimalId { get; set; }
    public Animal Animal { get; set; } = null!;

    public Guid VeterinarioId { get; set; }
    public Veterinario Veterinario { get; set; } = null!;

    public Guid ServicoId { get; set; }
    public Servico Servico { get; set; } = null!;
}
