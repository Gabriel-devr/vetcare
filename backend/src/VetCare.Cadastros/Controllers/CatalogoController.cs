using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VetCare.Cadastros.Contracts;
using VetCare.Cadastros.DTOs;
using VetCare.Contas.Contracts;
using VetCare.Shared.Erros;
using VetCare.Shared.Paginacao;

namespace VetCare.Cadastros.Controllers;

/// <summary>
/// Veterinários, serviços e configuração — somente leitura nesta sprint
/// (usados para montar o agendamento). O cadastro completo é o REQ 06.
/// </summary>
[ApiController]
[Route("api")]
[Authorize]
[Produces("application/json")]
public class CatalogoController(
    IVeterinarioService veterinarios,
    IServicoService servicos,
    IConfiguracaoService configuracao) : ControllerBase
{
    [HttpGet("veterinarios")]
    public async Task<ActionResult<IReadOnlyList<VeterinarioDto>>> Veterinarios(
        [FromQuery] bool somenteAtivos = true, CancellationToken ct = default) =>
        Ok(await veterinarios.ListarAsync(somenteAtivos, ct));

    [HttpGet("veterinarios/{id:guid}")]
    public async Task<ActionResult<VeterinarioDto>> Veterinario(Guid id, CancellationToken ct) =>
        Ok(await veterinarios.BuscarAsync(id, ct) ?? throw NaoEncontradoException.Para("Veterinário", id));

    [HttpGet("servicos")]
    public async Task<ActionResult<IReadOnlyList<ServicoDto>>> Servicos(
        [FromQuery] bool somenteAtivos = true, CancellationToken ct = default) =>
        Ok(await servicos.ListarAsync(somenteAtivos, ct));

    [HttpGet("configuracao")]
    public async Task<ActionResult<ConfiguracaoDto>> Configuracao(CancellationToken ct) =>
        Ok(await configuracao.ObterAsync(ct));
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
