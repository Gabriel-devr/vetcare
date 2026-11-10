namespace VetCare.Contas.Services;

/// <summary>Configuração "Jwt" do appsettings / User Secrets.</summary>
public class JwtOptions
{
    public const string Secao = "Jwt";

    public string Emissor { get; set; } = "VetCare";
    public string Audiencia { get; set; } = "VetCare";

    /// <summary>Chave de assinatura (HMAC-SHA256). Mínimo 32 caracteres. Nunca commitar.</summary>
    public string Chave { get; set; } = string.Empty;

    public int ExpiracaoMinutos { get; set; } = 480;
}
