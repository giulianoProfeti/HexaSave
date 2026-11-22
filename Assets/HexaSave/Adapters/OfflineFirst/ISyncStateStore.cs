using System.Threading.Tasks;
using HexaSave.Domain.Shared;

namespace HexaSave.Adapters.OfflineFirst
{
    /// <summary>
    /// O que o modo offline-first precisa lembrar entre uma execução e outra do jogo.
    /// É uma porta INTERNA deste componente (e não da Application): só o offline-first a usa.
    /// </summary>
    /// <remarks>
    /// A fila de pendências guarda, por jogador, a versão da nuvem em que o progresso local se
    /// apoiou (0 = a nuvem ainda não tinha nada). O progresso em si fica no repositório local:
    /// a fila só diz SE há algo a enviar e permite descobrir se a nuvem mudou desde então.
    /// Falhas de disco são lançadas como PersistenceUnavailableException.
    /// </remarks>
    public interface ISyncStateStore
    {
        /// <returns>A versão-base da pendência do jogador, ou null se não há pendência.</returns>
        Task<int?> GetPendingBaseAsync(PlayerId playerId);

        Task SetPendingBaseAsync(PlayerId playerId, int baseVersion);

        Task ClearPendingAsync(PlayerId playerId);

        /// <returns>O último jogador que entrou com conexão, ou null se isso nunca aconteceu.</returns>
        Task<PlayerId?> GetLastPlayerAsync();

        Task SetLastPlayerAsync(PlayerId playerId);
    }
}
