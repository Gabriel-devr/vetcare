namespace VetCare.Shared.Tempo;

/// <summary>
/// Hora atual no fuso da clínica. Os horários da agenda são gravados no horário local da clínica
/// (é o horário que a recepção e o tutor enxergam), então "agora" precisa estar no mesmo fuso.
/// Depender desta interface (e não de DateTime.Now) deixa as regras testáveis.
/// </summary>
public interface IRelogioClinica
{
    DateTime AgoraUtc { get; }
    DateTime AgoraLocal { get; }

    /// <summary>
    /// Converte um horário recebido da API para o horário local da clínica:
    /// UTC/Local são convertidos; sem fuso (Unspecified) já é considerado horário da clínica.
    /// </summary>
    DateTime ParaHorarioClinica(DateTime valor);
}

public sealed class RelogioClinica(TimeProvider tempo, TimeZoneInfo fusoClinica) : IRelogioClinica
{
    public DateTime AgoraUtc => tempo.GetUtcNow().UtcDateTime;

    public DateTime AgoraLocal => ParaHorarioClinica(AgoraUtc);

    public DateTime ParaHorarioClinica(DateTime valor) => valor.Kind switch
    {
        DateTimeKind.Utc => DateTime.SpecifyKind(TimeZoneInfo.ConvertTimeFromUtc(valor, fusoClinica), DateTimeKind.Unspecified),
        DateTimeKind.Local => ParaHorarioClinica(valor.ToUniversalTime()),
        _ => valor,
    };
}
