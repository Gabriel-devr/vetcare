using VetCare.Cadastros.Entities;
using VetCare.Shared.Entities;

namespace VetCare.Prontuario.Entities;

/// <summary>
/// Registro clínico de uma consulta (1:1). Depois de salvo não é editado: correções entram como <see cref="Adendo"/>.
/// </summary>
public class Atendimento : Entidade
{
    /// <summary>Consulta que originou o atendimento (índice único: no máximo um atendimento por consulta).</summary>
    public Guid ConsultaId { get; set; }

    /// <summary>Data/hora do registro, no horário local da clínica.</summary>
    public DateTime DataAtendimento { get; set; }

    public string Queixa { get; set; } = string.Empty;
    public string Diagnostico { get; set; } = string.Empty;
    public string? Procedimentos { get; set; }
    public string? Observacoes { get; set; }
    public decimal? Peso { get; set; }
    public decimal? Temperatura { get; set; }

    public Guid AnimalId { get; set; }
    public Animal Animal { get; set; } = null!;

    public Guid VeterinarioId { get; set; }
    public Veterinario Veterinario { get; set; } = null!;

    public List<Prescricao> Prescricoes { get; set; } = [];
    public List<Adendo> Adendos { get; set; } = [];
    public List<Anexo> Anexos { get; set; } = [];
}

/// <summary>Correção ou complemento de um atendimento já registrado. Nunca é editado nem apagado.</summary>
public class Adendo : Entidade
{
    public Guid AtendimentoId { get; set; }
    public string Texto { get; set; } = string.Empty;

    /// <summary>Usuário que escreveu (CriadoEm é a data do adendo).</summary>
    public Guid UsuarioId { get; set; }

    /// <summary>Nome gravado no momento da escrita, para o histórico não mudar se o cadastro mudar.</summary>
    public string AutorNome { get; set; } = string.Empty;
}

public class Prescricao : Entidade
{
    public Guid AtendimentoId { get; set; }
    public string Medicamento { get; set; } = string.Empty;
    public string Dose { get; set; } = string.Empty;
    public string Frequencia { get; set; } = string.Empty;
    public string Duracao { get; set; } = string.Empty;
}

/// <summary>Exame ou imagem anexada ao atendimento. O arquivo fica no Supabase Storage (bucket privado).</summary>
public class Anexo : Entidade
{
    public Guid AtendimentoId { get; set; }

    /// <summary>Nome original, só para exibição (nunca usado como caminho no storage).</summary>
    public string NomeArquivo { get; set; } = string.Empty;
    public string TipoConteudo { get; set; } = string.Empty;
    public long TamanhoBytes { get; set; }

    /// <summary>Caminho do objeto no bucket (gerado pelo sistema).</summary>
    public string CaminhoStorage { get; set; } = string.Empty;

    public Guid EnviadoPorUsuarioId { get; set; }
}

/// <summary>Dose aplicada (carteira de vacinação). Registro sem edição.</summary>
public class Vacina : Entidade
{
    public string Tipo { get; set; } = string.Empty;
    public string? Lote { get; set; }
    public DateOnly DataAplicacao { get; set; }
    public DateOnly? ProximaDose { get; set; }

    /// <summary>Quando o lembrete da próxima dose foi enviado (evita enviar duas vezes).</summary>
    public DateTime? LembreteEnviadoEm { get; set; }

    public Guid AnimalId { get; set; }
    public Animal Animal { get; set; } = null!;

    public Guid VeterinarioId { get; set; }
    public Veterinario Veterinario { get; set; } = null!;
}
