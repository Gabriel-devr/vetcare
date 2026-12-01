using VetCare.Agenda.Contracts;
using VetCare.Agenda.Entities;
using VetCare.Cadastros.Contracts;
using VetCare.Contas.Contracts;
using VetCare.Financeiro.Contracts;
using VetCare.Financeiro.DTOs;
using VetCare.Financeiro.Entities;
using VetCare.Financeiro.Repositories;
using VetCare.Shared.Erros;
using VetCare.Shared.Paginacao;
using VetCare.Shared.Tempo;

namespace VetCare.Financeiro.Services;

/// <summary>Regras de pagamento: um confirmado por consulta, sem edição, correção por estorno.</summary>
internal sealed class PagamentoService(
    IFinanceiroRepository repo,
    IAgendaService agenda,
    IServicoService servicos,
    IUsuarioAtual usuarioAtual,
    IRelogioClinica relogio) : IPagamentoService
{
    public Task<PaginaResultado<PagamentoDto>> ListarAsync(FiltroPagamentos filtro, PaginaQuery pagina, CancellationToken ct = default) =>
        repo.ListarPagamentosAsync(filtro, pagina, ct);

    public Task<PaginaResultado<PendentePagamentoDto>> ListarPendentesAsync(PaginaQuery pagina, CancellationToken ct = default) =>
        repo.ListarPendentesAsync(pagina, ct);

    public async Task<PagamentoDto> RegistrarAsync(RegistrarPagamentoDto dto, CancellationToken ct = default)
    {
        var consulta = await agenda.ObterAsync(dto.ConsultaId, ct);
        if (consulta.Status == StatusConsulta.Cancelada)
            throw new RegraNegocioException("Consulta cancelada não pode receber pagamento.");

        var servico = await servicos.BuscarAsync(consulta.ServicoId, ct)
                      ?? throw new RegraNegocioException("O serviço da consulta não existe mais.");
        var valor = dto.Valor ?? servico.Preco;
        if (valor <= 0)
            throw new RegraNegocioException("Informe o valor do pagamento (o serviço não tem preço cadastrado).");

        var pagamento = new Pagamento
        {
            ConsultaId = consulta.Id,
            Valor = decimal.Round(valor, 2),
            Forma = dto.Forma!.Value,
            DataPagamento = relogio.AgoraLocal,
            Status = StatusPagamento.Confirmado,
            RegistradoPorUsuarioId = usuarioAtual.Id,
        };

        // A checagem e o INSERT acontecem juntos; o índice único filtrado do banco é a última defesa.
        await repo.EmTransacaoAsync(async () =>
        {
            if (await repo.ExistePagamentoConfirmadoAsync(consulta.Id, ct))
                throw new ConflitoException("Esta consulta já possui um pagamento confirmado. Para cobrar de novo, estorne o anterior.");
            repo.Adicionar(pagamento);
            await repo.SalvarAsync(ct);
            return pagamento.Id;
        }, ct);

        return (await repo.ObterPagamentoDtoAsync(pagamento.Id, ct))!;
    }

    public async Task<PagamentoDto> EstornarAsync(Guid id, string motivo, CancellationToken ct = default)
    {
        var pagamento = await repo.ObterPagamentoAsync(id, ct) ?? throw NaoEncontradoException.Para("Pagamento", id);
        if (pagamento.Status != StatusPagamento.Confirmado)
            throw new RegraNegocioException("Este pagamento já foi estornado.");

        pagamento.Status = StatusPagamento.Estornado;
        pagamento.MotivoEstorno = motivo.Trim();
        pagamento.EstornadoEm = relogio.AgoraUtc;
        await repo.SalvarAsync(ct);
        return (await repo.ObterPagamentoDtoAsync(id, ct))!;
    }
}

internal sealed class DespesaService(
    IFinanceiroRepository repo,
    IUsuarioAtual usuarioAtual,
    IRelogioClinica relogio) : IDespesaService
{
    public Task<PaginaResultado<DespesaDto>> ListarAsync(FiltroDespesas filtro, PaginaQuery pagina, CancellationToken ct = default) =>
        repo.ListarDespesasAsync(filtro, pagina, ct);

    public async Task<DespesaDto> ObterAsync(Guid id, CancellationToken ct = default) =>
        Mapear(await repo.ObterDespesaAsync(id, ct) ?? throw NaoEncontradoException.Para("Despesa", id));

    public async Task<DespesaDto> CriarAsync(SalvarDespesaDto dto, CancellationToken ct = default)
    {
        var despesa = new Despesa { RegistradoPorUsuarioId = usuarioAtual.Id };
        Preencher(despesa, dto);
        repo.Adicionar(despesa);
        await repo.SalvarAsync(ct);
        return Mapear(despesa);
    }

    public async Task<DespesaDto> AtualizarAsync(Guid id, SalvarDespesaDto dto, CancellationToken ct = default)
    {
        var despesa = await repo.ObterDespesaAsync(id, ct) ?? throw NaoEncontradoException.Para("Despesa", id);
        Preencher(despesa, dto); // a auditoria guarda o "de → para" de cada campo
        await repo.SalvarAsync(ct);
        return Mapear(despesa);
    }

    public async Task ExcluirAsync(Guid id, CancellationToken ct = default)
    {
        var despesa = await repo.ObterDespesaAsync(id, ct) ?? throw NaoEncontradoException.Para("Despesa", id);
        repo.Remover(despesa);
        await repo.SalvarAsync(ct);
    }

    private void Preencher(Despesa despesa, SalvarDespesaDto dto)
    {
        var data = dto.Data!.Value;
        if (data > DateOnly.FromDateTime(relogio.AgoraLocal))
            throw new RegraNegocioException("A data da despesa não pode estar no futuro.");

        despesa.Descricao = dto.Descricao.Trim();
        despesa.Categoria = dto.Categoria!.Value;
        despesa.Valor = decimal.Round(dto.Valor, 2);
        despesa.Data = data;
    }

    private static DespesaDto Mapear(Despesa d) =>
        new(d.Id, d.Descricao, d.Categoria, d.Valor, d.Data, d.RegistradoPorUsuarioId);
}
