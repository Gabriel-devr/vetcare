using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using VetCare.Agenda;
using VetCare.Cadastros;
using VetCare.Contas;
using VetCare.Contas.Entities;
using VetCare.Financeiro;
using VetCare.Notificacoes;
using VetCare.Prontuario;
using VetCare.Shared.Auditoria;
using VetCare.Shared.Entities;

namespace VetCare.Api.Data;

/// <summary>
/// Único DbContext do sistema (ADR 004). Inclui as tabelas do Identity e aplica as
/// configurações (IEntityTypeConfiguration) que cada módulo declara no seu próprio projeto.
/// </summary>
public class VetCareDbContext(DbContextOptions<VetCareDbContext> options)
    : IdentityDbContext<Usuario, IdentityRole<Guid>, Guid>(options)
{
    /// <summary>Trilha de auditoria (preenchida pelo AuditoriaInterceptor e pelo IAuditoria).</summary>
    public DbSet<RegistroAuditoria> Auditoria => Set<RegistroAuditoria>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.ApplyConfigurationsFromAssembly(typeof(ContasModule).Assembly);
        builder.ApplyConfigurationsFromAssembly(typeof(CadastrosModule).Assembly);
        builder.ApplyConfigurationsFromAssembly(typeof(AgendaModule).Assembly);
        builder.ApplyConfigurationsFromAssembly(typeof(ProntuarioModule).Assembly);
        builder.ApplyConfigurationsFromAssembly(typeof(FinanceiroModule).Assembly);
        builder.ApplyConfigurationsFromAssembly(typeof(NotificacoesModule).Assembly);
        builder.ApplyConfigurationsFromAssembly(typeof(VetCareDbContext).Assembly); // auditoria

        foreach (var tipo in builder.Model.GetEntityTypes().Where(t => typeof(Entidade).IsAssignableFrom(t.ClrType)))
        {
            var entidade = builder.Entity(tipo.ClrType);

            // Concorrência otimista: no PostgreSQL, uint + IsRowVersion() vira a coluna de sistema "xmin".
            if (Database.IsNpgsql())
                entidade.Property(nameof(Entidade.Versao)).IsRowVersion();
            else
                entidade.Ignore(nameof(Entidade.Versao));
        }
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken ct = default)
    {
        PreencherDatas();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, ct);
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        PreencherDatas();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    private void PreencherDatas()
    {
        var agora = DateTime.UtcNow;
        foreach (var entry in ChangeTracker.Entries<Entidade>())
        {
            if (entry.State == EntityState.Added) entry.Entity.CriadoEm = agora;
            else if (entry.State == EntityState.Modified) entry.Entity.AtualizadoEm = agora;
        }
    }
}
