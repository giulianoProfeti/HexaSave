using System;
using System.Threading;
using System.Threading.Tasks;
using HexaSave.Application.Errors;
using HexaSave.Application.Ports;
using HexaSave.Domain.Progress;
using HexaSave.Domain.Shared;

namespace HexaSave.Adapters.OfflineFirst
{
    /// <summary>
    /// Decorator offline-first do port ISaveRepository: grava SEMPRE no aparelho primeiro,
    /// registra a pendência e tenta enviar à nuvem. Sem conexão, a pendência espera na fila.
    /// Serve para qualquer par de repositórios (Local + UGS hoje; Local + API própria na Sprint 3).
    /// </summary>
    /// <remarks>
    /// Invariante: SEM pendência, a cópia do aparelho é igual à da nuvem (ou mais antiga, se outro
    /// aparelho gravou depois). COM pendência, a cópia do aparelho é a mais nova deste aparelho, e
    /// a versão-base diz em qual versão da nuvem ela se apoiou.
    /// </remarks>
    public sealed class OfflineFirstSaveRepository : ISaveRepository
    {
        private readonly ISaveRepository _local;
        private readonly ISaveRepository _remote;
        private readonly IAuthService _remoteAuth;
        private readonly ISyncStateStore _state;
        private readonly Action<string> _log;

        // Uma operação por vez: carga, gravação e sincronização nunca se intercalam nos awaits.
        private readonly SemaphoreSlim _gate = new SemaphoreSlim(1, 1);

        /// <param name="remoteAuth">O login do provedor REMOTO (e não o decorator offline):
        /// diz se a nuvem está acessível para o jogador.</param>
        /// <param name="log">Para onde vão as mensagens de diagnóstico (opcional).</param>
        public OfflineFirstSaveRepository(ISaveRepository local, ISaveRepository remote, IAuthService remoteAuth,
                                          ISyncStateStore state, Action<string> log = null)
        {
            _local = local ?? throw new ArgumentNullException(nameof(local));
            _remote = remote ?? throw new ArgumentNullException(nameof(remote));
            _remoteAuth = remoteAuth ?? throw new ArgumentNullException(nameof(remoteAuth));
            _state = state ?? throw new ArgumentNullException(nameof(state));
            _log = log ?? (_ => { });
        }

        public async Task<PlayerProgress> LoadAsync(PlayerId playerId)
        {
            await _gate.WaitAsync();
            try
            {
                var local = await _local.LoadAsync(playerId);
                var (progress, _) = await ReconcileAsync(playerId, local);
                return progress;
            }
            finally
            {
                _gate.Release();
            }
        }

        public async Task SaveAsync(PlayerProgress progress)
        {
            if (progress is null)
                throw new ArgumentNullException(nameof(progress));

            await _gate.WaitAsync();
            try
            {
                var playerId = progress.PlayerId;

                // 1. Marca a pendência ANTES de gravar ("write-ahead"): se o jogo fechar entre os
                //    dois passos, sobra uma pendência a mais (inofensiva), nunca uma a menos.
                if (await _state.GetPendingBaseAsync(playerId) is null)
                {
                    var previous = await _local.LoadAsync(playerId);
                    await _state.SetPendingBaseAsync(playerId, previous?.Version.Number ?? 0);
                }

                // 2. Grava no aparelho. A partir daqui, o progresso não se perde mais.
                await _local.SaveAsync(progress);

                // 3. Tenta enviar agora. Sem conexão, fica na fila e o save termina com sucesso.
                await ReconcileAsync(playerId, progress);
            }
            finally
            {
                _gate.Release();
            }
        }

        /// <summary>Tenta enviar a pendência do jogador. Chamado quando a conexão volta.</summary>
        public async Task<SyncResult> SyncAsync(PlayerId playerId)
        {
            await _gate.WaitAsync();
            try
            {
                var local = await _local.LoadAsync(playerId);
                var (_, result) = await ReconcileAsync(playerId, local);
                return result;
            }
            finally
            {
                _gate.Release();
            }
        }

        public async Task<bool> HasPendingAsync(PlayerId playerId)
            => (await _state.GetPendingBaseAsync(playerId)).HasValue;

