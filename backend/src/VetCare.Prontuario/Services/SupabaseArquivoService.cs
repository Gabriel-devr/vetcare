using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VetCare.Prontuario.Contracts;
using VetCare.Shared.Erros;

namespace VetCare.Prontuario.Services;

/// <summary>
/// Configuração do Supabase Storage. A <c>ServiceKey</c> é segredo: nunca vai para o repositório
/// (User Secrets em desenvolvimento, variável de ambiente <c>Storage__ServiceKey</c> em produção).
/// </summary>
public sealed class StorageOptions
{
    public string Url { get; set; } = string.Empty;
    public string ServiceKey { get; set; } = string.Empty;
    public string Bucket { get; set; } = "prontuario-anexos";

    public bool Configurado => !string.IsNullOrWhiteSpace(Url) && !string.IsNullOrWhiteSpace(ServiceKey);
}

/// <summary>Cliente da API REST do Supabase Storage (bucket privado, URL assinada de curta duração).</summary>
internal sealed class SupabaseArquivoService(
    HttpClient http,
    IOptions<StorageOptions> opcoes,
    ILogger<SupabaseArquivoService> log) : IArquivoService
{
    private StorageOptions Cfg => opcoes.Value;

    public async Task EnviarAsync(string caminho, Stream conteudo, string tipoConteudo, CancellationToken ct = default)
    {
        GarantirConfigurado();
        using var req = Requisicao(HttpMethod.Post, $"object/{Cfg.Bucket}/{caminho}");
        req.Headers.Add("x-upsert", "false");
        req.Content = new StreamContent(conteudo);
        req.Content.Headers.ContentType = new MediaTypeHeaderValue(tipoConteudo);

        using var resp = await http.SendAsync(req, ct);
        if (!resp.IsSuccessStatusCode)
        {
            log.LogError("Supabase Storage recusou o upload ({Status}).", (int)resp.StatusCode);
            throw new InvalidOperationException("Não foi possível armazenar o arquivo.");
        }
    }

    public async Task<string> GerarUrlAssinadaAsync(string caminho, TimeSpan validade, CancellationToken ct = default)
    {
        GarantirConfigurado();
        using var req = Requisicao(HttpMethod.Post, $"object/sign/{Cfg.Bucket}/{caminho}");
        req.Content = JsonContent.Create(new { expiresIn = (int)validade.TotalSeconds });

        using var resp = await http.SendAsync(req, ct);
        if (!resp.IsSuccessStatusCode)
        {
            log.LogError("Supabase Storage recusou a URL assinada ({Status}).", (int)resp.StatusCode);
            throw new InvalidOperationException("Não foi possível gerar o link do arquivo.");
        }

        var corpo = await resp.Content.ReadFromJsonAsync<RespostaAssinada>(ct)
                    ?? throw new InvalidOperationException("Resposta inválida do armazenamento.");
        return $"{BaseApi}{corpo.SignedURL}";
    }

    private string BaseApi => $"{Cfg.Url.TrimEnd('/')}/storage/v1";

    private HttpRequestMessage Requisicao(HttpMethod metodo, string rota)
    {
        var req = new HttpRequestMessage(metodo, $"{BaseApi}/{rota}");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Cfg.ServiceKey);
        req.Headers.Add("apikey", Cfg.ServiceKey);
        return req;
    }

    private void GarantirConfigurado()
    {
        if (!Cfg.Configurado)
            throw new RegraNegocioException("O armazenamento de arquivos não está configurado neste ambiente.");
    }

    private sealed record RespostaAssinada(string SignedURL);
}
