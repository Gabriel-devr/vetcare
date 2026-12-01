using VetCare.Agenda.Contracts;
using VetCare.Agenda.Entities;
using VetCare.Cadastros.Contracts;
using VetCare.Contas.Contracts;
using VetCare.Prontuario.Contracts;
using VetCare.Prontuario.DTOs;
using VetCare.Prontuario.Entities;
using VetCare.Prontuario.Repositories;
using VetCare.Shared.Erros;
using VetCare.Shared.Paginacao;
using VetCare.Shared.Tempo;

namespace VetCare.Prontuario.Services;

/// <summary>
/// Regras do prontuário: registro sem edição (correção vira adendo), só o veterinário da consulta registra,
/// e o tutor só enxerga os próprios animais.
/// </summary>
internal sealed class ProntuarioService(
    IProntuarioRepository repo,
    IAgendaService agenda,
    IAnimalService animais,
    ITutorService tutores,
    IVeterinarioService veterinarios,
    IArquivoService arquivos,
    IUsuarioAtual usuarioAtual,
    IRelogioClinica relogio) : IProntuarioService
{
    public const long TamanhoMaximoAnexo = 10 * 1024 * 1024;
    private static readonly TimeSpan ValidadeUrlAnexo = TimeSpan.FromMinutes(5);

    // ---------- REQ 10 / 11 — atendimento, prescrições, adendos, histórico ----------

    public async Task<AtendimentoDto> RegistrarAtendimentoAsync(RegistrarAtendimentoDto dto, CancellationToken ct = default)
    {
        var vet = await VeterinarioLogadoAsync(ct);
        var consulta = await agenda.ObterAsync(dto.ConsultaId, ct);

        if (consulta.VeterinarioId != vet.Id)
            throw new AcessoNegadoException("Só o veterinário da consulta pode registrar o atendimento.");
        if (consulta.Status == StatusConsulta.Cancelada)
            throw new RegraNegocioException("Consulta cancelada não pode ter atendimento registrado.");
        if (consulta.DataHora.Date > relogio.AgoraLocal.Date)
            throw new RegraNegocioException("Não é possível registrar o atendimento de uma consulta em data futura.");
        if (await repo.ExisteParaConsultaAsync(consulta.Id, ct))
            throw new ConflitoException("Esta consulta já possui atendimento registrado. Para corrigir, adicione um adendo.");

        var atendimento = new Atendimento
        {
            ConsultaId = consulta.Id,
            AnimalId = consulta.AnimalId,
            VeterinarioId = vet.Id,
            DataAtendimento = relogio.AgoraLocal,
            Queixa = dto.Queixa.Trim(),
            Diagnostico = dto.Diagnostico.Trim(),
            Procedimentos = Limpar(dto.Procedimentos),
            Observacoes = Limpar(dto.Observacoes),
            Peso = dto.Peso,
            Temperatura = dto.Temperatura,
            Prescricoes = (dto.Prescricoes ?? []).Select(p => new Prescricao
            {
                Medicamento = p.Medicamento.Trim(),
                Dose = p.Dose.Trim(),
                Frequencia = p.Frequencia.Trim(),
                Duracao = p.Duracao.Trim(),
            }).ToList(),
        };

        // Atendimento e mudança de status da consulta para "Realizada" valem juntos ou não valem.
        await repo.EmTransacaoAsync(async () =>
        {
            repo.Adicionar(atendimento);
            await repo.SalvarAsync(ct);
            await agenda.MarcarRealizadaAsync(consulta.Id, ct);
            return atendimento.Id;
        }, ct);

        return (await repo.ObterDtoAsync(atendimento.Id, ct))!;
    }

    public async Task<AtendimentoDto> ObterAtendimentoAsync(Guid id, CancellationToken ct = default)
    {
        var atendimento = await repo.ObterDtoAsync(id, ct) ?? throw NaoEncontradoException.Para("Atendimento", id);
        await GarantirAcessoAoAnimalAsync(atendimento.AnimalId, ct);
        return atendimento;
    }

    public async Task<AtendimentoDto> ObterAtendimentoPorConsultaAsync(Guid consultaId, CancellationToken ct = default)
    {
        var atendimento = await repo.ObterDtoPorConsultaAsync(consultaId, ct)
                          ?? throw new NaoEncontradoException("Esta consulta ainda não possui atendimento registrado.");
        await GarantirAcessoAoAnimalAsync(atendimento.AnimalId, ct);
        return atendimento;
    }

    public async Task<AtendimentoDto> AdicionarAdendoAsync(Guid atendimentoId, string texto, CancellationToken ct = default)
    {
        var vet = await VeterinarioLogadoAsync(ct);
        var atendimento = await repo.ObterAsync(atendimentoId, ct) ?? throw NaoEncontradoException.Para("Atendimento", atendimentoId);
        if (atendimento.VeterinarioId != vet.Id)
            throw new AcessoNegadoException("Só o veterinário do atendimento pode adicionar adendos.");

        repo.Adicionar(new Adendo
        {
            AtendimentoId = atendimento.Id,
            Texto = texto.Trim(),
            UsuarioId = usuarioAtual.Id,
            AutorNome = vet.Nome,
        });
        await repo.SalvarAsync(ct);
        return (await repo.ObterDtoAsync(atendimentoId, ct))!;
    }

    public async Task<PaginaResultado<HistoricoItemDto>> HistoricoDoAnimalAsync(Guid animalId, PaginaQuery pagina, CancellationToken ct = default)
    {
        await GarantirAcessoAoAnimalAsync(animalId, ct);
        return await repo.HistoricoAsync(animalId, pagina, ct);
    }

    // ---------- REQ 12 — vacinas ----------

    public async Task<VacinaDto> RegistrarVacinaAsync(RegistrarVacinaDto dto, CancellationToken ct = default)
    {
        var vet = await VeterinarioLogadoAsync(ct);
        var animal = await animais.BuscarAsync(dto.AnimalId, ct) ?? throw new RegraNegocioException("Animal informado não existe.");

        var hoje = DateOnly.FromDateTime(relogio.AgoraLocal);
        if (dto.DataAplicacao > hoje)
            throw new RegraNegocioException("A data de aplicação não pode estar no futuro.");
        if (dto.ProximaDose is { } proxima && proxima <= dto.DataAplicacao)
            throw new RegraNegocioException("A próxima dose deve ser posterior à data de aplicação.");

        var vacina = new Vacina
        {
            AnimalId = animal.Id,
            VeterinarioId = vet.Id,
            Tipo = dto.Tipo.Trim(),
            Lote = Limpar(dto.Lote),
            DataAplicacao = dto.DataAplicacao,
            ProximaDose = dto.ProximaDose,
        };
        repo.Adicionar(vacina);
        await repo.SalvarAsync(ct);

        var carteira = await CarteiraDoAnimalAsync(animal.Id, ct);
        return carteira.First(v => v.Id == vacina.Id);
    }

    public async Task<IReadOnlyList<VacinaDto>> CarteiraDoAnimalAsync(Guid animalId, CancellationToken ct = default)
    {
        await GarantirAcessoAoAnimalAsync(animalId, ct);
        var vacinas = await repo.VacinasDoAnimalAsync(animalId, ct);
        var hoje = DateOnly.FromDateTime(relogio.AgoraLocal);

        return vacinas.Select(v => new VacinaDto(
            v.Id, v.AnimalId, v.Animal.Nome, v.VeterinarioId, v.Veterinario.Usuario.Nome,
            v.Tipo, v.Lote, v.DataAplicacao, v.ProximaDose,
            CalcularSituacao(v, vacinas, hoje))).ToList();
    }

    // ---------- REQ 13 — anexos (exames e imagens) ----------

    public async Task<AnexoDto> EnviarAnexoAsync(
        Guid atendimentoId, string nomeArquivo, string tipoConteudo, long tamanho, Stream conteudo, CancellationToken ct = default)
    {
        var vet = await VeterinarioLogadoAsync(ct);
        var atendimento = await repo.ObterAsync(atendimentoId, ct) ?? throw NaoEncontradoException.Para("Atendimento", atendimentoId);
        if (atendimento.VeterinarioId != vet.Id)
            throw new AcessoNegadoException("Só o veterinário do atendimento pode anexar arquivos.");

        if (tamanho <= 0) throw new RegraNegocioException("Arquivo vazio.");
        if (tamanho > TamanhoMaximoAnexo) throw new RegraNegocioException("O arquivo excede o limite de 10 MB.");

        var extensao = ExtensaoPermitida(tipoConteudo)
                       ?? throw new RegraNegocioException("Tipo de arquivo não permitido. Envie PDF, JPEG ou PNG.");
        if (!AssinaturaValida(tipoConteudo, await LerCabecalhoAsync(conteudo, ct)))
            throw new RegraNegocioException("O conteúdo do arquivo não corresponde ao tipo informado.");

        // O caminho é gerado pelo sistema: o nome enviado pelo usuário nunca entra nele.
        var caminho = $"{atendimento.AnimalId}/{atendimento.Id}/{Guid.NewGuid():N}{extensao}";
        await arquivos.EnviarAsync(caminho, conteudo, tipoConteudo, ct);

        var anexo = new Anexo
        {
            AtendimentoId = atendimento.Id,
            NomeArquivo = NomeSeguro(nomeArquivo, extensao),
            TipoConteudo = tipoConteudo,
            TamanhoBytes = tamanho,
            CaminhoStorage = caminho,
            EnviadoPorUsuarioId = usuarioAtual.Id,
        };
        repo.Adicionar(anexo);
        await repo.SalvarAsync(ct);

        return new AnexoDto(anexo.Id, anexo.AtendimentoId, anexo.NomeArquivo, anexo.TipoConteudo, anexo.TamanhoBytes, anexo.CriadoEm);
    }

    public async Task<UrlAnexoDto> UrlDoAnexoAsync(Guid atendimentoId, Guid anexoId, CancellationToken ct = default)
    {
        var atendimento = await repo.ObterDtoAsync(atendimentoId, ct) ?? throw NaoEncontradoException.Para("Atendimento", atendimentoId);
        await GarantirAcessoAoAnimalAsync(atendimento.AnimalId, ct);

        var anexo = await repo.ObterAnexoAsync(atendimentoId, anexoId, ct) ?? throw NaoEncontradoException.Para("Anexo", anexoId);
        var url = await arquivos.GerarUrlAssinadaAsync(anexo.CaminhoStorage, ValidadeUrlAnexo, ct);
        return new UrlAnexoDto(url, relogio.AgoraUtc.Add(ValidadeUrlAnexo));
    }

    // ---------- Regras puras (testadas diretamente) ----------

    /// <summary>
    /// Só a dose mais recente de cada tipo conta: se o animal já tomou uma dose mais nova do mesmo tipo,
    /// a anterior não aparece como atrasada.
    /// </summary>
    internal static SituacaoVacina CalcularSituacao(Vacina vacina, IReadOnlyCollection<Vacina> carteira, DateOnly hoje)
    {
        if (vacina.ProximaDose is not { } proxima) return SituacaoVacina.SemProximaDose;

        var substituida = carteira.Any(o => o.Id != vacina.Id && o.Tipo == vacina.Tipo && o.DataAplicacao > vacina.DataAplicacao);
        if (substituida) return SituacaoVacina.EmDia;

        return proxima < hoje ? SituacaoVacina.Atrasada : SituacaoVacina.EmDia;
    }

    internal static string? ExtensaoPermitida(string tipoConteudo) => tipoConteudo.ToLowerInvariant() switch
    {
        "application/pdf" => ".pdf",
        "image/jpeg" => ".jpg",
        "image/png" => ".png",
        _ => null,
    };

    internal static bool AssinaturaValida(string tipoConteudo, byte[] cabecalho) => tipoConteudo.ToLowerInvariant() switch
    {
        "application/pdf" => cabecalho.AsSpan().StartsWith("%PDF"u8),
        "image/jpeg" => cabecalho.AsSpan().StartsWith(new byte[] { 0xFF, 0xD8, 0xFF }),
        "image/png" => cabecalho.AsSpan().StartsWith(new byte[] { 0x89, 0x50, 0x4E, 0x47 }),
        _ => false,
    };

    internal static string NomeSeguro(string nome, string extensao)
    {
        var apenasNome = Path.GetFileName(nome.Replace('\\', '/'));
        var limpo = new string(apenasNome.Where(c => !char.IsControl(c)).ToArray()).Trim();
        if (string.IsNullOrWhiteSpace(limpo)) limpo = "anexo" + extensao;
        return limpo.Length <= 200 ? limpo : limpo[..200];
    }

    // ---------- Apoio ----------

    private static async Task<byte[]> LerCabecalhoAsync(Stream conteudo, CancellationToken ct)
    {
        var buffer = new byte[8];
        var lidos = await conteudo.ReadAsync(buffer, ct);
        if (conteudo.CanSeek) conteudo.Position = 0;
        else throw new InvalidOperationException("O fluxo do arquivo precisa permitir reposicionamento.");
        return buffer[..lidos];
    }

    private static string? Limpar(string? texto) => string.IsNullOrWhiteSpace(texto) ? null : texto.Trim();

    private async Task<Cadastros.DTOs.VeterinarioDto> VeterinarioLogadoAsync(CancellationToken ct) =>
        await veterinarios.BuscarPorUsuarioAsync(usuarioAtual.Id, ct)
        ?? throw new AcessoNegadoException("Seu usuário não está vinculado a um cadastro de veterinário.");

    /// <summary>Tutor só acessa animais que são dele. Equipe (Admin/Veterinário) acessa todos.</summary>
    private async Task GarantirAcessoAoAnimalAsync(Guid animalId, CancellationToken ct)
    {
        var animal = await animais.BuscarAsync(animalId, ct) ?? throw NaoEncontradoException.Para("Animal", animalId);

        if (!usuarioAtual.EstaNoPerfil(Perfis.Tutor)) return;

        var tutor = await tutores.BuscarPorUsuarioAsync(usuarioAtual.Id, ct);
        if (tutor is null || tutor.Id != animal.TutorId)
            throw new AcessoNegadoException("Você só pode ver os dados dos seus próprios animais.");
    }
}
