using Microsoft.Extensions.DependencyInjection;
using VetCare.Cadastros.Contracts;
using VetCare.Cadastros.Repositories;
using VetCare.Cadastros.Seed;
using VetCare.Cadastros.Services;
using VetCare.Shared.Modulos;

namespace VetCare.Cadastros;

public static class CadastrosModule
{
    public static IServiceCollection AddCadastrosModule(this IServiceCollection services)
    {
        services.AddScoped<ITutorRepository, TutorRepository>();
        services.AddScoped<IAnimalRepository, AnimalRepository>();
        services.AddScoped<ICatalogoRepository, CatalogoRepository>();

        services.AddScoped<ITutorService, TutorService>();
        services.AddScoped<IAnimalService, AnimalService>();
        services.AddScoped<IVeterinarioService, VeterinarioService>();
        services.AddScoped<IServicoService, ServicoService>();
        services.AddScoped<IConfiguracaoService, ConfiguracaoService>();

        services.AddScoped<IModuloSeeder, CadastrosSeeder>();

        services.AddControllers().AddApplicationPart(typeof(CadastrosModule).Assembly);
        return services;
    }
}
