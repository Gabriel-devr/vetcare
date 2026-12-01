using System.Text.RegularExpressions;
using VetCare.Cadastros.Contracts;
using VetCare.Cadastros.DTOs;
using VetCare.Cadastros.Entities;
using VetCare.Cadastros.Repositories;
using VetCare.Contas.Contracts;
using VetCare.Contas.DTOs;
using VetCare.Shared.Erros;

namespace VetCare.Cadastros.Services;

/// <summary>REQ 06 — Veterinários. O veterinário é um usuário (perfil Veterinario) + CRMV.</summary>
internal sealed partial class VeterinarioService(ICatalogoRepository repositorio, IUsuarioService usuarios) : IVeterinarioService
{
    public async Task<IReadOnlyList<VeterinarioDto>> ListarAsync(bool somenteAtivos, CancellationToken ct = default) =>
        await repositorio.ListarVeterinariosAsync(q => somenteAtivos ? q.Where(v => v.Usuario.Ativo) : q, ct);

    public async Task<VeterinarioDto?> BuscarAsync(Guid id, CancellationToken ct = default) =>
        (await repositorio.ListarVeterinariosAsync(q => q.Where(v => v.Id == id), ct)).FirstOrDefault();

    public async Task<VeterinarioDto?> BuscarPorUsuarioAsync(Guid usuarioId, CancellationToken ct = default) =>
        (await repositorio.ListarVeterinariosAsync(q => q.Where(v => v.UsuarioId == usuarioId), ct)).FirstOrDefault();

    public async Task<VeterinarioDto> ObterAsync(Guid id, CancellationToken ct = default) =>
        await BuscarAsync(id, ct) ?? throw NaoEncontradoException.Para("Veterinário", id);

    public async Task<VeterinarioDto> CriarAsync(CriarVeterinarioDto dto, CancellationToken ct = default)
    {
        var crmv = NormalizarCrmv(dto.Crmv);
        if (await repositorio.CrmvEmUsoAsync(crmv, null, ct))
            throw new ConflitoException("Já existe um veterinário com este CRMV.");

        // Usuário e veterinário são gravados juntos: se um falhar, nenhum dos dois fica no banco.
        var id = await repositorio.EmTransacaoAsync(async () =>
        {
            var usuario = await usuarios.CriarAsync(
                new CriarUsuarioDto(dto.Nome.Trim(), dto.Email, dto.Senha, Perfis.Veterinario), ct);

            var veterinario = new Veterinario
            {
                UsuarioId = usuario.Id,
                Crmv = crmv,
                Especialidade = Limpar(dto.Especialidade),
            };
            repositorio.Adicionar(veterinario);
            await repositorio.SalvarAsync(ct);
            return veterinario.Id;
        }, ct);

        return await ObterAsync(id, ct);
    }

    public async Task<VeterinarioDto> AtualizarAsync(Guid id, AtualizarVeterinarioDto dto, CancellationToken ct = default)
    {
        var veterinario = await repositorio.ObterVeterinarioAsync(id, ct) ?? throw NaoEncontradoException.Para("Veterinário", id);

        var crmv = NormalizarCrmv(dto.Crmv);
        if (await repositorio.CrmvEmUsoAsync(crmv, id, ct))
            throw new ConflitoException("Já existe um veterinário com este CRMV.");

        await repositorio.EmTransacaoAsync(async () =>
        {
            await usuarios.AtualizarAsync(veterinario.UsuarioId,
                new AtualizarUsuarioDto(dto.Nome.Trim(), dto.Email, Perfis.Veterinario), ct);

            veterinario.Crmv = crmv;
            veterinario.Especialidade = Limpar(dto.Especialidade);
            await repositorio.SalvarAsync(ct);
            return true;
        }, ct);

        return await ObterAsync(id, ct);
    }

    /// <summary>"crmv-ba  12345" → "CRMV-BA 12345" (evita duplicidade por espaço ou maiúscula).</summary>
    internal static string NormalizarCrmv(string crmv) => Espacos().Replace(crmv.Trim(), " ").ToUpperInvariant();

    private static string? Limpar(string? texto) => string.IsNullOrWhiteSpace(texto) ? null : texto.Trim();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Espacos();
}

/// <summary>REQ 06 — Serviços. Mudar a duração não altera consultas já marcadas (o fim delas já está gravado).</summary>
internal sealed class ServicoService(ICatalogoRepository repositorio) : IServicoService
{
    public async Task<IReadOnlyList<ServicoDto>> ListarAsync(bool somenteAtivos, CancellationToken ct = default) =>
        await repositorio.ListarServicosAsync(somenteAtivos, null, ct);

