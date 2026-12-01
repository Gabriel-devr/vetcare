using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VetCare.Financeiro.Entities;

namespace VetCare.Financeiro.Configurations;

internal sealed class PagamentoConfiguration : IEntityTypeConfiguration<Pagamento>
{
    /// <summary>Regra do banco: uma consulta só pode ter um pagamento confirmado.</summary>
    public const string IndicePagamentoConfirmadoUnico = "UX_Pagamentos_Consulta_Confirmado";

    public void Configure(EntityTypeBuilder<Pagamento> b)
    {
        b.ToTable("Pagamentos", t => t.HasCheckConstraint("CK_Pagamentos_Valor", "\"Valor\" > 0"));
        b.Property(p => p.Valor).HasPrecision(12, 2);
        b.Property(p => p.Forma).HasConversion<string>().HasMaxLength(20);
        b.Property(p => p.Status).HasConversion<string>().HasMaxLength(20);
        b.Property(p => p.MotivoEstorno).HasMaxLength(500);
        b.Property(p => p.DataPagamento).HasColumnType("timestamp without time zone");
        b.Property(p => p.EstornadoEm).HasColumnType("timestamp with time zone");

        b.HasIndex(p => p.ConsultaId)
            .IsUnique()
            .HasFilter("\"Status\" = 'Confirmado'")
            .HasDatabaseName(IndicePagamentoConfirmadoUnico);
        b.HasIndex(p => p.DataPagamento);

        b.HasOne(p => p.Consulta).WithMany().HasForeignKey(p => p.ConsultaId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class DespesaConfiguration : IEntityTypeConfiguration<Despesa>
{
    public void Configure(EntityTypeBuilder<Despesa> b)
    {
        b.ToTable("Despesas", t => t.HasCheckConstraint("CK_Despesas_Valor", "\"Valor\" > 0"));
        b.Property(d => d.Descricao).HasMaxLength(200);
        b.Property(d => d.Categoria).HasConversion<string>().HasMaxLength(20);
        b.Property(d => d.Valor).HasPrecision(12, 2);
        b.HasIndex(d => d.Data);
        b.HasIndex(d => d.Categoria);
    }
}
