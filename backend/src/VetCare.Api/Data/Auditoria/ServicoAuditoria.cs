using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VetCare.Shared.Auditoria;

namespace VetCare.Api.Data.Auditoria;

/// <summary>Grava eventos (login, recuperação de senha) na mesma tabela de auditoria.</summary>
internal sealed class ServicoAuditoria(VetCareDbContext db, IHttpContextAccessor http) : IAuditoria
{
    public async Task RegistrarEventoAsync(string acao, Guid? usuarioId, object? detalhes = null, CancellationToken ct = default)
    {
        db.Add(new RegistroAuditoria
        {
            DataHora = DateTime.UtcNow,
            UsuarioId = usuarioId,
            Acao = acao,
            Detalhes = detalhes is null ? null : JsonSerializer.Serialize(detalhes, AuditoriaInterceptor.Json),
            Ip = http.HttpContext?.Connection.RemoteIpAddress?.ToString(),
        });
        await db.SaveChangesAsync(ct);
    }
}

internal sealed class RegistroAuditoriaConfiguration : IEntityTypeConfiguration<RegistroAuditoria>
{
    public void Configure(EntityTypeBuilder<RegistroAuditoria> b)
    {
        b.ToTable("Auditoria");
        b.HasKey(r => r.Id);
        b.Property(r => r.Acao).HasMaxLength(40).IsRequired();
        b.Property(r => r.Entidade).HasMaxLength(80);
        b.Property(r => r.EntidadeId).HasMaxLength(100);
        b.Property(r => r.Detalhes).HasColumnType("jsonb");
        b.Property(r => r.Ip).HasMaxLength(45);
        b.HasIndex(r => r.DataHora);
        b.HasIndex(r => new { r.Entidade, r.EntidadeId });
        b.HasIndex(r => r.UsuarioId);
    }
}
