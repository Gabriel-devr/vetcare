using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using VetCare.Shared.Erros;

namespace VetCare.Api.Infra;

/// <summary>
/// Converte exceções em respostas ProblemDetails padronizadas (RFC 7807).
/// Regras de negócio → 400, não encontrado → 404, conflito → 409, etc.
/// Erros inesperados → 500 sem detalhes internos (só no log).
/// </summary>
public sealed class TratadorDeErros(IProblemDetailsService problemDetails, ILogger<TratadorDeErros> log) : IExceptionHandler
{
    /// <summary>Mensagens amigáveis para as restrições do banco.</summary>
    private static readonly Dictionary<string, string> MensagensRestricoes = new()
    {
        ["UX_Consultas_Veterinario_Horario"] = "O veterinário já possui uma consulta nesse horário.",
        ["IX_Tutores_Cpf"] = "Já existe um tutor cadastrado com este CPF.",
        ["IX_Veterinarios_Crmv"] = "Já existe um veterinário com este CRMV.",
        ["IX_Servicos_Nome"] = "Já existe um serviço com este nome.",
        ["UX_Pagamentos_Consulta_Confirmado"] = "Esta consulta já possui um pagamento confirmado. Para cobrar de novo, estorne o anterior.",
        ["UX_Atendimentos_Consulta"] = "Esta consulta já possui atendimento registrado. Para corrigir, adicione um adendo.",
    };

    public async ValueTask<bool> TryHandleAsync(HttpContext http, Exception ex, CancellationToken ct)
    {
        var (status, titulo, detalhe) = Classificar(ex);

        if (status >= 500) log.LogError(ex, "Erro não tratado em {Metodo} {Caminho}", http.Request.Method, http.Request.Path);
        else log.LogInformation("{Status} em {Metodo} {Caminho}: {Mensagem}", status, http.Request.Method, http.Request.Path, detalhe);

        http.Response.StatusCode = status;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = http,
            Exception = ex,
            ProblemDetails = new ProblemDetails { Status = status, Title = titulo, Detail = detalhe },
        });
    }

    private static (int Status, string Titulo, string Detalhe) Classificar(Exception ex) => ex switch
    {
        RegraNegocioException e => (400, "Regra de negócio violada", e.Message),
        NaoAutorizadoException e => (401, "Não autorizado", e.Message),
        AcessoNegadoException e => (403, "Acesso negado", e.Message),
        NaoEncontradoException e => (404, "Não encontrado", e.Message),
        ConflitoException e => (409, "Conflito", e.Message),

        DbUpdateConcurrencyException => (409, "Conflito",
            "O registro foi alterado por outra pessoa. Recarregue os dados e tente novamente."),

        DbUpdateException { InnerException: PostgresException pg } => pg.SqlState switch
        {
            PostgresErrorCodes.UniqueViolation => (409, "Conflito",
                MensagensRestricoes.GetValueOrDefault(pg.ConstraintName ?? "", "Registro duplicado.")),
            PostgresErrorCodes.ForeignKeyViolation => (409, "Conflito",
                "O registro está em uso por outros dados (ex.: animal com consultas) ou referencia um registro inexistente."),
            PostgresErrorCodes.SerializationFailure => (409, "Conflito",
                "Outro agendamento foi feito ao mesmo tempo. Tente novamente."),
            _ => (500, "Erro interno", "Ocorreu um erro inesperado ao salvar os dados."),
        },
        PostgresException { SqlState: PostgresErrorCodes.SerializationFailure } => (409, "Conflito",
            "Outro agendamento foi feito ao mesmo tempo. Tente novamente."),

        BadHttpRequestException e => (400, "Requisição inválida", e.Message),
        _ => (500, "Erro interno", "Ocorreu um erro inesperado. Tente novamente mais tarde."),
    };
}
