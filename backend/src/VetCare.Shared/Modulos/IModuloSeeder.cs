namespace VetCare.Shared.Modulos;

/// <summary>
/// Popula dados iniciais de um módulo (perfis, usuários de demonstração, serviços...).
/// O host executa todos os seeders registrados, em ordem crescente de <see cref="Ordem"/>.
/// Cada seeder deve ser idempotente (não duplicar dados se rodar de novo).
/// </summary>
public interface IModuloSeeder
{
    int Ordem { get; }
    Task ExecutarAsync(CancellationToken ct = default);
}