    public async Task<ServicoDto?> BuscarAsync(Guid id, CancellationToken ct = default) =>
        (await repositorio.ListarServicosAsync(false, id, ct)).FirstOrDefault();

    public async Task<ServicoDto> ObterAsync(Guid id, CancellationToken ct = default) =>
        await BuscarAsync(id, ct) ?? throw NaoEncontradoException.Para("Serviço", id);

    public async Task<ServicoDto> CriarAsync(SalvarServicoDto dto, CancellationToken ct = default)
    {
        var servico = new Servico();
        await AplicarAsync(servico, dto, null, ct);
        repositorio.Adicionar(servico);
        await repositorio.SalvarAsync(ct);
        return await ObterAsync(servico.Id, ct);
    }

    public async Task<ServicoDto> AtualizarAsync(Guid id, SalvarServicoDto dto, CancellationToken ct = default)
    {
        var servico = await repositorio.ObterServicoAsync(id, ct) ?? throw NaoEncontradoException.Para("Serviço", id);
        await AplicarAsync(servico, dto, id, ct);
        await repositorio.SalvarAsync(ct);
        return await ObterAsync(id, ct);
    }

    public async Task<ServicoDto> DefinirAtivoAsync(Guid id, bool ativo, CancellationToken ct = default)
    {
        var servico = await repositorio.ObterServicoAsync(id, ct) ?? throw NaoEncontradoException.Para("Serviço", id);
        servico.Ativo = ativo;
        await repositorio.SalvarAsync(ct);
        return await ObterAsync(id, ct);
    }

    private async Task AplicarAsync(Servico servico, SalvarServicoDto dto, Guid? idExistente, CancellationToken ct)
    {
        var nome = dto.Nome.Trim();
        if (await repositorio.NomeServicoEmUsoAsync(nome, idExistente, ct))
            throw new ConflitoException("Já existe um serviço com este nome.");

        servico.Nome = nome;
        servico.Preco = decimal.Round(dto.Preco, 2);
        servico.DuracaoMinutos = dto.DuracaoMinutos;
        servico.Ativo = dto.Ativo;
    }
}

/// <summary>REQ 06 — Configuração da clínica (registro único).</summary>
internal sealed class ConfiguracaoService(ICatalogoRepository repositorio) : IConfiguracaoService
{
    /// <summary>Se ainda não houver configuração salva, usa o padrão (08:00–18:00).</summary>
    public async Task<ConfiguracaoDto> ObterAsync(CancellationToken ct = default) =>
        ParaDto(await repositorio.ObterConfiguracaoAsync(ct) ?? new Configuracao { NomeClinica = "VetCare" });

    /// <summary>
    /// Mudar o horário de funcionamento vale para os próximos agendamentos;
    /// consultas já marcadas continuam como estão.
    /// </summary>
    public async Task<ConfiguracaoDto> AtualizarAsync(SalvarConfiguracaoDto dto, CancellationToken ct = default)
    {
        if (dto.HorarioFechamento <= dto.HorarioAbertura)
            throw new RegraNegocioException("O horário de fechamento precisa ser depois do horário de abertura.");

        var config = await repositorio.ObterConfiguracaoParaEdicaoAsync(ct);
        if (config is null)
        {
            config = new Configuracao();
            repositorio.Adicionar(config);
        }

        config.NomeClinica = dto.NomeClinica.Trim();
        config.Telefone = string.IsNullOrWhiteSpace(dto.Telefone) ? null : dto.Telefone.Trim();
        config.HorarioAbertura = dto.HorarioAbertura;
        config.HorarioFechamento = dto.HorarioFechamento;
        config.DiasAntecedenciaLembreteVacina = dto.DiasAntecedenciaLembreteVacina;
        config.EmailEnvio = string.IsNullOrWhiteSpace(dto.EmailEnvio) ? null : dto.EmailEnvio.Trim().ToLowerInvariant();

        await repositorio.SalvarAsync(ct);
        return ParaDto(config);
    }

    private static ConfiguracaoDto ParaDto(Configuracao c) =>
        new(c.NomeClinica, c.Telefone, c.HorarioAbertura, c.HorarioFechamento, c.DiasAntecedenciaLembreteVacina, c.EmailEnvio);
}
