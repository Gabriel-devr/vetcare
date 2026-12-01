using VetCare.Contas.DTOs;
using VetCare.Shared.Paginacao;

namespace VetCare.Contas.Contracts;

/// <summary>REQ 01 — autenticação.</summary>
public interface IAuthService
{
    Task<LoginRespostaDto> LoginAsync(LoginDto dto, CancellationToken ct = default);

    /// <summary>
    /// REQ 03 — gera o link de redefinição e manda por e-mail. Não informa se o e-mail existe
    /// (a resposta é sempre a mesma, para não revelar quem é cadastrado).
    /// </summary>
    Task SolicitarRecuperacaoSenhaAsync(RecuperarSenhaDto dto, CancellationToken ct = default);

    /// <summary>REQ 03 — troca a senha usando o token recebido por e-mail (válido por tempo limitado).</summary>
    Task RedefinirSenhaAsync(RedefinirSenhaDto dto, CancellationToken ct = default);
}

/// <summary>REQ 02 — gerenciamento de usuários e perfis.</summary>
public interface IUsuarioService
{
    Task<PaginaResultado<UsuarioDto>> ListarAsync(PaginaQuery pagina, string? busca, string? perfil, CancellationToken ct = default);
    Task<UsuarioDto> ObterAsync(Guid id, CancellationToken ct = default);
    Task<UsuarioDto> CriarAsync(CriarUsuarioDto dto, CancellationToken ct = default);
    Task<UsuarioDto> AtualizarAsync(Guid id, AtualizarUsuarioDto dto, CancellationToken ct = default);
    Task<UsuarioDto> DefinirAtivoAsync(Guid id, bool ativo, CancellationToken ct = default);

    /// <summary>Usado por outros módulos para validar o vínculo com um usuário (ex.: tutor com acesso).</summary>
    Task<UsuarioDto?> BuscarAsync(Guid id, CancellationToken ct = default);
}
