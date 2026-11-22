using System;
using System.Threading;
using System.Threading.Tasks;
using HexaSave.Application.Errors;
using HexaSave.Application.Ports;
using HexaSave.Domain.Shared;

namespace HexaSave.Adapters.OfflineFirst
{
    /// <summary>
    /// Decorator offline-first do port IAuthService: sem conexão, o jogo entra com o ÚLTIMO
    /// jogador que entrou neste aparelho, para poder continuar salvando localmente.
    /// </summary>
    /// <remarks>
    /// Na primeira execução sem rede ainda não existe identidade, e o erro original é relançado.
    /// </remarks>
    public sealed class OfflineFirstAuthService : IAuthService
    {
        private readonly IAuthService _remote;
        private readonly ISyncStateStore _state;
        private readonly Action<string> _log;
        private readonly SemaphoreSlim _gate = new SemaphoreSlim(1, 1);

        private PlayerId? _offlinePlayer;
        private bool _reportedOtherRemotePlayer;

        public OfflineFirstAuthService(IAuthService remote, ISyncStateStore state, Action<string> log = null)
        {
            _remote = remote ?? throw new ArgumentNullException(nameof(remote));
            _state = state ?? throw new ArgumentNullException(nameof(state));
            _log = log ?? (_ => { });
        }

        /// <summary>
        /// O jogador offline vem primeiro: a identidade da partida não muda sozinha no meio do jogo.
        /// </summary>
        public PlayerId? CurrentPlayer => _offlinePlayer ?? _remote.CurrentPlayer;

        public bool IsSignedIn => CurrentPlayer.HasValue;

        /// <summary>true enquanto o jogo roda com o último jogador conhecido, sem sessão remota.</summary>
        public bool IsOffline => _offlinePlayer.HasValue;

        public async Task<PlayerId> SignInAsync()
        {
            await _gate.WaitAsync();
            try
            {
                PlayerId player;
                try
                {
                    player = await _remote.SignInAsync();
                }
                catch (PersistenceUnavailableException exception)
                {
                    var lastPlayer = await _state.GetLastPlayerAsync();
                    if (lastPlayer is null)
                        throw; // primeira execução sem rede: ainda não existe identidade para usar

                    _offlinePlayer = lastPlayer;
                    _log($"[HexaSave] Sem conexão: jogando offline como {lastPlayer}. ({exception.Message})");
                    return lastPlayer.Value;
                }

                _offlinePlayer = null;
                await RememberAsync(player);
                return player;
            }
            finally
            {
                _gate.Release();
            }
        }

        /// <summary>Tenta abrir a sessão remota do jogador que está jogando offline.</summary>
        /// <returns>true se o provedor remoto está com o jogador atual.</returns>
        public async Task<bool> TryReconnectAsync()
        {
            await _gate.WaitAsync();
            try
            {
                if (!_offlinePlayer.HasValue)
                    return _remote.CurrentPlayer.HasValue; // não está offline: nada a reabrir

                PlayerId remotePlayer;
                try
                {
                    remotePlayer = await _remote.SignInAsync();
                }
                catch (PersistenceUnavailableException)
                {
                    return false; // continua sem conexão
                }

                if (remotePlayer != _offlinePlayer.Value)
                {
                    // Ex.: o token de sessão se perdeu e o provedor criou outro jogador. Trocar de
                    // jogador no meio da partida misturaria progressos: o jogo continua offline.
                    if (!_reportedOtherRemotePlayer)
                        _log($"[HexaSave] A sessão remota é de outro jogador ({remotePlayer}); o jogo continua " +
                             $"offline como {_offlinePlayer}. As pendências dele continuam guardadas.");
                    _reportedOtherRemotePlayer = true;
                    return false;
                }

                _offlinePlayer = null;
                await RememberAsync(remotePlayer);
                _log($"[HexaSave] Conexão restabelecida para {remotePlayer}.");
                return true;
            }
            finally
            {
                _gate.Release();
            }
        }

        // Lembrar o jogador é "melhor esforço": se o disco falhar, o jogo online segue normalmente.
        private async Task RememberAsync(PlayerId player)
        {
            try
            {
                await _state.SetLastPlayerAsync(player);
            }
            catch (PersistenceUnavailableException exception)
            {
                _log($"[HexaSave] Não foi possível lembrar o jogador {player} para o modo offline. ({exception.Message})");
            }
        }
    }
}
