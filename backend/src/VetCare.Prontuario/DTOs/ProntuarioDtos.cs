using System.ComponentModel.DataAnnotations;

namespace VetCare.Prontuario.DTOs;

public record PrescricaoDto(
    [Required, StringLength(150, MinimumLength = 2)] string Medicamento,
    [Required, StringLength(100, MinimumLength = 1)] string Dose,
    [Required, StringLength(100, MinimumLength = 1)] string Frequencia,
    [Required, StringLength(100, MinimumLength = 1)] string Duracao);

/// <summary>REQ 10 — registro do atendimento de uma consulta (vira registro sem edição).</summary>
public record RegistrarAtendimentoDto(
    [Required] Guid ConsultaId,
    [Required, StringLength(2000, MinimumLength = 3)] string Queixa,
    [Required, StringLength(2000, MinimumLength = 3)] string Diagnostico,
    [StringLength(4000)] string? Procedimentos,
    [StringLength(4000)] string? Observacoes,
    [Range(0.01, 500)] decimal? Peso,
    [Range(30, 45)] decimal? Temperatura,
    List<PrescricaoDto>? Prescricoes);

public record AdendoDto(Guid Id, string Texto, Guid UsuarioId, string AutorNome, DateTime CriadoEm);

public record AnexoDto(Guid Id, Guid AtendimentoId, string NomeArquivo, string TipoConteudo, long TamanhoBytes, DateTime CriadoEm);

public record UrlAnexoDto(string Url, DateTime ExpiraEm);

public record CriarAdendoDto(
    [Required, StringLength(4000, MinimumLength = 3)] string Texto);

public record PrescricaoItemDto(Guid Id, string Medicamento, string Dose, string Frequencia, string Duracao);

public record AtendimentoDto(
    Guid Id,
    Guid ConsultaId,
    DateTime DataAtendimento,
    Guid AnimalId,
    string AnimalNome,
    Guid VeterinarioId,
    string VeterinarioNome,
    string Queixa,
    string Diagnostico,
    string? Procedimentos,
    string? Observacoes,
    decimal? Peso,
    decimal? Temperatura,
    IReadOnlyList<PrescricaoItemDto> Prescricoes,
    IReadOnlyList<AdendoDto> Adendos,
    IReadOnlyList<AnexoDto> Anexos);

/// <summary>Linha do histórico clínico do animal (REQ 11).</summary>
public record HistoricoItemDto(
    Guid AtendimentoId,
    Guid ConsultaId,
    DateTime DataAtendimento,
    string VeterinarioNome,
    string Queixa,
    string Diagnostico,
    int QuantidadePrescricoes,
    int QuantidadeAdendos);

public enum SituacaoVacina
{
    /// <summary>Sem próxima dose prevista.</summary>
    SemProximaDose,
    EmDia,
    Atrasada,
}

/// <summary>REQ 12 — registro de uma dose aplicada.</summary>
public record RegistrarVacinaDto(
    [Required] Guid AnimalId,
    [Required, StringLength(100, MinimumLength = 2)] string Tipo,
    [StringLength(50)] string? Lote,
    [Required] DateOnly DataAplicacao,
    DateOnly? ProximaDose);

public record VacinaDto(
    Guid Id,
    Guid AnimalId,
    string AnimalNome,
    Guid VeterinarioId,
    string VeterinarioNome,
    string Tipo,
    string? Lote,
    DateOnly DataAplicacao,
    DateOnly? ProximaDose,
    SituacaoVacina Situacao);
