using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VetCare.Cadastros.Contracts;
using VetCare.Cadastros.DTOs;
using VetCare.Contas.Contracts;
using VetCare.Shared.Paginacao;

namespace VetCare.Cadastros.Controllers;

/// <summary>REQ 05 — Cadastro de animais.</summary>
[ApiController]
[Route("api/animais")]
[Authorize(Roles = Perfis.Funcionarios)] // leitura: funcionários; escrita: só Admin e Recepcionista
[Produces("application/json")]
public class AnimaisController(IAnimalService animais) : ControllerBase
{
    /// <summary>Lista animais. "busca" procura pelo nome do animal ou do tutor.</summary>
    [HttpGet]
    public async Task<ActionResult<PaginaResultado<AnimalDto>>> Listar(
        [FromQuery] PaginaQuery pagina, [FromQuery] string? busca, [FromQuery] Guid? tutorId, CancellationToken ct) =>
        Ok(await animais.ListarAsync(pagina, busca, tutorId, ct));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<AnimalDto>> Obter(Guid id, CancellationToken ct) =>
        Ok(await animais.ObterAsync(id, ct));

    [HttpPost]
    [Authorize(Roles = Perfis.Equipe)]
    [ProducesResponseType<AnimalDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<AnimalDto>> Criar(SalvarAnimalDto dto, CancellationToken ct)
    {
        var criado = await animais.CriarAsync(dto, ct);
        return CreatedAtAction(nameof(Obter), new { id = criado.Id }, criado);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Roles = Perfis.Equipe)]
    public async Task<ActionResult<AnimalDto>> Atualizar(Guid id, SalvarAnimalDto dto, CancellationToken ct) =>
        Ok(await animais.AtualizarAsync(id, dto, ct));

    /// <summary>Exclui o animal (bloqueado se ele tiver consultas registradas).</summary>
    [HttpDelete("{id:guid}")]
    [Authorize(Roles = Perfis.Equipe)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Excluir(Guid id, CancellationToken ct)
    {
        await animais.ExcluirAsync(id, ct);
        return NoContent();
    }
}
