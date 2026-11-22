using System;
using System.IO;
using System.Threading.Tasks;
using NUnit.Framework;
using HexaSave.Tests.EditMode.Support;
using HexaSave.Domain.Shared;
using HexaSave.Adapters.OfflineFirst;

namespace HexaSave.Tests.EditMode.Adapters
{
    /// <summary>
    /// O estado da sincronização precisa sobreviver ao fechamento do jogo: cada teste grava com
    /// uma instância e lê com OUTRA, numa pasta temporária apagada no fim.
    /// </summary>
    [TestFixture]
    public sealed class FileSyncStateStoreTests
    {
        private string _directory;

        [SetUp]
        public void SetUp()
        {
            _directory = Path.Combine(Path.GetTempPath(), "hexasave-sync-tests-" + Guid.NewGuid().ToString("N"));
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_directory))
                Directory.Delete(_directory, recursive: true);
        }

        private FileSyncStateStore NewStore() => new FileSyncStateStore(_directory);

        [Test]
        public async Task Pending_SurvivesANewInstance()
        {
            await NewStore().SetPendingBaseAsync(TestData.PlayerA, 3);

            Assert.That(await NewStore().GetPendingBaseAsync(TestData.PlayerA), Is.EqualTo(3));
        }

        [Test]
        public async Task NoPending_ReturnsNull()
        {
            Assert.That(await NewStore().GetPendingBaseAsync(TestData.PlayerA), Is.Null);
        }

        [Test]
        public async Task Clear_RemovesOnlyThatPlayersPending()
        {
            var store = NewStore();
            await store.SetPendingBaseAsync(TestData.PlayerA, 1);
            await store.SetPendingBaseAsync(TestData.PlayerB, 2);

            await store.ClearPendingAsync(TestData.PlayerA);

            Assert.That(await NewStore().GetPendingBaseAsync(TestData.PlayerA), Is.Null);
            Assert.That(await NewStore().GetPendingBaseAsync(TestData.PlayerB), Is.EqualTo(2));
        }

        [Test]
        public async Task LastPlayer_SurvivesANewInstance()
        {
            Assert.That(await NewStore().GetLastPlayerAsync(), Is.Null);

            await NewStore().SetLastPlayerAsync(TestData.PlayerB);

            Assert.That(await NewStore().GetLastPlayerAsync(), Is.EqualTo(TestData.PlayerB));
        }

        [Test]
        public async Task PlayerIdWithForbiddenFileCharacters_IsStoredSafely()
        {
            var player = new PlayerId("conta:a/b*c?");

            await NewStore().SetPendingBaseAsync(player, 7);

            Assert.That(await NewStore().GetPendingBaseAsync(player), Is.EqualTo(7));
        }

        [Test]
        public async Task UnreadablePendingFile_CountsAsPendingFromBaseZero()
        {
            await NewStore().SetPendingBaseAsync(TestData.PlayerA, 5);
            var path = Path.Combine(_directory, "pending", "player-a.txt");
            File.WriteAllText(path, "isto não é número");

            Assert.That(await NewStore().GetPendingBaseAsync(TestData.PlayerA), Is.EqualTo(0));
        }

        [Test]
        public void NegativeBase_IsRejected()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => { NewStore().SetPendingBaseAsync(TestData.PlayerA, -1); });
        }
    }
}
