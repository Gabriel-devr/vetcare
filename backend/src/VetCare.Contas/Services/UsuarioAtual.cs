using Microsoft.AspNetCore.Http;
using Microsoft.IdentityModel.JsonWebTokens;
using VetCare.Contas.Contracts;
using VetCare.Shared.Erros;

namespace VetCare.Contas.Services;

/// <summary>Lê o usuário logado das claims do token JWT da requisição atual.</summary>
internal sealed class UsuarioAtual(IHttpContextAccessor http) : IUsuarioAtual
{
    private System.Security.Claims.ClaimsPrincipal? Principal => http.HttpContext?.User;

    public bool Autenticado => Principal?.Identity?.IsAuthenticated == true;

    public Guid Id =>
        Guid.TryParse(Principal?.FindFirst(JwtRegisteredClaimNames.Sub)?.Value, out var id)
            ? id
            : throw new NaoAutorizadoException("Usuário não autenticado.");

    public bool EstaNoPerfil(string perfil) => Principal?.IsInRole(perfil) == true;
}
