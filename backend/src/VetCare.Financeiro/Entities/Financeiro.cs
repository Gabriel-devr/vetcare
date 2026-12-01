using VetCare.Agenda.Entities;
using VetCare.Shared.Entities;

namespace VetCare.Financeiro.Entities;

public enum FormaPagamento
{
    Dinheiro,
    Pix,
    CartaoCredito,
    CartaoDebito,
}

public enum StatusPagamento
{
    Confirmado,
    Estornado,
}

public enum CategoriaDespesa
{
    Medicamentos,
    Insumos,
    Equipamentos,
    Salarios,
    Aluguel,
    Servicos,
    Impostos,
    Outros,
}

/// <summary>
/// Pagamento de uma consulta. Uma consulta só pode ter um pagamento confirmado (índice único filtrado);
/// para cobrar de novo é preciso estornar o anterior. Não é editado nem apagado.
/// </summary>
public class Pagamento : Entidade
{
    public Guid ConsultaId { get; set; }
    public Consulta Consulta { get; set; } = null!;

    public decimal Valor { get; set; }
    public FormaPagamento Forma { get; set; }

    /// <summary>Data/hora do recebimento, no horário local da clínica.</summary>
    public DateTime DataPagamento { get; set; }

    public StatusPagamento Status { get; set; } = StatusPagamento.Confirmado;
    public string? MotivoEstorno { get; set; }
    public DateTime? EstornadoEm { get; set; }

    /// <summary>Usuário que registrou o pagamento.</summary>
    public Guid RegistradoPorUsuarioId { get; set; }
}

public class Despesa : Entidade
{
    public string Descricao { get; set; } = string.Empty;
    public CategoriaDespesa Categoria { get; set; }
    public decimal Valor { get; set; }
    public DateOnly Data { get; set; }

    /// <summary>Usuário que registrou a despesa.</summary>
    public Guid RegistradoPorUsuarioId { get; set; }
}
