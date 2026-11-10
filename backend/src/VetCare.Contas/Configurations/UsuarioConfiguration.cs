using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VetCare.Contas.Entities;

namespace VetCare.Contas.Configurations;

internal sealed class UsuarioConfiguration : IEntityTypeConfiguration<Usuario>
{
    public void Configure(EntityTypeBuilder<Usuario> b)
    {
        b.Property(u => u.Nome).HasMaxLength(150).IsRequired();
        b.Property(u => u.Ativo).HasDefaultValue(true);
    }
}
