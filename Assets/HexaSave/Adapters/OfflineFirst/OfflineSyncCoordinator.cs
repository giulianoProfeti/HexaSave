using System;
using System.Threading.Tasks;

namespace HexaSave.Adapters.OfflineFirst
{
    /// <summary>
    /// Junta as duas metades do offline-first: reabrir a sessão remota e enviar a pendência.
    /// Não sabe QUANDO rodar: quem decide é a composição (na demo, o OfflineSyncWatcher).
    /// </summary>
    public sealed class OfflineSyncCoordinator
    {
        private readonly OfflineFirstAuthService _auth;
        private readonly OfflineFirstSaveRepository _saves;

        public OfflineSyncCoordinator(OfflineFirstAuthService auth, OfflineFirstSaveRepository saves)
        {
            _auth = auth ?? throw new ArgumentNullException(nameof(auth));
            _saves = saves ?? throw new ArgumentNullException(nameof(saves));
        }

        /// <summary>Há algo a fazer? (jogando offline, ou com progresso na fila)</summary>
        public async Task<bool> NeedsSyncAsync()
        {
            var player = _auth.CurrentPlayer;
            if (!player.HasValue)
                return false; // ninguém entrou: não há de quem sincronizar

            return _auth.IsOffline || await _saves.HasPendingAsync(player.Value);
        }

        public async Task<SyncResult> SyncNowAsync()
        {
            var player = _auth.CurrentPlayer;
            if (!player.HasValue || !await _auth.TryReconnectAsync())
                return SyncResult.Offline;

            return await _saves.SyncAsync(player.Value);
        }
    }
}
