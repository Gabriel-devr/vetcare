using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VetCare.Notificacoes.Entities;

namespace VetCare.Notificacoes.Configurations;

internal sealed class NotificacaoConfiguration : IEntityTypeConfiguration<Notificacao>
{
    public void Configure(EntityTypeBuilder<Notificacao> b)
    {
        b.ToTable("Notificacoes");
        b.Property(n => n.Tipo).HasConversion<string>().HasMaxLength(20);
        b.Property(n => n.Status).HasConversion<string>().HasMaxLength(20);
        b.Property(n => n.DataEnvio).HasColumnType("timestamp with time zone");
        b.Property(n => n.Destinatario).HasMaxLength(256);
        b.Property(n => n.Assunto).HasMaxLength(200);
        b.Property(n => n.Detalhe).HasMaxLength(300);

        b.HasIndex(n => n.TutorId);
        b.HasIndex(n => n.ConsultaId);
        b.HasIndex(n => n.VacinaId);
        b.HasIndex(n => new { n.Tipo, n.Status });
    }
}
