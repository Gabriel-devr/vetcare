using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VetCare.Cadastros.Contracts;
using VetCare.Cadastros.DTOs;
using VetCare.Contas.Contracts;
using VetCare.Shared.Paginacao;

namespace VetCare.Cadastros.Controllers;

/// <summary>REQ 04 — Cadastro de tutores.</summary>
[ApiController]
[Route("api/tutores")]
[Authorize(Roles = Perfis.Funcionarios)] // leitura: funcionários; escrita: só Admin e Recepcionista
[Produces("application/json")]
public class TutoresController(ITutorService tutores, IAnimalService animais) : ControllerBase
{
    /// <summary>Lista tutores. "busca" procura por nome ou CPF.</summary>
    [HttpGet]
    public async Task<ActionResult<PaginaResultado<TutorDto>>> Listar(
        [FromQuery] PaginaQuery pagina, [FromQuery] string? busca, CancellationToken ct) =>
        Ok(await tutores.ListarAsync(pagina, busca, ct));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<TutorDto>> Obter(Guid id, CancellationToken ct) =>
        Ok(await tutores.ObterAsync(id, ct));

    /// <summary>Animais de um tutor.</summary>
    [HttpGet("{id:guid}/animais")]
    public async Task<ActionResult<PaginaResultado<AnimalDto>>> Animais(
        Guid id, [FromQuery] PaginaQuery pagina, CancellationToken ct)
    {
        await tutores.ObterAsync(id, ct); // 404 se o tutor não existir
        return Ok(await animais.ListarAsync(pagina, null, id, ct));
    }

    [HttpPost]
    [Authorize(Roles = Perfis.Equipe)]
    [ProducesResponseType<TutorDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<TutorDto>> Criar(SalvarTutorDto dto, CancellationToken ct)
    {
        var criado = await tutores.CriarAsync(dto, ct);
        return CreatedAtAction(nameof(Obter), new { id = criado.Id }, criado);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Roles = Perfis.Equipe)]
    public async Task<ActionResult<TutorDto>> Atualizar(Guid id, SalvarTutorDto dto, CancellationToken ct) =>
        Ok(await tutores.AtualizarAsync(id, dto, ct));

    /// <summary>Exclui o tutor (somente se não tiver animais).</summary>
    [HttpDelete("{id:guid}")]
    [Authorize(Roles = Perfis.Equipe)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Excluir(Guid id, CancellationToken ct)
    {
        await tutores.ExcluirAsync(id, ct);
        return NoContent();
    }
}
