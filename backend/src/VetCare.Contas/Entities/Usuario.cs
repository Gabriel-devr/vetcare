using Microsoft.AspNetCore.Identity;

namespace VetCare.Contas.Entities;

/// <summary>
/// Usuário do sistema. Estende o IdentityUser (e-mail, hash da senha, lockout...).
/// O perfil (Admin, Recepcionista, Veterinario, Tutor) é uma role do Identity.
/// </summary>
public class Usuario : IdentityUser<Guid>
{
    public string Nome { get; set; } = string.Empty;
    public bool Ativo { get; set; } = true;
    public DateTime CriadoEm { get; set; } = DateTime.UtcNow;
}