        /// <summary>Compara aparelho e nuvem e decide o que fazer. Devolve o progresso que o jogo deve usar.</summary>
        private async Task<(PlayerProgress Progress, SyncResult Result)> ReconcileAsync(PlayerId playerId, PlayerProgress local)
        {
            // Sem sessão remota DESTE jogador, a nuvem não pode ser lida nem escrita: o aparelho responde.
            if (_remoteAuth.CurrentPlayer != playerId)
                return (local, SyncResult.Offline);

            PlayerProgress cloud;
            try
            {
                cloud = await _remote.LoadAsync(playerId);
            }
            catch (PersistenceUnavailableException exception)
            {
                _log($"[HexaSave] Nuvem indisponível: usando a cópia do aparelho. ({exception.Message})");
                return (local, SyncResult.Offline);
            }

            var pendingBase = await _state.GetPendingBaseAsync(playerId);

            return pendingBase is null
                ? await ReconcileInSyncAsync(playerId, local, cloud)
                : await ReconcilePendingAsync(playerId, local, cloud, pendingBase.Value);
        }

        // Sem pendência: o aparelho só tem cópias do que já esteve na nuvem.
        private async Task<(PlayerProgress Progress, SyncResult Result)> ReconcileInSyncAsync(
            PlayerId playerId, PlayerProgress local, PlayerProgress cloud)
        {
            if (cloud is null)
            {
                if (local is null)
                    return (null, SyncResult.UpToDate); // jogador novo dos dois lados

                // A nuvem perdeu o progresso (quarentena, exclusão no Dashboard...), mas o aparelho
                // tem a última cópia boa: ela volta para a fila e é reenviada.
                _log($"[HexaSave] A nuvem não tem o progresso de {playerId}: reenviando a cópia do aparelho ({local.Version}).");
                await _state.SetPendingBaseAsync(playerId, 0);
                return await UploadAsync(playerId, local);
            }

            if (local is null || cloud.Version > local.Version)
            {
                // Aparelho novo, ou outro aparelho gravou depois: atualiza a cópia local.
                await _local.SaveAsync(cloud);
                return (cloud, SyncResult.UpToDate);
            }

            if (cloud.Version == local.Version)
                return (local, SyncResult.UpToDate);

            // Aparelho à frente sem pendência registrada (não deveria acontecer). Na dúvida,
            // trata como pendência: um progresso mais novo nunca é descartado.
            await _state.SetPendingBaseAsync(playerId, cloud.Version.Number);
            return await UploadAsync(playerId, local);
        }

        // Com pendência: a cópia do aparelho é a mais nova deste aparelho.
        private async Task<(PlayerProgress Progress, SyncResult Result)> ReconcilePendingAsync(
            PlayerId playerId, PlayerProgress local, PlayerProgress cloud, int pendingBase)
        {
            if (local is null)
            {
                // O jogo fechou entre marcar a pendência e gravar o primeiro save: nada a enviar.
                await _state.ClearPendingAsync(playerId);
                return await ReconcileInSyncAsync(playerId, null, cloud);
            }

            if (cloud != null && IsSameSnapshot(cloud, local))
            {
                // O envio anterior chegou à nuvem, mas a confirmação se perdeu no caminho.
                await _state.ClearPendingAsync(playerId);
                _log($"[HexaSave] A nuvem já tinha o progresso {local.Version} de {playerId}: pendência encerrada.");
                return (local, SyncResult.UpToDate);
            }

            var cloudVersion = cloud?.Version.Number ?? 0;

            if (cloudVersion > pendingBase)
            {
                // Outro aparelho gravou na nuvem depois da base desta pendência. Enviar agora
                // apagaria o progresso dele: os dois ficam guardados até o R15 decidir.
                _log($"[HexaSave] CONFLITO para {playerId}: a nuvem está na {cloud.Version} (aparelho {cloud.DeviceId}), " +
                     $"mas a pendência deste aparelho ({local.Version}) partiu da v{pendingBase}. Nada foi sobrescrito.");
                return (local, SyncResult.Conflict);
            }

            return await UploadAsync(playerId, local);
        }

        private async Task<(PlayerProgress Progress, SyncResult Result)> UploadAsync(PlayerId playerId, PlayerProgress local)
        {
            try
            {
                await _remote.SaveAsync(local);
            }
            catch (PersistenceUnavailableException exception)
            {
                _log($"[HexaSave] Envio adiado: o progresso {local.Version} continua na fila. ({exception.Message})");
                return (local, SyncResult.Offline);
            }

            await _state.ClearPendingAsync(playerId);
            _log($"[HexaSave] Progresso {local.Version} de {playerId} enviado à nuvem.");
            return (local, SyncResult.Uploaded);
        }

        // "Mesmo progresso": mesmos dados, versão, horário e aparelho. A entidade compara por
        // identidade (Etapa 2); aqui precisamos comparar o CONTEÚDO de duas cópias.
        private static bool IsSameSnapshot(PlayerProgress a, PlayerProgress b)
            => a.Version == b.Version && a.Data == b.Data && a.DeviceId == b.DeviceId && a.UpdatedAt == b.UpdatedAt;
    }
}
