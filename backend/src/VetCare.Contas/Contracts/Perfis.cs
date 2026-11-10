namespace VetCare.Contas.Contracts;

/// <summary>Perfis (roles) do VetCare. Usados em [Authorize(Roles = ...)].</summary>
public static class Perfis
{
    public const string Admin = "Admin";
    public const string Recepcionista = "Recepcionista";
    public const string Veterinario = "Veterinario";
    public const string Tutor = "Tutor";

    /// <summary>Equipe da clínica que cuida de cadastros e agenda.</summary>
    public const string Equipe = Admin + "," + Recepcionista;

    /// <summary>Todos os funcionários da clínica.</summary>
    public const string Funcionarios = Admin + "," + Recepcionista + "," + Veterinario;

    public static readonly IReadOnlyList<string> Todos = [Admin, Recepcionista, Veterinario, Tutor];

    /// <summary>Devolve o nome canônico do perfil (ignora maiúsculas/minúsculas) ou null.</summary>
    public static string? Normalizar(string? perfil) =>
        Todos.FirstOrDefault(p => string.Equals(p, perfil?.Trim(), StringComparison.OrdinalIgnoreCase));
}
