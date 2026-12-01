using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VetCare.Agenda.Entities;
using VetCare.Prontuario.Entities;

namespace VetCare.Prontuario.Configurations;

internal sealed class AtendimentoConfiguration : IEntityTypeConfiguration<Atendimento>
{
    /// <summary>Uma consulta só pode ter um atendimento.</summary>
    public const string IndiceConsultaUnica = "UX_Atendimentos_Consulta";

    public void Configure(EntityTypeBuilder<Atendimento> b)
    {
        b.ToTable("Atendimentos");
        b.Property(a => a.DataAtendimento).HasColumnType("timestamp without time zone");
        b.Property(a => a.Queixa).HasMaxLength(2000);
        b.Property(a => a.Diagnostico).HasMaxLength(2000);
        b.Property(a => a.Procedimentos).HasMaxLength(4000);
        b.Property(a => a.Observacoes).HasMaxLength(4000);
        b.Property(a => a.Peso).HasPrecision(6, 2);
        b.Property(a => a.Temperatura).HasPrecision(4, 1);

        b.HasIndex(a => a.ConsultaId).IsUnique().HasDatabaseName(IndiceConsultaUnica);
        b.HasIndex(a => new { a.AnimalId, a.DataAtendimento });

        b.HasOne<Consulta>().WithOne().HasForeignKey<Atendimento>(a => a.ConsultaId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(a => a.Animal).WithMany().HasForeignKey(a => a.AnimalId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(a => a.Veterinario).WithMany().HasForeignKey(a => a.VeterinarioId).OnDelete(DeleteBehavior.Restrict);

        b.HasMany(a => a.Prescricoes).WithOne().HasForeignKey(p => p.AtendimentoId).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(a => a.Adendos).WithOne().HasForeignKey(p => p.AtendimentoId).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(a => a.Anexos).WithOne().HasForeignKey(p => p.AtendimentoId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class AdendoConfiguration : IEntityTypeConfiguration<Adendo>
{
    public void Configure(EntityTypeBuilder<Adendo> b)
    {
        b.ToTable("Adendos");
        b.Property(a => a.Texto).HasMaxLength(4000);
        b.Property(a => a.AutorNome).HasMaxLength(150);
        b.HasIndex(a => a.AtendimentoId);
    }
}

internal sealed class PrescricaoConfiguration : IEntityTypeConfiguration<Prescricao>
{
    public void Configure(EntityTypeBuilder<Prescricao> b)
    {
        b.ToTable("Prescricoes");
        b.Property(p => p.Medicamento).HasMaxLength(150);
        b.Property(p => p.Dose).HasMaxLength(100);
        b.Property(p => p.Frequencia).HasMaxLength(100);
        b.Property(p => p.Duracao).HasMaxLength(100);
        b.HasIndex(p => p.AtendimentoId);
    }
}

internal sealed class AnexoConfiguration : IEntityTypeConfiguration<Anexo>
{
    public void Configure(EntityTypeBuilder<Anexo> b)
    {
        b.ToTable("AtendimentoAnexos");
        b.Property(a => a.NomeArquivo).HasMaxLength(200);
        b.Property(a => a.TipoConteudo).HasMaxLength(100);
        b.Property(a => a.CaminhoStorage).HasMaxLength(300);
        b.HasIndex(a => a.AtendimentoId);
    }
}

internal sealed class VacinaConfiguration : IEntityTypeConfiguration<Vacina>
{
    public void Configure(EntityTypeBuilder<Vacina> b)
    {
        b.ToTable("Vacinas", t =>
            t.HasCheckConstraint("CK_Vacinas_ProximaDose", "\"ProximaDose\" IS NULL OR \"ProximaDose\" > \"DataAplicacao\""));
        b.Property(v => v.Tipo).HasMaxLength(100);
        b.Property(v => v.Lote).HasMaxLength(50);
        b.Property(v => v.LembreteEnviadoEm).HasColumnType("timestamp with time zone");

        b.HasIndex(v => new { v.AnimalId, v.DataAplicacao });
        b.HasIndex(v => v.ProximaDose);

        b.HasOne(v => v.Animal).WithMany().HasForeignKey(v => v.AnimalId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(v => v.Veterinario).WithMany().HasForeignKey(v => v.VeterinarioId).OnDelete(DeleteBehavior.Restrict);
    }
}
