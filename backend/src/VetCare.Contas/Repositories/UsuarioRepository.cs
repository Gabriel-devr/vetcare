using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using VetCare.Contas.DTOs;
using VetCare.Contas.Entities;
using VetCare.Shared.Paginacao;

namespace VetCare.Contas.Repositories;

internal interface IUsuarioRepository
{
    Task<PaginaResultado<UsuarioDto>> ListarAsync(PaginaQuery pagina, string? busca, string? perfil, CancellationToken ct);
}

/// <summary>Consultas de leitura de usuários junto com o perfil (join com as tabelas do Identity).</summary>
internal sealed class UsuarioRepository(DbContext db) : IUsuarioRepository
{
    public async Task<PaginaResultado<UsuarioDto>> ListarAsync(
        PaginaQuery pagina, string? busca, string? perfil, CancellationToken ct)
    {
        // Filtros aplicados sobre as entidades (antes da projeção), para o EF traduzir tudo em SQL.
        var query =
            from u in db.Set<Usuario>().AsNoTracking()
            join ur in db.Set<IdentityUserRole<Guid>>() on u.Id equals ur.UserId
            join r in db.Set<IdentityRole<Guid>>() on ur.RoleId equals r.Id
            select new { u.Id, u.Nome, u.Email, Perfil = r.Name, u.Ativo };

        if (!string.IsNullOrWhiteSpace(busca))
        {
            var termo = busca.Trim().ToLower();
            query = query.Where(x => x.Nome.ToLower().Contains(termo) || x.Email!.ToLower().Contains(termo));
        }

        if (!string.IsNullOrWhiteSpace(perfil))
            query = query.Where(x => x.Perfil == perfil);

        var total = await query.CountAsync(ct);
        var linhas = await query
            .OrderBy(x => x.Nome).ThenBy(x => x.Id)
            .Skip(pagina.Pular)
            .Take(pagina.TamanhoPagina)
            .ToListAsync(ct);

        var itens = linhas
            .Select(x => new UsuarioDto(x.Id, x.Nome, x.Email ?? string.Empty, x.Perfil ?? string.Empty, x.Ativo))
            .ToList();

        return new PaginaResultado<UsuarioDto>(itens, pagina.Pagina, pagina.TamanhoPagina, total);
    }
}
