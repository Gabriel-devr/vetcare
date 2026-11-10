using System.Security.Claims;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using VetCare.Contas.Entities;

namespace VetCare.Contas.Services;

internal interface ITokenService
{
    (string Token, DateTime ExpiraEm) Gerar(Usuario usuario, string perfil);
}

/// <remarks>Usa o relógio real do sistema: a validação do token (JwtBearer) também usa o relógio real.</remarks>
internal sealed class TokenService(IOptions<JwtOptions> opcoes) : ITokenService
{
    public (string Token, DateTime ExpiraEm) Gerar(Usuario usuario, string perfil)
    {
        var cfg = opcoes.Value;
        var agora = DateTime.UtcNow;
        var expiraEm = agora.AddMinutes(cfg.ExpiracaoMinutos);

        var descritor = new SecurityTokenDescriptor
        {
            Issuer = cfg.Emissor,
            Audience = cfg.Audiencia,
            IssuedAt = agora,
            NotBefore = agora,
            Expires = expiraEm,
            Subject = new ClaimsIdentity(
            [
                new Claim(JwtRegisteredClaimNames.Sub, usuario.Id.ToString()),
                new Claim(JwtRegisteredClaimNames.Email, usuario.Email ?? string.Empty),
                new Claim(JwtRegisteredClaimNames.Name, usuario.Nome),
                new Claim(ContasClaims.Perfil, perfil),
                new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            ]),
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(cfg.Chave)),
                SecurityAlgorithms.HmacSha256),
        };

        return (new JsonWebTokenHandler().CreateToken(descritor), expiraEm);
    }
}

internal static class ContasClaims
{
    /// <summary>Claim com o perfil do usuário (configurada como RoleClaimType do JwtBearer).</summary>
    public const string Perfil = "role";
}
