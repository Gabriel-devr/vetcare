using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VetCare.Cadastros.Entities;
using VetCare.Contas.Contracts;
using VetCare.Contas.DTOs;
using VetCare.Contas.Seed;
using VetCare.Shared.Modulos;

namespace VetCare.Cadastros.Seed;

/// <summary>
/// Dados iniciais: configuração da clínica, serviços, 2 veterinários e 1 tutor de demonstração
/// (com usuário de acesso e 2 animais). Idempotente.
/// </summary>
internal sealed class CadastrosSeeder(
    DbContext db,
    IUsuarioService usuarios,
    IOptions<SeedOptions> opcoes,
    ILogger<CadastrosSeeder> log) : IModuloSeeder
{
    public int Ordem => 20;

    public async Task ExecutarAsync(CancellationToken ct = default)
    {
        if (!await db.Set<Configuracao>().AnyAsync(ct))
        {
            db.Add(new Configuracao
            {
                NomeClinica = "Clínica Veterinária VetCare",
                Telefone = "(71) 3333-0000",
                HorarioAbertura = new TimeOnly(8, 0),
                HorarioFechamento = new TimeOnly(18, 0),
                DiasAntecedenciaLembreteVacina = 7,
                EmailEnvio = "nao-responda@vetcare.local",
            });
        }

        if (!await db.Set<Servico>().AnyAsync(ct))
        {
            db.AddRange(
                new Servico { Nome = "Consulta clínica", Preco = 150m, DuracaoMinutos = 30 },
                new Servico { Nome = "Vacinação", Preco = 90m, DuracaoMinutos = 15 },
                new Servico { Nome = "Retorno", Preco = 0m, DuracaoMinutos = 30 },
                new Servico { Nome = "Consulta especializada", Preco = 250m, DuracaoMinutos = 60 });
        }

        await db.SaveChangesAsync(ct);

        if (!await db.Set<Veterinario>().AnyAsync(ct))
        {
            await CriarVeterinarioAsync("Dra. Ana Souza", "ana.vet@vetcare.local", "CRMV-BA 12345", "Clínica geral", ct);
            await CriarVeterinarioAsync("Dr. Carlos Lima", "carlos.vet@vetcare.local", "CRMV-BA 67890", "Dermatologia", ct);
        }

        if (!await db.Set<Tutor>().AnyAsync(ct))
            await CriarTutorDemoAsync(ct);
    }

    private async Task CriarVeterinarioAsync(string nome, string email, string crmv, string especialidade, CancellationToken ct)
    {
        var usuario = await usuarios.CriarAsync(
            new CriarUsuarioDto(nome, email, opcoes.Value.SenhaPadrao, Perfis.Veterinario), ct);
        db.Add(new Veterinario { UsuarioId = usuario.Id, Crmv = crmv, Especialidade = especialidade });
        await db.SaveChangesAsync(ct);
        log.LogInformation("Seed: veterinário {Email} criado.", email);
    }

    private async Task CriarTutorDemoAsync(CancellationToken ct)
    {
        var usuario = await usuarios.CriarAsync(
            new CriarUsuarioDto("Maria Oliveira", "maria.tutor@vetcare.local", opcoes.Value.SenhaPadrao, Perfis.Tutor), ct);

        var tutor = new Tutor
        {
            Nome = "Maria Oliveira",
            Cpf = "52998224725",
            Telefone = "(71) 99999-0001",
            Email = "maria.tutor@vetcare.local",
            Endereco = "Rua da Clínica, 100 - Salvador/BA",
            UsuarioId = usuario.Id,
        };
        tutor.Animais.Add(new Animal { Nome = "Thor", Especie = "Cachorro", Raca = "Labrador", Sexo = SexoAnimal.Macho, DataNascimento = new DateOnly(2021, 5, 10), Peso = 28.5m });
        tutor.Animais.Add(new Animal { Nome = "Mia", Especie = "Gato", Raca = "SRD", Sexo = SexoAnimal.Femea, DataNascimento = new DateOnly(2023, 2, 1), Peso = 4.2m });

        db.Add(tutor);
        await db.SaveChangesAsync(ct);
        log.LogInformation("Seed: tutor de demonstração criado.");
    }
}
