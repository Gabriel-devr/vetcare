using VetCare.Cadastros.Contracts;
using VetCare.Cadastros.DTOs;
using VetCare.Cadastros.Repositories;

namespace VetCare.Cadastros.Services;

internal sealed class VeterinarioService(ICatalogoRepository repositorio) : IVeterinarioService
{
    public async Task<IReadOnlyList<VeterinarioDto>> ListarAsync(bool somenteAtivos, CancellationToken ct = default) =>
        await repositorio.ListarVeterinariosAsync(q => somenteAtivos ? q.Where(v => v.Usuario.Ativo) : q, ct);

    public async Task<VeterinarioDto?> BuscarAsync(Guid id, CancellationToken ct = default) =>
        (await repositorio.ListarVeterinariosAsync(q => q.Where(v => v.Id == id), ct)).FirstOrDefault();

    public async Task<VeterinarioDto?> BuscarPorUsuarioAsync(Guid usuarioId, CancellationToken ct = default) =>
        (await repositorio.ListarVeterinariosAsync(q => q.Where(v => v.UsuarioId == usuarioId), ct)).FirstOrDefault();
}

internal sealed class ServicoService(ICatalogoRepository repositorio) : IServicoService
{
    public async Task<IReadOnlyList<ServicoDto>> ListarAsync(bool somenteAtivos, CancellationToken ct = default) =>
        await repositorio.ListarServicosAsync(somenteAtivos, null, ct);

    public async Task<ServicoDto?> BuscarAsync(Guid id, CancellationToken ct = default) =>
        (await repositorio.ListarServicosAsync(false, id, ct)).FirstOrDefault();
}

internal sealed class ConfiguracaoService(ICatalogoRepository repositorio) : IConfiguracaoService
{
    /// <summary>Se ainda não houver configuração salva, usa o padrão (08:00–18:00).</summary>
    public async Task<ConfiguracaoDto> ObterAsync(CancellationToken ct = default)
    {
        var c = await repositorio.ObterConfiguracaoAsync(ct) ?? new Entities.Configuracao { NomeClinica = "VetCare" };
        return new ConfiguracaoDto(c.NomeClinica, c.Telefone, c.HorarioAbertura, c.HorarioFechamento,
            c.DiasAntecedenciaLembreteVacina, c.EmailEnvio);
    }
}
