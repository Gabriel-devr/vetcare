using System.ComponentModel.DataAnnotations;
using VetCare.Cadastros.Entities;
using VetCare.Shared.Validacao;

namespace VetCare.Cadastros.DTOs;

// ---------- Tutor (REQ 04) ----------

public record TutorDto(
    Guid Id, string Nome, string Cpf, string Telefone, string? Email, string? Endereco,
    bool AceitaEmails, Guid? UsuarioId, int QuantidadeAnimais);

public record SalvarTutorDto(
    [Required, StringLength(150, MinimumLength = 2)] string Nome,
    [Required, Cpf] string Cpf,
    [Required, StringLength(20, MinimumLength = 8)] string Telefone,
    [EmailAddress, StringLength(256)] string? Email,
    [StringLength(300)] string? Endereco,
    bool AceitaEmails = true,
    // Opcional: usuário (perfil Tutor) que dá acesso ao sistema para este tutor.
    Guid? UsuarioId = null);

// ---------- Animal (REQ 05) ----------

public record AnimalDto(
    Guid Id, string Nome, string Especie, string? Raca, SexoAnimal Sexo, DateOnly? DataNascimento,
    decimal? Peso, string? Observacoes, Guid TutorId, string TutorNome);

public record SalvarAnimalDto(
    [Required, StringLength(100, MinimumLength = 1)] string Nome,
    [Required, StringLength(50, MinimumLength = 2)] string Especie,
    [StringLength(80)] string? Raca,
    SexoAnimal Sexo,
    DateOnly? DataNascimento,
    [Range(0.01, 999.99)] decimal? Peso,
    [StringLength(1000)] string? Observacoes,
    [Required] Guid TutorId);

// ---------- Somente leitura nesta sprint (cadastro completo = REQ 06) ----------

public record VeterinarioDto(Guid Id, Guid UsuarioId, string Nome, string Email, string Crmv, string? Especialidade, bool Ativo);

public record ServicoDto(Guid Id, string Nome, decimal Preco, int DuracaoMinutos, bool Ativo);

public record ConfiguracaoDto(
    string NomeClinica, string? Telefone, TimeOnly HorarioAbertura, TimeOnly HorarioFechamento,
    int DiasAntecedenciaLembreteVacina, string? EmailEnvio);
