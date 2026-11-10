namespace VetCare.Shared.Erros;

/// <summary>
/// Exceções de domínio. O middleware de erros da API converte cada uma em um ProblemDetails
/// com o status HTTP correspondente.
/// </summary>
public abstract class DominioException(string mensagem) : Exception(mensagem);

/// <summary>Regra de negócio violada → 400 Bad Request.</summary>
public class RegraNegocioException(string mensagem) : DominioException(mensagem);

/// <summary>Recurso inexistente → 404 Not Found.</summary>
public class NaoEncontradoException(string mensagem) : DominioException(mensagem)
{
    public static NaoEncontradoException Para(string recurso, Guid id) =>
        new($"{recurso} '{id}' não encontrado(a).");
}

/// <summary>Conflito com o estado atual (duplicidade, horário ocupado) → 409 Conflict.</summary>
public class ConflitoException(string mensagem) : DominioException(mensagem);

/// <summary>Usuário autenticado sem acesso ao recurso → 403 Forbidden.</summary>
public class AcessoNegadoException(string mensagem = "Você não tem permissão para acessar este recurso.")
    : DominioException(mensagem);

/// <summary>Credenciais inválidas → 401 Unauthorized.</summary>
public class NaoAutorizadoException(string mensagem = "E-mail ou senha inválidos.") : DominioException(mensagem);
