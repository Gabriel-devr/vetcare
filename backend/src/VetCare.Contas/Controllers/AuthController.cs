using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VetCare.Contas.Contracts;
using VetCare.Contas.DTOs;

namespace VetCare.Contas.Controllers;

/// <summary>REQ 01 — Login e dados do usuário logado. REQ 03 — Recuperação de senha.</summary>
[ApiController]
[Route("api/auth")]
[Produces("application/json")]
public class AuthController(IAuthService auth, IUsuarioService usuarios, IUsuarioAtual usuarioAtual) : ControllerBase
{
    /// <summary>Autentica com e-mail e senha e devolve o token JWT.</summary>
    [HttpPost("login")]
    [AllowAnonymous]
    [ProducesResponseType<LoginRespostaDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<LoginRespostaDto>> Login(LoginDto dto, CancellationToken ct) =>
        Ok(await auth.LoginAsync(dto, ct));

    /// <summary>Dados do usuário dono do token.</summary>
    [HttpGet("me")]
    [Authorize]
    public async Task<ActionResult<UsuarioDto>> Me(CancellationToken ct) =>
        Ok(await usuarios.ObterAsync(usuarioAtual.Id, ct));

    /// <summary>
    /// REQ 03 — Envia o link de redefinição para o e-mail informado.
    /// A resposta é sempre a mesma, exista ou não o e-mail (não revela quem é cadastrado).
    /// </summary>
    [HttpPost("recuperar-senha")]
    [AllowAnonymous]
    [ProducesResponseType<MensagemDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<MensagemDto>> RecuperarSenha(RecuperarSenhaDto dto, CancellationToken ct)
    {
        await auth.SolicitarRecuperacaoSenhaAsync(dto, ct);
        return Ok(new MensagemDto(
            "Se o e-mail estiver cadastrado, você vai receber as instruções para criar uma nova senha."));
    }

    /// <summary>REQ 03 — Define a nova senha com o token recebido por e-mail.</summary>
    [HttpPost("redefinir-senha")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> RedefinirSenha(RedefinirSenhaDto dto, CancellationToken ct)
    {
        await auth.RedefinirSenhaAsync(dto, ct);
        return NoContent();
    }
}
