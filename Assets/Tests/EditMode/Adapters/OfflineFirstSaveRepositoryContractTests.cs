using NUnit.Framework;
using HexaSave.Adapters.InMemory;
using HexaSave.Adapters.OfflineFirst;
using HexaSave.Application.Ports;
using HexaSave.Tests.EditMode.Support;

namespace HexaSave.Tests.EditMode.Adapters
{
    /// <summary>
    /// O decorator offline-first também é um ISaveRepository: precisa passar no MESMO contrato.
    /// Aqui, aparelho e "nuvem" são repositórios em memória, com a sessão remota aberta para o
    /// PlayerA. Os outros jogadores caem no caminho offline, e o contrato continua valendo.
    /// </summary>
    [TestFixture]
    public sealed class OfflineFirstSaveRepositoryContractTests : SaveRepositoryContractTests
    {
        protected override ISaveRepository CreateRepository()
        {
            var remoteAuth = new InMemoryAuthService(TestData.PlayerA.Value);
            remoteAuth.SignInAsync().GetAwaiter().GetResult(); // o adapter em memória termina na hora

            return new OfflineFirstSaveRepository(
                new InMemorySaveRepository(), new InMemorySaveRepository(), remoteAuth, new InMemorySyncStateStore());
        }
    }
}
