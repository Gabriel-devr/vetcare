using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using VetCare.Contas.Contracts;
using VetCare.Contas.Entities;
using VetCare.Shared.Auditoria;
using VetCare.Shared.Entities;

namespace VetCare.Api.Data.Auditoria;

/// <summary>
/// Preenche a tabela de auditoria automaticamente a cada SaveChanges (ADR 005):
/// quem alterou, quando, de onde, qual registro e o "de → para" de cada campo.
/// Campos técnicos e sensíveis (hash de senha, carimbos de segurança, contadores de login) ficam de fora.
/// </summary>
public sealed class AuditoriaInterceptor(IHttpContextAccessor http) : SaveChangesInterceptor
{
    private static readonly HashSet<string> CamposIgnorados =
    [
        nameof(Entidade.Versao), nameof(Entidade.CriadoEm), nameof(Entidade.AtualizadoEm),
        nameof(Usuario.PasswordHash), nameof(Usuario.SecurityStamp), nameof(Usuario.ConcurrencyStamp),
        nameof(Usuario.AccessFailedCount), nameof(Usuario.LockoutEnd),
        nameof(Usuario.NormalizedEmail), nameof(Usuario.NormalizedUserName),
    ];

    internal static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    public override InterceptionResult<int> SavingChanges(DbContextEventData dados, InterceptionResult<int> resultado)
    {
        if (dados.Context is not null) Registrar(dados.Context);
        return base.SavingChanges(dados, resultado);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData dados, InterceptionResult<int> resultado, CancellationToken ct = default)
    {
        if (dados.Context is not null) Registrar(dados.Context);
        return base.SavingChangesAsync(dados, resultado, ct);
    }

    private void Registrar(DbContext db)
    {
        // O interceptor roda antes do DetectChanges do próprio SaveChanges.
        db.ChangeTracker.DetectChanges();

        var contexto = http.HttpContext;
        var usuarioAtual = contexto?.RequestServices.GetService<IUsuarioAtual>();
        Guid? usuarioId = usuarioAtual is { Autenticado: true } ? usuarioAtual.Id : null;
        var ip = contexto?.Connection.RemoteIpAddress?.ToString();
        var agora = DateTime.UtcNow;

        var registros = new List<RegistroAuditoria>();
        foreach (var entry in db.ChangeTracker.Entries().ToList())
        {
            if (!Auditavel(entry)) continue;

            var (acao, detalhes) = entry.State switch
            {
                EntityState.Added => (AcoesAuditoria.Criado, Valores(entry, atuais: true)),
                EntityState.Deleted => (AcoesAuditoria.Excluido, Valores(entry, atuais: false)),
                EntityState.Modified => (AcoesAuditoria.Alterado, Alteracoes(entry)),
                _ => (string.Empty, null),
            };
            if (detalhes is null) continue; // nada relevante mudou (ex.: só o contador de tentativas de login)

            registros.Add(new RegistroAuditoria
            {
                DataHora = agora,
                UsuarioId = usuarioId,
                Acao = acao,
                Entidade = NomeEntidade(entry),
                EntidadeId = Chave(entry),
                Detalhes = JsonSerializer.Serialize(detalhes, Json),
                Ip = ip,
            });
        }

        if (registros.Count > 0) db.AddRange(registros);
    }

    private static bool Auditavel(EntityEntry entry) =>
        entry.State is EntityState.Added or EntityState.Modified or EntityState.Deleted &&
        entry.Entity is Entidade or Usuario or IdentityUserRole<Guid>;

    private static string NomeEntidade(EntityEntry entry) =>
        entry.Entity is IdentityUserRole<Guid> ? "UsuarioPerfil" : entry.Metadata.ClrType.Name;

    private static string Chave(EntityEntry entry) =>
        string.Join(",", entry.Metadata.FindPrimaryKey()!.Properties
            .Select(p => entry.Property(p.Name).CurrentValue?.ToString()));

    private static Dictionary<string, object?>? Valores(EntityEntry entry, bool atuais)
    {
        var valores = entry.Properties
            .Where(p => !CamposIgnorados.Contains(p.Metadata.Name))
            .ToDictionary(p => p.Metadata.Name, p => atuais ? p.CurrentValue : p.OriginalValue);
        return valores.Count == 0 ? null : valores;
    }

    private static Dictionary<string, object?>? Alteracoes(EntityEntry entry)
    {
        var mudancas = entry.Properties
            .Where(p => p.IsModified && !CamposIgnorados.Contains(p.Metadata.Name) &&
                        !Equals(p.OriginalValue, p.CurrentValue))
            .ToDictionary(p => p.Metadata.Name, p => (object?)new { de = p.OriginalValue, para = p.CurrentValue });
        return mudancas.Count == 0 ? null : mudancas;
    }
}
