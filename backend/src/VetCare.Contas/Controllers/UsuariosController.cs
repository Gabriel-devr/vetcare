using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VetCare.Contas.Contracts;
using VetCare.Contas.DTOs;
using VetCare.Shared.Erros;
using VetCare.Shared.Paginacao;

namespace VetCare.Contas.Controllers;

/// <summary>REQ 02 — Gerenciamento de usuários e perfis (somente Admin).</summary>
[ApiController]
[Route("api/usuarios")]
[Authorize(Roles = Perfis.Admin)]
[Produces("application/json")]
public class UsuariosController(IUsuarioService usuarios) : ControllerBase
{
    /// <summary>Lista usuários. Filtros opcionais: busca (nome/e-mail) e perfil.</summary>
    [HttpGet]
    public async Task<ActionResult<PaginaResultado<UsuarioDto>>> Listar(
        [FromQuery] PaginaQuery pagina, [FromQuery] string? busca, [FromQuery] string? perfil, CancellationToken ct) =>
        Ok(await usuarios.ListarAsync(pagina, busca, perfil, ct));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<UsuarioDto>> Obter(Guid id, CancellationToken ct) =>
        Ok(await usuarios.ObterAsync(id, ct));

    /// <summary>
    /// Cria um usuário com um perfil: Admin, Recepcionista ou Tutor.
    /// Veterinários são criados em POST /api/veterinarios (o CRMV é obrigatório).
    /// </summary>
    [HttpPost]
    [ProducesResponseType<UsuarioDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<UsuarioDto>> Criar(CriarUsuarioDto dto, CancellationToken ct)
    {
        if (Perfis.Normalizar(dto.Perfil) == Perfis.Veterinario)
            throw new RegraNegocioException(
                "Para cadastrar um veterinário use o cadastro de veterinários, que exige o CRMV.");

        var criado = await usuarios.CriarAsync(dto, ct);
        return CreatedAtAction(nameof(Obter), new { id = criado.Id }, criado);
    }

    /// <summary>Atualiza nome, e-mail e perfil.</summary>
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<UsuarioDto>> Atualizar(Guid id, AtualizarUsuarioDto dto, CancellationToken ct) =>
        Ok(await usuarios.AtualizarAsync(id, dto, ct));

    /// <summary>Ativa ou desativa o acesso (usuário inativo não consegue logar).</summary>
    [HttpPatch("{id:guid}/ativo")]
    public async Task<ActionResult<UsuarioDto>> DefinirAtivo(Guid id, DefinirAtivoDto dto, CancellationToken ct) =>
        Ok(await usuarios.DefinirAtivoAsync(id, dto.Ativo, ct));
}
