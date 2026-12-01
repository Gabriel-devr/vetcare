using VetCare.Notificacoes.DTOs;
using VetCare.Shared.Paginacao;

namespace VetCare.Notificacoes.Contracts;

/// <summary>Consulta ao histórico de e-mails enviados (para o administrador acompanhar falhas).</summary>
public interface INotificacaoHistorico
{
    Task<PaginaResultado<NotificacaoDto>> ListarAsync(FiltroNotificacoes filtro, PaginaQuery pagina, CancellationToken ct = default);
}
