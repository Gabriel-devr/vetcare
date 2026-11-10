using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VetCare.Contas.Contracts;
using VetCare.Contas.DTOs;

namespace VetCare.Contas.Controllers;

/// <summary>REQ 01 — Login e dados do usuário logado.</summary>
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
}
