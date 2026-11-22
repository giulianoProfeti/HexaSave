using System;
using System.Threading.Tasks;
using HexaSave.Adapters.InMemory;
using HexaSave.Application.Ports;
using HexaSave.Domain.Progress;
using HexaSave.Domain.Shared;

namespace HexaSave.Tests.EditMode.Support
{
    /// <summary>
    /// Dublê da NUVEM vista por um aparelho: o servidor é um repositório em memória
    /// (compartilhado entre aparelhos) e cada chamada passa pela rede simulada desse aparelho.
    /// É o "adapter que simula falhas" do critério de aceite do R11.
    /// </summary>
    internal sealed class UnreliableSaveRepository : ISaveRepository
    {
        private readonly InMemorySaveRepository _server;
        private readonly SimulatedNetwork _network;

        /// <summary>Quantas gravações chegaram ao servidor por este aparelho.</summary>
        public int Uploads { get; private set; }

        public UnreliableSaveRepository(InMemorySaveRepository server, SimulatedNetwork network)
        {
            _server = server ?? throw new ArgumentNullException(nameof(server));
            _network = network ?? throw new ArgumentNullException(nameof(network));
        }

        public async Task<PlayerProgress> LoadAsync(PlayerId playerId)
        {
            _network.EnsureOnline();
            return await _server.LoadAsync(playerId);
        }

        // Ordem exata de uma requisição real: checa a rede → servidor grava → conta → a resposta volta (ou não).
        public async Task SaveAsync(PlayerProgress progress)
        {
            _network.BeforeUpload();
            await _server.SaveAsync(progress);
            Uploads++;
            _network.AfterUpload(); // a gravação aconteceu; só a confirmação pode se perder
        }
    }
}
