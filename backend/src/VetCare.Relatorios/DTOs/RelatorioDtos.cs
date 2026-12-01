using VetCare.Agenda.Entities;
using VetCare.Financeiro.Entities;

namespace VetCare.Relatorios.DTOs;

/// <summary>Período dos relatórios (datas inclusivas). Sem valores, o serviço usa um padrão de cada relatório.</summary>
public class FiltroPeriodo
{
    public DateOnly? De { get; set; }
    public DateOnly? Ate { get; set; }
}

public record PontoMensalDto(string Mes, decimal Receita, decimal Despesa);

public record ValorPorRotuloDto(string Rotulo, decimal Valor);

/// <summary>REQ 15 — números do dashboard financeiro (T11).</summary>
public record DashboardFinanceiroDto(
    DateOnly De,
    DateOnly Ate,
    decimal Receita,
    decimal Despesas,
    decimal Saldo,
    int ConsultasRealizadas,
    int ConsultasAReceber,
    decimal ValorAReceber,
    IReadOnlyList<PontoMensalDto> Mensal,
    IReadOnlyList<ValorPorRotuloDto> ReceitaPorForma,
    IReadOnlyList<ValorPorRotuloDto> DespesaPorCategoria);

public record LinhaConsultasDto(string Rotulo, int Quantidade);

/// <summary>REQ 17 — relatório de consultas do período (T12).</summary>
public record RelatorioConsultasDto(
    DateOnly De,
    DateOnly Ate,
    int Total,
    IReadOnlyList<LinhaConsultasDto> PorStatus,
    IReadOnlyList<LinhaConsultasDto> PorVeterinario,
    IReadOnlyList<LinhaConsultasDto> PorServico);

public record MovimentoFinanceiroDto(
    DateTime Data,
    string Tipo,
    string Descricao,
    string Detalhe,
    decimal Valor);

/// <summary>REQ 17 — movimentação financeira do período: entradas (pagamentos confirmados) e saídas (despesas).</summary>
public record RelatorioFinanceiroDto(
    DateOnly De,
    DateOnly Ate,
    decimal TotalEntradas,
    decimal TotalSaidas,
    decimal Saldo,
    IReadOnlyList<MovimentoFinanceiroDto> Movimentos);

/// <summary>Arquivo gerado (CSV) para download.</summary>
public record ArquivoRelatorio(string Nome, byte[] Conteudo);

internal static class Rotulos
{
    public static string Status(StatusConsulta s) => s switch
    {
        StatusConsulta.Agendada => "Agendada",
        StatusConsulta.Cancelada => "Cancelada",
        StatusConsulta.Realizada => "Realizada",
        _ => s.ToString(),
    };

    public static string Forma(FormaPagamento f) => f switch
    {
        FormaPagamento.CartaoCredito => "Cartão de crédito",
        FormaPagamento.CartaoDebito => "Cartão de débito",
        _ => f.ToString(),
    };

    public static string Categoria(CategoriaDespesa c) => c switch
    {
        CategoriaDespesa.Salarios => "Salários",
        CategoriaDespesa.Servicos => "Serviços",
        _ => c.ToString(),
    };
}
