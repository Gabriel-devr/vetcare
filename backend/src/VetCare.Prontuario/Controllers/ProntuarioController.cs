using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using VetCare.Contas.Contracts;
using VetCare.Prontuario.Contracts;
using VetCare.Prontuario.DTOs;
using VetCare.Shared.Erros;
using VetCare.Shared.Paginacao;

namespace VetCare.Prontuario.Controllers;

/// <summary>
/// Dados clínicos sensíveis: a Recepcionista não tem acesso. O Tutor lê apenas os próprios animais
/// (regra aplicada no Service) e não escreve nada.
/// </summary>
internal static class PerfisProntuario
{
    public const string Leitura = Perfis.Admin + "," + Perfis.Veterinario + "," + Perfis.Tutor;
}

/// <summary>REQ 10 (atendimento e prescrições), REQ 11 (adendos) e REQ 13 (anexos).</summary>
[ApiController]
[Route("api/atendimentos")]
[Authorize(Roles = PerfisProntuario.Leitura)]
[Produces("application/json")]
public class AtendimentosController(IProntuarioService prontuario) : ControllerBase
{
    /// <summary>Registra o atendimento de uma consulta (só o veterinário da consulta) e marca a consulta como Realizada.</summary>
    [HttpPost]
    [Authorize(Roles = Perfis.Veterinario)]
    [ProducesResponseType<AtendimentoDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AtendimentoDto>> Registrar(RegistrarAtendimentoDto dto, CancellationToken ct)
    {
        var atendimento = await prontuario.RegistrarAtendimentoAsync(dto, ct);
        return CreatedAtAction(nameof(Obter), new { id = atendimento.Id }, atendimento);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<AtendimentoDto>> Obter(Guid id, CancellationToken ct) =>
        Ok(await prontuario.ObterAtendimentoAsync(id, ct));

    [HttpGet("por-consulta/{consultaId:guid}")]
    public async Task<ActionResult<AtendimentoDto>> ObterPorConsulta(Guid consultaId, CancellationToken ct) =>
        Ok(await prontuario.ObterAtendimentoPorConsultaAsync(consultaId, ct));

    /// <summary>Não existe PUT/DELETE de atendimento: a correção é feita por adendo.</summary>
    [HttpPost("{id:guid}/adendos")]
    [Authorize(Roles = Perfis.Veterinario)]
    public async Task<ActionResult<AtendimentoDto>> AdicionarAdendo(Guid id, CriarAdendoDto dto, CancellationToken ct) =>
        Ok(await prontuario.AdicionarAdendoAsync(id, dto.Texto, ct));

    /// <summary>Anexa exame ou imagem (PDF, JPEG ou PNG, até 10 MB).</summary>
    [HttpPost("{id:guid}/anexos")]
    [Authorize(Roles = Perfis.Veterinario)]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(11 * 1024 * 1024)]
    [ProducesResponseType<AnexoDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<AnexoDto>> EnviarAnexo(Guid id, IFormFile arquivo, CancellationToken ct)
    {
        if (arquivo is null || arquivo.Length == 0) throw new RegraNegocioException("Envie um arquivo no campo 'arquivo'.");

        await using var stream = arquivo.OpenReadStream();
        var anexo = await prontuario.EnviarAnexoAsync(id, arquivo.FileName, arquivo.ContentType, arquivo.Length, stream, ct);
        return CreatedAtAction(nameof(Obter), new { id }, anexo);
    }

    /// <summary>Link temporário (5 minutos) para abrir o anexo. O bucket é privado.</summary>
    [HttpGet("{id:guid}/anexos/{anexoId:guid}/url")]
    public async Task<ActionResult<UrlAnexoDto>> UrlDoAnexo(Guid id, Guid anexoId, CancellationToken ct) =>
        Ok(await prontuario.UrlDoAnexoAsync(id, anexoId, ct));
}

/// <summary>REQ 11 (histórico clínico) e REQ 12 (carteira de vacinação) por animal.</summary>
[ApiController]
[Route("api/animais/{animalId:guid}")]
[Authorize(Roles = PerfisProntuario.Leitura)]
[Produces("application/json")]
public class ProntuarioAnimalController(IProntuarioService prontuario) : ControllerBase
{
    [HttpGet("prontuario")]
    public async Task<ActionResult<PaginaResultado<HistoricoItemDto>>> Historico(
        Guid animalId, [FromQuery] PaginaQuery pagina, CancellationToken ct) =>
        Ok(await prontuario.HistoricoDoAnimalAsync(animalId, pagina, ct));

    [HttpGet("vacinas")]
    public async Task<ActionResult<IReadOnlyList<VacinaDto>>> Carteira(Guid animalId, CancellationToken ct) =>
        Ok(await prontuario.CarteiraDoAnimalAsync(animalId, ct));
}

[ApiController]
[Route("api/vacinas")]
[Authorize(Roles = Perfis.Veterinario)]
[Produces("application/json")]
public class VacinasController(IProntuarioService prontuario) : ControllerBase
{
    /// <summary>Registra uma dose aplicada. Não há edição: o registro é definitivo.</summary>
    [HttpPost]
    [ProducesResponseType<VacinaDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<VacinaDto>> Registrar(RegistrarVacinaDto dto, CancellationToken ct)
    {
        var vacina = await prontuario.RegistrarVacinaAsync(dto, ct);
        return Created($"api/animais/{vacina.AnimalId}/vacinas", vacina);
    }
}
