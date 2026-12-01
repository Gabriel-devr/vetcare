using System.ComponentModel.DataAnnotations;
using VetCare.Financeiro.Entities;

namespace VetCare.Financeiro.DTOs;

/// <summary>REQ 14 — registra o recebimento de uma consulta. Sem Valor, usa o preço do serviço.</summary>
public record RegistrarPagamentoDto(
    [Required] Guid ConsultaId,
    [Range(0.01, 1_000_000)] decimal? Valor,
    [Required] FormaPagamento? Forma);

public record EstornarPagamentoDto(
    [Required, StringLength(500, MinimumLength = 3)] string Motivo);

public record PagamentoDto(
    Guid Id,
    Guid ConsultaId,
    DateTime ConsultaDataHora,
    string AnimalNome,
    string TutorNome,
    string ServicoNome,
    decimal Valor,
    FormaPagamento Forma,
    DateTime DataPagamento,
    StatusPagamento Status,
    string? MotivoEstorno,
    Guid RegistradoPorUsuarioId);

/// <summary>Consulta realizada que ainda não tem pagamento confirmado.</summary>
public record PendentePagamentoDto(
    Guid ConsultaId,
    DateTime DataHora,
    string AnimalNome,
    string TutorNome,
    string ServicoNome,
    decimal ValorSugerido);

public class FiltroPagamentos
{
    public Guid? ConsultaId { get; set; }
    public StatusPagamento? Status { get; set; }

    /// <summary>Dia do recebimento (inclusive).</summary>
    public DateOnly? De { get; set; }
    public DateOnly? Ate { get; set; }
}

public record SalvarDespesaDto(
    [Required, StringLength(200, MinimumLength = 3)] string Descricao,
    [Required] CategoriaDespesa? Categoria,
    [Range(0.01, 1_000_000)] decimal Valor,
    [Required] DateOnly? Data);

public record DespesaDto(
    Guid Id,
    string Descricao,
    CategoriaDespesa Categoria,
    decimal Valor,
    DateOnly Data,
    Guid RegistradoPorUsuarioId);

public class FiltroDespesas
{
    public CategoriaDespesa? Categoria { get; set; }
    public DateOnly? De { get; set; }
    public DateOnly? Ate { get; set; }
}
