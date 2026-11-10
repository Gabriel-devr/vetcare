using System.ComponentModel.DataAnnotations;
using VetCare.Agenda.Entities;

namespace VetCare.Agenda.DTOs;

/// <summary>DataHora no horário da clínica, ex.: "2026-11-20T14:30:00".</summary>
public record AgendarConsultaDto(
    [Required] Guid AnimalId,
    [Required] Guid VeterinarioId,
    [Required] Guid ServicoId,
    [Required] DateTime DataHora);

public record CancelarConsultaDto(
    [Required, StringLength(500, MinimumLength = 3)] string Motivo);

public record ConsultaDto(
    Guid Id,
    DateTime DataHora,
    DateTime DataHoraFim,
    StatusConsulta Status,
    string? MotivoCancelamento,
    Guid AnimalId,
    string AnimalNome,
    Guid TutorId,
    string TutorNome,
    Guid VeterinarioId,
    string VeterinarioNome,
    Guid ServicoId,
    string ServicoNome);

/// <summary>Filtros da listagem da agenda (todos opcionais).</summary>
public class FiltroConsultas
{
    /// <summary>Um dia específico. Se informado, ignora DataInicio/DataFim.</summary>
    public DateOnly? Data { get; set; }
    public DateOnly? DataInicio { get; set; }
    public DateOnly? DataFim { get; set; }
    public Guid? VeterinarioId { get; set; }
    public Guid? AnimalId { get; set; }
    public Guid? TutorId { get; set; }
    public StatusConsulta? Status { get; set; }
}

public record HorarioDisponivelDto(DateTime Inicio, DateTime Fim);
