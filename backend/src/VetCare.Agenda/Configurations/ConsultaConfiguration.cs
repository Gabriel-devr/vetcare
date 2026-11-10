using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VetCare.Agenda.Entities;

namespace VetCare.Agenda.Configurations;

internal sealed class ConsultaConfiguration : IEntityTypeConfiguration<Consulta>
{
    /// <summary>Nome do índice que impede dois agendamentos ativos do mesmo veterinário no mesmo horário.</summary>
    public const string IndiceHorarioUnico = "UX_Consultas_Veterinario_Horario";

    public void Configure(EntityTypeBuilder<Consulta> b)
    {
        b.ToTable("Consultas", t =>
            t.HasCheckConstraint("CK_Consultas_Periodo", "\"DataHoraFim\" > \"DataHora\""));

        // Horário local da clínica (sem fuso).
        b.Property(c => c.DataHora).HasColumnType("timestamp without time zone");
        b.Property(c => c.DataHoraFim).HasColumnType("timestamp without time zone");

        b.Property(c => c.Status).HasConversion<string>().HasMaxLength(20);
        b.Property(c => c.MotivoCancelamento).HasMaxLength(500);

        // Regra: um veterinário não tem duas consultas ativas no mesmo horário.
        b.HasIndex(c => new { c.VeterinarioId, c.DataHora })
            .IsUnique()
            .HasFilter("\"Status\" = 'Agendada'")
            .HasDatabaseName(IndiceHorarioUnico);

        b.HasIndex(c => c.DataHora);
        b.HasIndex(c => c.AnimalId);

        b.HasOne(c => c.Animal).WithMany().HasForeignKey(c => c.AnimalId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(c => c.Veterinario).WithMany().HasForeignKey(c => c.VeterinarioId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(c => c.Servico).WithMany().HasForeignKey(c => c.ServicoId).OnDelete(DeleteBehavior.Restrict);
    }
}
