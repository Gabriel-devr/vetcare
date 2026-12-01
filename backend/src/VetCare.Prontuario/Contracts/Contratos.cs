using VetCare.Prontuario.DTOs;
using VetCare.Shared.Paginacao;

namespace VetCare.Prontuario.Contracts;

/// <summary>
/// REQ 10 (atendimento e prescrições), REQ 11 (histórico e adendos), REQ 12 (vacinas) e REQ 13 (anexos).
/// Registros clínicos não são editados: correção vira adendo.
/// </summary>
public interface IProntuarioService
{
    Task<AtendimentoDto> RegistrarAtendimentoAsync(RegistrarAtendimentoDto dto, CancellationToken ct = default);
    Task<AtendimentoDto> ObterAtendimentoAsync(Guid id, CancellationToken ct = default);
    Task<AtendimentoDto> ObterAtendimentoPorConsultaAsync(Guid consultaId, CancellationToken ct = default);
    Task<AtendimentoDto> AdicionarAdendoAsync(Guid atendimentoId, string texto, CancellationToken ct = default);
    Task<PaginaResultado<HistoricoItemDto>> HistoricoDoAnimalAsync(Guid animalId, PaginaQuery pagina, CancellationToken ct = default);

    Task<VacinaDto> RegistrarVacinaAsync(RegistrarVacinaDto dto, CancellationToken ct = default);
    Task<IReadOnlyList<VacinaDto>> CarteiraDoAnimalAsync(Guid animalId, CancellationToken ct = default);

    Task<AnexoDto> EnviarAnexoAsync(Guid atendimentoId, string nomeArquivo, string tipoConteudo, long tamanho, Stream conteudo, CancellationToken ct = default);
    Task<UrlAnexoDto> UrlDoAnexoAsync(Guid atendimentoId, Guid anexoId, CancellationToken ct = default);
}

/// <summary>Armazenamento de arquivos (Supabase Storage, bucket privado). O arquivo nunca é público: o acesso é por URL assinada de curta duração.</summary>
public interface IArquivoService
{
    Task EnviarAsync(string caminho, Stream conteudo, string tipoConteudo, CancellationToken ct = default);
    Task<string> GerarUrlAssinadaAsync(string caminho, TimeSpan validade, CancellationToken ct = default);
}

/// <summary>Lembretes de próxima dose de vacina (chamado pelo BackgroundService diário).</summary>
public interface ILembreteVacinaProcessador
{
    /// <summary>Envia os lembretes pendentes e devolve quantos foram enviados.</summary>
    Task<int> ProcessarAsync(CancellationToken ct = default);
}
