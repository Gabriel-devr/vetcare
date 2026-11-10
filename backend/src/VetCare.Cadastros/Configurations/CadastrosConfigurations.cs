using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VetCare.Cadastros.Entities;

namespace VetCare.Cadastros.Configurations;

internal sealed class TutorConfiguration : IEntityTypeConfiguration<Tutor>
{
    public void Configure(EntityTypeBuilder<Tutor> b)
    {
        b.ToTable("Tutores");
        b.Property(t => t.Nome).HasMaxLength(150).IsRequired();
        b.Property(t => t.Cpf).HasMaxLength(11).IsFixedLength().IsRequired();
        b.Property(t => t.Telefone).HasMaxLength(20).IsRequired();
        b.Property(t => t.Email).HasMaxLength(256);
        b.Property(t => t.Endereco).HasMaxLength(300);

        b.HasIndex(t => t.Cpf).IsUnique();
        b.HasIndex(t => t.Nome);
        b.HasIndex(t => t.UsuarioId).IsUnique(); // um usuário = no máximo um tutor

        b.HasOne(t => t.Usuario).WithMany().HasForeignKey(t => t.UsuarioId).OnDelete(DeleteBehavior.SetNull);
        b.HasMany(t => t.Animais).WithOne(a => a.Tutor).HasForeignKey(a => a.TutorId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class AnimalConfiguration : IEntityTypeConfiguration<Animal>
{
    public void Configure(EntityTypeBuilder<Animal> b)
    {
        b.ToTable("Animais");
        b.Property(a => a.Nome).HasMaxLength(100).IsRequired();
        b.Property(a => a.Especie).HasMaxLength(50).IsRequired();
        b.Property(a => a.Raca).HasMaxLength(80);
        b.Property(a => a.Sexo).HasConversion<string>().HasMaxLength(20);
        b.Property(a => a.Peso).HasPrecision(6, 2);
        b.Property(a => a.Observacoes).HasMaxLength(1000);
        b.HasIndex(a => a.TutorId);
        b.HasIndex(a => a.Nome);
    }
}

internal sealed class VeterinarioConfiguration : IEntityTypeConfiguration<Veterinario>
{
    public void Configure(EntityTypeBuilder<Veterinario> b)
    {
        b.ToTable("Veterinarios");
        b.Property(v => v.Crmv).HasMaxLength(20).IsRequired();
        b.Property(v => v.Especialidade).HasMaxLength(100);
        b.HasIndex(v => v.Crmv).IsUnique();
        b.HasIndex(v => v.UsuarioId).IsUnique(); // 1:1 com Usuario
        b.HasOne(v => v.Usuario).WithMany().HasForeignKey(v => v.UsuarioId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class ServicoConfiguration : IEntityTypeConfiguration<Servico>
{
    public void Configure(EntityTypeBuilder<Servico> b)
    {
        b.ToTable("Servicos");
        b.Property(s => s.Nome).HasMaxLength(100).IsRequired();
        b.Property(s => s.Preco).HasPrecision(10, 2);
        b.HasIndex(s => s.Nome).IsUnique();
        b.ToTable(t => t.HasCheckConstraint("CK_Servicos_Duracao", "\"DuracaoMinutos\" > 0"));
    }
}

internal sealed class ConfiguracaoConfiguration : IEntityTypeConfiguration<Configuracao>
{
    public void Configure(EntityTypeBuilder<Configuracao> b)
    {
        b.ToTable("Configuracoes");
        b.Property(c => c.NomeClinica).HasMaxLength(150).IsRequired();
        b.Property(c => c.Telefone).HasMaxLength(20);
        b.Property(c => c.EmailEnvio).HasMaxLength(256);
    }
}
