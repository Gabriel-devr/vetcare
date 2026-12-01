using System.ComponentModel.DataAnnotations;

namespace VetCare.Contas.DTOs;

public record LoginDto(
    [Required, EmailAddress] string Email,
    [Required] string Senha);

public record LoginRespostaDto(string Token, DateTime ExpiraEm, UsuarioDto Usuario);

public record UsuarioDto(Guid Id, string Nome, string Email, string Perfil, bool Ativo);

public record CriarUsuarioDto(
    [Required, StringLength(150, MinimumLength = 2)] string Nome,
    [Required, EmailAddress, StringLength(256)] string Email,
    [Required, StringLength(100, MinimumLength = 8)] string Senha,
    [Required] string Perfil);

public record AtualizarUsuarioDto(
    [Required, StringLength(150, MinimumLength = 2)] string Nome,
    [Required, EmailAddress, StringLength(256)] string Email,
    [Required] string Perfil);

public record DefinirAtivoDto(bool Ativo);

// ---------- REQ 03 — Recuperação de senha ----------

public record RecuperarSenhaDto([Required, EmailAddress] string Email);

public record RedefinirSenhaDto(
    [Required, EmailAddress] string Email,
    [Required] string Token,
    [Required, StringLength(100, MinimumLength = 8)] string NovaSenha);

public record MensagemDto(string Mensagem);
