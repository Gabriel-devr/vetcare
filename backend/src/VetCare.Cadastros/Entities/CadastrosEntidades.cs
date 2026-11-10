using VetCare.Contas.Entities;
using VetCare.Shared.Entities;

namespace VetCare.Cadastros.Entities;

/// <summary>Responsável pelo(s) animal(is). Pode ter um usuário para acessar o sistema (perfil Tutor).</summary>
public class Tutor : Entidade
{
    public string Nome { get; set; } = string.Empty;

    /// <summary>Somente os 11 dígitos, sem máscara.</summary>
    public string Cpf { get; set; } = string.Empty;

    public string Telefone { get; set; } = string.Empty;
    public string? Email { get; set; }
    public string? Endereco { get; set; }
    public bool AceitaEmails { get; set; } = true;

    public Guid? UsuarioId { get; set; }
    public Usuario? Usuario { get; set; }

    public ICollection<Animal> Animais { get; } = [];
}

public enum SexoAnimal
{
    NaoInformado,
    Macho,
    Femea,
}

public class Animal : Entidade
{
    public string Nome { get; set; } = string.Empty;
    public string Especie { get; set; } = string.Empty;
    public string? Raca { get; set; }
    public SexoAnimal Sexo { get; set; } = SexoAnimal.NaoInformado;
    public DateOnly? DataNascimento { get; set; }
    public decimal? Peso { get; set; }
    public string? Observacoes { get; set; }

    public Guid TutorId { get; set; }
    public Tutor Tutor { get; set; } = null!;
}

/// <summary>Veterinário é um usuário (perfil Veterinario) com CRMV.</summary>
public class Veterinario : Entidade
{
    public string Crmv { get; set; } = string.Empty;
    public string? Especialidade { get; set; }

    public Guid UsuarioId { get; set; }
    public Usuario Usuario { get; set; } = null!;
}

/// <summary>Serviço oferecido pela clínica (consulta, vacinação...). A duração define o tamanho do horário na agenda.</summary>
public class Servico : Entidade
{
    public string Nome { get; set; } = string.Empty;
    public decimal Preco { get; set; }
    public int DuracaoMinutos { get; set; }
    public bool Ativo { get; set; } = true;
}

/// <summary>Configurações da clínica (registro único).</summary>
public class Configuracao : Entidade
{
    public string NomeClinica { get; set; } = string.Empty;
    public string? Telefone { get; set; }
    public TimeOnly HorarioAbertura { get; set; } = new(8, 0);
    public TimeOnly HorarioFechamento { get; set; } = new(18, 0);
    public int DiasAntecedenciaLembreteVacina { get; set; } = 7;
    public string? EmailEnvio { get; set; }
}
