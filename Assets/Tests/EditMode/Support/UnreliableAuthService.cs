using System;
using System.Threading.Tasks;
using HexaSave.Domain.Shared;
using HexaSave.Application.Ports;

namespace HexaSave.Tests.EditMode.Support
{
    /// <summary>
    /// Dublê do login REMOTO de um aparelho. Como no UGS: entrar exige rede, e a sessão já
    /// aberta continua aberta se a rede cair. O "token salvo" é o jogador que volta a entrar.
    /// </summary>
    internal sealed class UnreliableAuthService : IAuthService
    {
        private readonly SimulatedNetwork _network;

        /// <summary>O jogador do token salvo no aparelho. Trocar simula a perda do token.</summary>
        public PlayerId SavedPlayer { get; set; }

        public PlayerId? CurrentPlayer { get; private set; }

        public bool IsSignedIn => CurrentPlayer.HasValue;

        public UnreliableAuthService(SimulatedNetwork network, PlayerId savedPlayer)
        {
            _network = network ?? throw new ArgumentNullException(nameof(network));
            SavedPlayer = savedPlayer;
        }

        public Task<PlayerId> SignInAsync()
        {
            if (CurrentPlayer.HasValue)
                return Task.FromResult(CurrentPlayer.Value);

            _network.EnsureOnline();
            CurrentPlayer = SavedPlayer;
            return Task.FromResult(SavedPlayer);
        }
    }
}
