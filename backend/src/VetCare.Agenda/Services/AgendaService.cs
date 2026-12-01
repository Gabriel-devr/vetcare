using Microsoft.Extensions.Logging;
using VetCare.Agenda.Contracts;
using VetCare.Agenda.DTOs;
using VetCare.Agenda.Entities;
using VetCare.Agenda.Repositories;
using VetCare.Cadastros.Contracts;
using VetCare.Contas.Contracts;
using VetCare.Notificacoes.Contracts;
using VetCare.Shared.Erros;
using VetCare.Shared.Paginacao;
using VetCare.Shared.Tempo;

namespace VetCare.Agenda.Services;

/// <summary>Regras da agenda. Fala com os outros módulos apenas pelas interfaces de Contracts.</summary>
internal sealed class AgendaService(
    IConsultaRepository consultas,
    IAnimalService animais,
    ITutorService tutores,
    IVeterinarioService veterinarios,
    IServicoService servicos,
    IConfiguracaoService configuracao,
    INotificacaoService notificacoes,
    IUsuarioAtual usuarioAtual,
    IRelogioClinica relogio,
    ILogger<AgendaService> log) : IAgendaService
{
    public async Task<ConsultaDto> AgendarAsync(AgendarConsultaDto dto, CancellationToken ct = default)
    {
        var animal = await animais.BuscarAsync(dto.AnimalId, ct)
                     ?? throw new RegraNegocioException("Animal informado não existe.");
        var veterinario = await veterinarios.BuscarAsync(dto.VeterinarioId, ct)
                          ?? throw new RegraNegocioException("Veterinário informado não existe.");
        if (!veterinario.Ativo) throw new RegraNegocioException("Veterinário inativo não pode receber agendamentos.");
        var servico = await servicos.BuscarAsync(dto.ServicoId, ct)
                      ?? throw new RegraNegocioException("Serviço informado não existe.");
        if (!servico.Ativo) throw new RegraNegocioException("Serviço inativo não pode ser agendado.");

        // Horário da clínica, sem segundos.
        var inicio = relogio.ParaHorarioClinica(dto.DataHora);
        inicio = new DateTime(inicio.Year, inicio.Month, inicio.Day, inicio.Hour, inicio.Minute, 0, DateTimeKind.Unspecified);
        var fim = inicio.AddMinutes(servico.DuracaoMinutos);

        if (inicio <= relogio.AgoraLocal)
            throw new RegraNegocioException("Não é possível agendar consultas em data/hora passada.");

        var cfg = await configuracao.ObterAsync(ct);
        if (!DentroDoExpediente(inicio, fim, cfg.HorarioAbertura, cfg.HorarioFechamento))
            throw new RegraNegocioException(
                $"Horário fora do expediente da clínica ({cfg.HorarioAbertura:HH\\:mm}–{cfg.HorarioFechamento:HH\\:mm}). " +
                $"O serviço '{servico.Nome}' dura {servico.DuracaoMinutos} min.");

        var consulta = await consultas.EmTransacaoAsync(async () =>
        {
            if (await consultas.ExisteConflitoAsync(veterinario.Id, inicio, fim, null, ct))
                throw new ConflitoException("O veterinário já possui uma consulta nesse horário.");

            var nova = new Consulta
            {
                AnimalId = animal.Id,
                VeterinarioId = veterinario.Id,
                ServicoId = servico.Id,
                DataHora = inicio,
                DataHoraFim = fim,
                Status = StatusConsulta.Agendada,
            };
            consultas.Adicionar(nova);
            await consultas.SalvarAsync(ct);
            return nova;
        }, ct);

        await NotificarAsync(consulta, animal.TutorId, animal.Nome, veterinario.Nome, servico.Nome, ct);

        return await consultas.ObterDtoAsync(consulta.Id, ct)
               ?? new ConsultaDto(consulta.Id, inicio, fim, consulta.Status, null, animal.Id, animal.Nome,
                   animal.TutorId, animal.TutorNome, veterinario.Id, veterinario.Nome, servico.Id, servico.Nome);
    }

    public async Task<PaginaResultado<ConsultaDto>> ListarAsync(
        FiltroConsultas filtro, PaginaQuery pagina, CancellationToken ct = default)
    {
        if (usuarioAtual.EstaNoPerfil(Perfis.Veterinario))
            filtro.VeterinarioId = (await VeterinarioLogadoAsync(ct)).Id;

        return await consultas.ListarAsync(filtro, pagina, ct);
    }

    public async Task<ConsultaDto> ObterAsync(Guid id, CancellationToken ct = default)
    {
        var consulta = await consultas.ObterDtoAsync(id, ct) ?? throw NaoEncontradoException.Para("Consulta", id);

        if (usuarioAtual.EstaNoPerfil(Perfis.Veterinario) &&
            consulta.VeterinarioId != (await VeterinarioLogadoAsync(ct)).Id)
            throw new AcessoNegadoException("Veterinários só podem ver as próprias consultas.");

        return consulta;
    }

    public async Task<IReadOnlyList<HorarioDisponivelDto>> HorariosDisponiveisAsync(
        Guid veterinarioId, DateOnly data, Guid servicoId, CancellationToken ct = default)
    {
        var veterinario = await veterinarios.BuscarAsync(veterinarioId, ct)
                          ?? throw NaoEncontradoException.Para("Veterinário", veterinarioId);
        var servico = await servicos.BuscarAsync(servicoId, ct) ?? throw NaoEncontradoException.Para("Serviço", servicoId);
        if (!veterinario.Ativo || !servico.Ativo) return [];

        var cfg = await configuracao.ObterAsync(ct);
        var ocupados = await consultas.HorariosOcupadosAsync(veterinarioId, data, ct);

        return CalcularHorariosLivres(data, cfg.HorarioAbertura, cfg.HorarioFechamento,
            servico.DuracaoMinutos, ocupados, relogio.AgoraLocal);
    }

    public async Task<PaginaResultado<ConsultaDto>> ListarDoTutorLogadoAsync(PaginaQuery pagina, CancellationToken ct = default)
    {
        var tutor = await tutores.BuscarPorUsuarioAsync(usuarioAtual.Id, ct)
                    ?? throw new NaoEncontradoException("Seu usuário ainda não está vinculado a um cadastro de tutor.");
        return await consultas.ListarAsync(new FiltroConsultas { TutorId = tutor.Id }, pagina, ct);
    }

    public async Task<ConsultaDto> CancelarAsync(Guid id, string motivo, CancellationToken ct = default)
    {
        var consulta = await consultas.ObterAsync(id, ct) ?? throw NaoEncontradoException.Para("Consulta", id);
        if (consulta.Status != StatusConsulta.Agendada)
            throw new RegraNegocioException($"Só é possível cancelar consultas agendadas (status atual: {consulta.Status}).");

        consulta.Status = StatusConsulta.Cancelada;
        consulta.MotivoCancelamento = motivo.Trim();
        await consultas.SalvarAsync(ct);
        return (await consultas.ObterDtoAsync(id, ct))!;
    }

    public async Task MarcarRealizadaAsync(Guid id, CancellationToken ct = default)
    {
        var consulta = await consultas.ObterAsync(id, ct) ?? throw NaoEncontradoException.Para("Consulta", id);
        if (consulta.Status == StatusConsulta.Realizada) return;
        if (consulta.Status != StatusConsulta.Agendada)
            throw new RegraNegocioException($"Só consultas agendadas podem ser realizadas (status atual: {consulta.Status}).");

        consulta.Status = StatusConsulta.Realizada;
        await consultas.SalvarAsync(ct);
    }

    // ---------- Regras puras (testadas diretamente) ----------

    /// <summary>A consulta inteira (início + duração) precisa caber no expediente do mesmo dia.</summary>
    internal static bool DentroDoExpediente(DateTime inicio, DateTime fim, TimeOnly abertura, TimeOnly fechamento) =>
        inicio >= inicio.Date.Add(abertura.ToTimeSpan()) &&
        fim <= inicio.Date.Add(fechamento.ToTimeSpan());

    /// <summary>
    /// Gera os horários do expediente com passo igual à duração do serviço e remove os que se
    /// sobrepõem a consultas agendadas ou que já passaram.
    /// </summary>
    internal static IReadOnlyList<HorarioDisponivelDto> CalcularHorariosLivres(
        DateOnly data, TimeOnly abertura, TimeOnly fechamento, int duracaoMinutos,
        IReadOnlyList<(DateTime Inicio, DateTime Fim)> ocupados, DateTime agora)
    {
        var livres = new List<HorarioDisponivelDto>();
        var fimExpediente = data.ToDateTime(fechamento);
        var passo = TimeSpan.FromMinutes(duracaoMinutos);

        for (var inicio = data.ToDateTime(abertura); inicio + passo <= fimExpediente; inicio += passo)
        {
            var fim = inicio + passo;
            if (inicio <= agora) continue;
            if (ocupados.Any(o => o.Inicio < fim && o.Fim > inicio)) continue;
            livres.Add(new HorarioDisponivelDto(inicio, fim));
        }

        return livres;
    }

    private async Task<Cadastros.DTOs.VeterinarioDto> VeterinarioLogadoAsync(CancellationToken ct) =>
        await veterinarios.BuscarPorUsuarioAsync(usuarioAtual.Id, ct)
        ?? throw new AcessoNegadoException("Seu usuário não está vinculado a um cadastro de veterinário.");

    /// <summary>A falha no envio não desfaz o agendamento: só registra no log.</summary>
    private async Task NotificarAsync(Consulta c, Guid tutorId, string animal, string veterinario, string servico, CancellationToken ct)
    {
        try
        {
            var tutor = await tutores.ObterAsync(tutorId, ct);
            await notificacoes.EnviarConfirmacaoConsultaAsync(new ConfirmacaoConsultaDto(
                c.Id, tutor.Id, tutor.Email, tutor.AceitaEmails, tutor.Nome, animal, veterinario, servico, c.DataHora), ct);
        }
        catch (Exception ex)
        {
            log.LogWarning(ex, "Falha ao enviar a confirmação da consulta {ConsultaId}.", c.Id);
        }
    }
}
