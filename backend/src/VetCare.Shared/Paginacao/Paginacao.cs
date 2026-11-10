using System.ComponentModel.DataAnnotations;

namespace VetCare.Shared.Paginacao;

/// <summary>Parâmetros de paginação recebidos pela query string.</summary>
public class PaginaQuery
{
    public const int TamanhoMaximo = 100;

    [Range(1, int.MaxValue)]
    public int Pagina { get; set; } = 1;

    [Range(1, TamanhoMaximo)]
    public int TamanhoPagina { get; set; } = 20;

    public int Pular => (Pagina - 1) * TamanhoPagina;
}

/// <summary>Resultado paginado padrão das listagens da API.</summary>
public record PaginaResultado<T>(IReadOnlyList<T> Itens, int Pagina, int TamanhoPagina, int Total)
{
    public int TotalPaginas => TamanhoPagina == 0 ? 0 : (int)Math.Ceiling(Total / (double)TamanhoPagina);
}
