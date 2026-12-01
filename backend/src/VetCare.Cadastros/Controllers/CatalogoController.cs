using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VetCare.Cadastros.Contracts;
using VetCare.Cadastros.DTOs;
using VetCare.Contas.Contracts;
using VetCare.Shared.Erros;
using VetCare.Shared.Paginacao;

namespace VetCare.Cadastros.Controllers;

/// <summary>
/// REQ 06 — Veterinários. Leitura para qualquer usuário logado (usada na agenda);
/// cadastro e edição só pelo Admin. Ativar/desativar o acesso é feito em PATCH /api/usuarios/{usuarioId}/ativo.
/// </summary>
[ApiController]
[Route("api/veterinarios")]
[Authorize]
[Produces("application/json")]
public class VeterinariosController(IVeterinarioService veterinarios) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<VeterinarioDto>>> Listar(
        [FromQuery] bool somenteAtivos = true, CancellationToken ct = default) =>
        Ok(await veterinarios.ListarAsync(somenteAtivos, ct));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<VeterinarioDto>> Obter(Guid id, CancellationToken ct) =>
        Ok(await veterinarios.ObterAsync(id, ct));

    /// <summary>Cria o usuário de acesso (perfil Veterinario) e o cadastro com CRMV.</summary>
    [HttpPost]
    [Authorize(Roles = Perfis.Admin)]
    [ProducesResponseType<VeterinarioDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<VeterinarioDto>> Criar(CriarVeterinarioDto dto, CancellationToken ct)
    {
        var criado = await veterinarios.CriarAsync(dto, ct);
        return CreatedAtAction(nameof(Obter), new { id = criado.Id }, criado);
    }

    /// <summary>Atualiza nome, e-mail, CRMV e especialidade.</summary>
    [HttpPut("{id:guid}")]
    [Authorize(Roles = Perfis.Admin)]
    public async Task<ActionResult<VeterinarioDto>> Atualizar(Guid id, AtualizarVeterinarioDto dto, CancellationToken ct) =>
        Ok(await veterinarios.AtualizarAsync(id, dto, ct));
}

/// <summary>REQ 06 — Serviços da clínica. Leitura para usuários logados; cadastro só pelo Admin.</summary>
[ApiController]
[Route("api/servicos")]
[Authorize]
[Produces("application/json")]
public class ServicosController(IServicoService servicos) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ServicoDto>>> Listar(
        [FromQuery] bool somenteAtivos = true, CancellationToken ct = default) =>
        Ok(await servicos.ListarAsync(somenteAtivos, ct));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ServicoDto>> Obter(Guid id, CancellationToken ct) =>
        Ok(await servicos.ObterAsync(id, ct));

    [HttpPost]
    [Authorize(Roles = Perfis.Admin)]
    [ProducesResponseType<ServicoDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<ServicoDto>> Criar(SalvarServicoDto dto, CancellationToken ct)
    {
        var criado = await servicos.CriarAsync(dto, ct);
        return CreatedAtAction(nameof(Obter), new { id = criado.Id }, criado);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Roles = Perfis.Admin)]
    public async Task<ActionResult<ServicoDto>> Atualizar(Guid id, SalvarServicoDto dto, CancellationToken ct) =>
        Ok(await servicos.AtualizarAsync(id, dto, ct));

    /// <summary>Ativa ou desativa o serviço (serviço inativo não pode ser agendado).</summary>
    [HttpPatch("{id:guid}/ativo")]
    [Authorize(Roles = Perfis.Admin)]
    public async Task<ActionResult<ServicoDto>> DefinirAtivo(Guid id, DefinirServicoAtivoDto dto, CancellationToken ct) =>
        Ok(await servicos.DefinirAtivoAsync(id, dto.Ativo, ct));
}

/// <summary>REQ 06 — Configuração da clínica (horário de funcionamento, lembretes de vacina...).</summary>
[ApiController]
[Route("api/configuracao")]
[Authorize]
[Produces("application/json")]
public class ConfiguracaoController(IConfiguracaoService configuracao) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<ConfiguracaoDto>> Obter(CancellationToken ct) =>
        Ok(await configuracao.ObterAsync(ct));

    [HttpPut]
    [Authorize(Roles = Perfis.Admin)]
    public async Task<ActionResult<ConfiguracaoDto>> Atualizar(SalvarConfiguracaoDto dto, CancellationToken ct) =>
        Ok(await configuracao.AtualizarAsync(dto, ct));
}

/// <summary>Área do tutor logado: somente os próprios animais.</summary>
[ApiController]
[Route("api/me")]
[Authorize(Roles = Perfis.Tutor)]
[Produces("application/json")]
public class MeusAnimaisController(ITutorService tutores, IAnimalService animais, IUsuarioAtual usuarioAtual) : ControllerBase
{
    [HttpGet("animais")]
    public async Task<ActionResult<PaginaResultado<AnimalDto>>> MeusAnimais([FromQuery] PaginaQuery pagina, CancellationToken ct)
    {
        var tutor = await tutores.BuscarPorUsuarioAsync(usuarioAtual.Id, ct)
                    ?? throw new NaoEncontradoException("Seu usuário ainda não está vinculado a um cadastro de tutor.");
        return Ok(await animais.ListarAsync(pagina, null, tutor.Id, ct));
    }
}
