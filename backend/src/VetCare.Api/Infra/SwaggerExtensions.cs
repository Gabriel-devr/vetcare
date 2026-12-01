using Microsoft.OpenApi;

namespace VetCare.Api.Infra;

public static class SwaggerExtensions
{
    public static IServiceCollection AddSwaggerVetCare(this IServiceCollection services)
    {
        services.AddEndpointsApiExplorer();
        services.AddSwaggerGen(c =>
        {
            c.SwaggerDoc("v1", new OpenApiInfo
            {
                Title = "VetCare API",
                Version = "v1",
                Description = "Contas (REQ 01, 02, 03), Cadastros (REQ 04, 05, 06), Agenda (REQ 07, 08, 09) e auditoria. " +
                              "Faça login em POST /api/auth/login e cole o token em \"Authorize\".",
            });

            c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
                In = ParameterLocation.Header,
                Description = "Cole apenas o token (sem o prefixo \"Bearer\").",
            });
            c.AddSecurityRequirement(doc => new OpenApiSecurityRequirement
            {
                [new OpenApiSecuritySchemeReference("Bearer", doc)] = [],
            });

            // Comentários /// de todos os módulos viram a documentação dos endpoints.
            foreach (var xml in Directory.GetFiles(AppContext.BaseDirectory, "VetCare.*.xml"))
                c.IncludeXmlComments(xml);
        });
        return services;
    }
}
