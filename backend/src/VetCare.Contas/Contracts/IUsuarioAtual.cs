namespace VetCare.Contas.Contracts;

/// <summary>Dados do usuário logado (lidos do token JWT). Usado por todos os módulos.</summary>
public interface IUsuarioAtual
{
    bool Autenticado { get; }

    /// <summary>Id do usuário logado. Lança exceção se não houver usuário autenticado.</summary>
    Guid Id { get; }

    bool EstaNoPerfil(string perfil);
}
