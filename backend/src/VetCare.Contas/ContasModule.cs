using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using VetCare.Contas.Contracts;
using VetCare.Contas.Entities;
using VetCare.Contas.Repositories;
using VetCare.Contas.Seed;
using VetCare.Contas.Services;
using VetCare.Shared.Modulos;

namespace VetCare.Contas;

public static class ContasModule
{
    /// <summary>
    /// Registra Identity + JWT + serviços de contas.
    /// <typeparamref name="TContext"/> é o DbContext do host (o módulo não conhece o VetCareDbContext).
    /// </summary>
    public static IServiceCollection AddContasModule<TContext>(this IServiceCollection services, IConfiguration config)
        where TContext : DbContext
    {
        services.AddOptions<JwtOptions>()
            .Bind(config.GetSection(JwtOptions.Secao))
            .Validate(o => o.Chave.Length >= 32,
                "Configure 'Jwt:Chave' (mínimo 32 caracteres) em User Secrets ou variável de ambiente Jwt__Chave.")
            .ValidateOnStart();
        services.Configure<SeedOptions>(config.GetSection(SeedOptions.Secao));
        services.Configure<FrontendOptions>(config.GetSection(FrontendOptions.Secao));

        services.AddIdentityCore<Usuario>(o =>
            {
                o.User.RequireUniqueEmail = true;
                o.Password.RequiredLength = 8;
                o.Password.RequireDigit = true;
                o.Password.RequireUppercase = true;
                o.Password.RequireLowercase = true;
                o.Password.RequireNonAlphanumeric = false;
                o.Lockout.MaxFailedAccessAttempts = 5;
                o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
                o.Lockout.AllowedForNewUsers = true;
            })
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<TContext>()
            .AddErrorDescriber<IdentityErrorsPtBr>()
            .AddDefaultTokenProviders(); // token de redefinição de senha (REQ 03)

        // O token de redefinição é protegido pelo Data Protection e vale por 1 hora.
        services.AddDataProtection();
        services.Configure<DataProtectionTokenProviderOptions>(o => o.TokenLifespan = TimeSpan.FromHours(1));

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        // Configurado a partir de IOptions<JwtOptions> (lido quando a API sobe, não no registro).
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>>((o, opcoes) =>
            {
                var jwt = opcoes.Value;
                o.MapInboundClaims = false; // mantém "sub", "role", "email" com os nomes originais
                o.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = jwt.Emissor,
                    ValidateAudience = true,
                    ValidAudience = jwt.Audiencia,
                    ValidateLifetime = true,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Chave)),
                    NameClaimType = JwtRegisteredClaimNames.Name,
                    RoleClaimType = ContasClaims.Perfil,
                    ClockSkew = TimeSpan.FromMinutes(1),
                };
            });
        services.AddAuthorization();

        services.AddHttpContextAccessor();
        services.AddScoped<IUsuarioAtual, UsuarioAtual>();
        services.AddScoped<ITokenService, TokenService>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IUsuarioService, UsuarioService>();
        services.AddScoped<IUsuarioRepository, UsuarioRepository>();
        services.AddScoped<IModuloSeeder, ContasSeeder>();

        services.AddControllers().AddApplicationPart(typeof(ContasModule).Assembly);
        return services;
    }
}
