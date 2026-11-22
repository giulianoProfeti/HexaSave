using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using HexaSave.Domain.Shared;

namespace HexaSave.Adapters.OfflineFirst
{
    /// <summary>Estado da sincronização em memória, para os testes.</summary>
    public sealed class InMemorySyncStateStore : ISyncStateStore
    {
        private readonly Dictionary<PlayerId, int> _pendingBases = new Dictionary<PlayerId, int>();
        private PlayerId? _lastPlayer;

        public Task<int?> GetPendingBaseAsync(PlayerId playerId)
        {
            return Task.FromResult(_pendingBases.TryGetValue(playerId, out var baseVersion) ? baseVersion : (int?)null);
        }

        public Task SetPendingBaseAsync(PlayerId playerId, int baseVersion)
        {
            if (baseVersion < 0)
                throw new ArgumentOutOfRangeException(nameof(baseVersion), "A versão-base não pode ser negativa.");

            _pendingBases[playerId] = baseVersion;
            return Task.CompletedTask;
        }

        public Task ClearPendingAsync(PlayerId playerId)
        {
            _pendingBases.Remove(playerId);
            return Task.CompletedTask;
        }

        public Task<PlayerId?> GetLastPlayerAsync() => Task.FromResult(_lastPlayer);

        public Task SetLastPlayerAsync(PlayerId playerId)
        {
            _lastPlayer = playerId;
            return Task.CompletedTask;
        }
    }
}
