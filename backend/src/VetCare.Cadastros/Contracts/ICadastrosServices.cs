using VetCare.Cadastros.DTOs;
using VetCare.Shared.Paginacao;

namespace VetCare.Cadastros.Contracts;

/// <summary>REQ 04 — Tutores.</summary>
public interface ITutorService
{
    Task<PaginaResultado<TutorDto>> ListarAsync(PaginaQuery pagina, string? busca, CancellationToken ct = default);
    Task<TutorDto> ObterAsync(Guid id, CancellationToken ct = default);
    Task<TutorDto> CriarAsync(SalvarTutorDto dto, CancellationToken ct = default);
    Task<TutorDto> AtualizarAsync(Guid id, SalvarTutorDto dto, CancellationToken ct = default);
    Task ExcluirAsync(Guid id, CancellationToken ct = default);

    /// <summary>Tutor vinculado a um usuário (para o perfil Tutor ver os próprios dados).</summary>
    Task<TutorDto?> BuscarPorUsuarioAsync(Guid usuarioId, CancellationToken ct = default);
}

/// <summary>REQ 05 — Animais.</summary>
public interface IAnimalService
{
    Task<PaginaResultado<AnimalDto>> ListarAsync(PaginaQuery pagina, string? busca, Guid? tutorId, CancellationToken ct = default);
    Task<AnimalDto> ObterAsync(Guid id, CancellationToken ct = default);
    Task<AnimalDto> CriarAsync(SalvarAnimalDto dto, CancellationToken ct = default);
    Task<AnimalDto> AtualizarAsync(Guid id, SalvarAnimalDto dto, CancellationToken ct = default);
    Task ExcluirAsync(Guid id, CancellationToken ct = default);

    /// <summary>Usado pela Agenda: devolve null se o animal não existir.</summary>
    Task<AnimalDto?> BuscarAsync(Guid id, CancellationToken ct = default);
}

/// <summary>REQ 06 — Veterinários.</summary>
public interface IVeterinarioService
{
    Task<IReadOnlyList<VeterinarioDto>> ListarAsync(bool somenteAtivos, CancellationToken ct = default);
    Task<VeterinarioDto?> BuscarAsync(Guid id, CancellationToken ct = default);
    Task<VeterinarioDto?> BuscarPorUsuarioAsync(Guid usuarioId, CancellationToken ct = default);
    Task<VeterinarioDto> ObterAsync(Guid id, CancellationToken ct = default);

    /// <summary>Cria o usuário com perfil Veterinario e o cadastro com CRMV na mesma transação.</summary>
    Task<VeterinarioDto> CriarAsync(CriarVeterinarioDto dto, CancellationToken ct = default);

    Task<VeterinarioDto> AtualizarAsync(Guid id, AtualizarVeterinarioDto dto, CancellationToken ct = default);
}

/// <summary>REQ 06 — Serviços da clínica. Serviço não é excluído: é desativado (consultas antigas apontam para ele).</summary>
public interface IServicoService
{
    Task<IReadOnlyList<ServicoDto>> ListarAsync(bool somenteAtivos, CancellationToken ct = default);
    Task<ServicoDto?> BuscarAsync(Guid id, CancellationToken ct = default);
    Task<ServicoDto> ObterAsync(Guid id, CancellationToken ct = default);
    Task<ServicoDto> CriarAsync(SalvarServicoDto dto, CancellationToken ct = default);
    Task<ServicoDto> AtualizarAsync(Guid id, SalvarServicoDto dto, CancellationToken ct = default);
    Task<ServicoDto> DefinirAtivoAsync(Guid id, bool ativo, CancellationToken ct = default);
}

/// <summary>REQ 06 — Configuração da clínica (registro único).</summary>
public interface IConfiguracaoService
{
    Task<ConfiguracaoDto> ObterAsync(CancellationToken ct = default);
    Task<ConfiguracaoDto> AtualizarAsync(SalvarConfiguracaoDto dto, CancellationToken ct = default);
}
