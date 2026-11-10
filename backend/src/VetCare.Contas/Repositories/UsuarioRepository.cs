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
        var query =
            from u in db.Set<Usuario>().AsNoTracking()
            join ur in db.Set<IdentityUserRole<Guid>>() on u.Id equals ur.UserId
            join r in db.Set<IdentityRole<Guid>>() on ur.RoleId equals r.Id
            select new UsuarioDto(u.Id, u.Nome, u.Email!, r.Name!, u.Ativo);

        if (!string.IsNullOrWhiteSpace(busca))
        {
            var termo = busca.Trim().ToLower();
            query = query.Where(u => u.Nome.ToLower().Contains(termo) || u.Email.ToLower().Contains(termo));
        }

        if (!string.IsNullOrWhiteSpace(perfil))
            query = query.Where(u => u.Perfil == perfil);

        var total = await query.CountAsync(ct);
        var itens = await query
            .OrderBy(u => u.Nome)
            .Skip(pagina.Pular)
            .Take(pagina.TamanhoPagina)
            .ToListAsync(ct);

        return new PaginaResultado<UsuarioDto>(itens, pagina.Pagina, pagina.TamanhoPagina, total);
    }
}
