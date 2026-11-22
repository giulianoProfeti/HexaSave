using System.Threading.Tasks;
using NUnit.Framework;
using HexaSave.Adapters.InMemory;
using HexaSave.Adapters.OfflineFirst;
using HexaSave.Application.Errors;
using HexaSave.Tests.EditMode.Support;

namespace HexaSave.Tests.EditMode.OfflineFirst
{
    /// <summary>
    /// Cenários offline de ponta a ponta, pelos casos de uso, com a rede simulada.
    /// Cada teste é uma pequena história: o que o jogador fez e o que precisa ter acontecido.
    /// </summary>
    [TestFixture]
    public sealed class OfflineScenarioTests
    {
        private InMemorySaveRepository _server;
        private ManualClock _clock;
        private OfflineDevice _pc;

        [SetUp]
        public void SetUp()
        {
            _server = new InMemorySaveRepository();
            _clock = new ManualClock(TestData.T0);
            _pc = new OfflineDevice(_server, TestData.PlayerA, TestData.Pc, _clock);
        }

        private static string Level(int number) => "{\"nivel\":" + number + "}";

        private async Task<int?> CloudVersionAsync() => (await _server.LoadAsync(TestData.PlayerA))?.Version.Number;

        private Task<bool> PcHasPendingAsync() => _pc.Saves.HasPendingAsync(TestData.PlayerA);

        // ---------- Sem rede ----------

        [Test]
        public async Task Save_WithoutNetwork_SucceedsOnTheDeviceAndWaitsInTheQueue()
        {
            await _pc.SignIn.ExecuteAsync();
            await _pc.SaveProgress.ExecuteAsync(Level(1));
            _pc.Network.IsOnline = false;

            var saved = await _pc.SaveProgress.ExecuteAsync(Level(2));

            Assert.That(saved.Version.Number, Is.EqualTo(2));
            Assert.That((await _pc.Disk.LoadAsync(TestData.PlayerA)).Version.Number, Is.EqualTo(2));
            Assert.That(await CloudVersionAsync(), Is.EqualTo(1));
            Assert.That(await PcHasPendingAsync(), Is.True);
        }

        [Test]
        public async Task Load_WithoutNetwork_ReturnsTheDeviceCopy()
        {
            await _pc.SignIn.ExecuteAsync();
            await _pc.SaveProgress.ExecuteAsync(Level(1));
            _pc.Network.IsOnline = false;

            var loaded = await _pc.LoadProgress.ExecuteAsync();

            Assert.That(loaded.Data.Content, Is.EqualTo(Level(1)));
        }

        [Test]
        public async Task Restart_WithoutNetwork_PlaysAsTheLastPlayer()
        {
            await _pc.SignIn.ExecuteAsync(); // já entrou online uma vez neste aparelho
            _pc.Network.IsOnline = false;
            _pc.Restart();

            var player = await _pc.SignIn.ExecuteAsync();

            Assert.That(player, Is.EqualTo(TestData.PlayerA));
            Assert.That(_pc.Auth.IsOffline, Is.True);
        }

        [Test]
        public async Task FirstRun_WithoutNetwork_HasNoIdentityToUse()
        {
            _pc.Network.IsOnline = false;

            await AsyncAssert.ThrowsAsync<PersistenceUnavailableException>(() => _pc.SignIn.ExecuteAsync());
        }

        [Test]
        public async Task SeveralSavesWithoutNetwork_OnlyTheLatestIsUploaded()
        {
            await _pc.SignIn.ExecuteAsync();
            await _pc.SaveProgress.ExecuteAsync(Level(1));
            _pc.Network.IsOnline = false;
            for (var level = 2; level <= 5; level++)
                await _pc.SaveProgress.ExecuteAsync(Level(level));
            var uploadsBefore = _pc.Cloud.Uploads;

            _pc.Network.IsOnline = true;
            var result = await _pc.Sync.SyncNowAsync();

            Assert.That(result, Is.EqualTo(SyncResult.Uploaded));
            Assert.That(_pc.Cloud.Uploads - uploadsBefore, Is.EqualTo(1)); // a fila guarda só o mais novo
            Assert.That(await CloudVersionAsync(), Is.EqualTo(5));
        }

        // ---------- Queda durante o envio ----------

        [Test]
        public async Task UploadDroppedBeforeReachingTheServer_StaysQueuedAndIsRetried()
        {
            await _pc.SignIn.ExecuteAsync();
            await _pc.SaveProgress.ExecuteAsync(Level(1));
            _pc.Network.DropNextUpload = true;

            await _pc.SaveProgress.ExecuteAsync(Level(2));
            Assert.That(await CloudVersionAsync(), Is.EqualTo(1));
            Assert.That(await PcHasPendingAsync(), Is.True);

            var result = await _pc.Sync.SyncNowAsync();

            Assert.That(result, Is.EqualTo(SyncResult.Uploaded));
            Assert.That(await CloudVersionAsync(), Is.EqualTo(2));
            Assert.That(await PcHasPendingAsync(), Is.False);
        }

        [Test]
        public async Task UploadArrivedButConfirmationLost_IsNotSentTwiceNorSeenAsConflict()
        {
            await _pc.SignIn.ExecuteAsync();
            await _pc.SaveProgress.ExecuteAsync(Level(1));
            _pc.Network.LoseNextUploadResponse = true;

            await _pc.SaveProgress.ExecuteAsync(Level(2)); // chegou ao servidor, mas o aparelho não soube
            Assert.That(await CloudVersionAsync(), Is.EqualTo(2));
            Assert.That(await PcHasPendingAsync(), Is.True);
            var uploadsBefore = _pc.Cloud.Uploads;

            var result = await _pc.Sync.SyncNowAsync();

            Assert.That(result, Is.EqualTo(SyncResult.UpToDate));
            Assert.That(_pc.Cloud.Uploads, Is.EqualTo(uploadsBefore));
            Assert.That(await PcHasPendingAsync(), Is.False);
        }

        [Test]
        public async Task GameClosedWithPendingWork_IsUploadedWhenReopenedOnline()
        {
            await _pc.SignIn.ExecuteAsync();
            await _pc.SaveProgress.ExecuteAsync(Level(1));
            _pc.Network.IsOnline = false;
            await _pc.SaveProgress.ExecuteAsync(Level(2));

            _pc.Network.IsOnline = true;
            _pc.Restart();
            await _pc.SignIn.ExecuteAsync();
            var loaded = await _pc.LoadProgress.ExecuteAsync();

            Assert.That(loaded.Version.Number, Is.EqualTo(2));
            Assert.That(await CloudVersionAsync(), Is.EqualTo(2));
            Assert.That(await PcHasPendingAsync(), Is.False);
        }

        // ---------- Reconexão ----------

        [Test]
        public async Task Reconnect_AfterPlayingOffline_OpensTheRemoteSessionAndUploads()
        {
            await _pc.SignIn.ExecuteAsync();
            await _pc.SaveProgress.ExecuteAsync(Level(1));
            _pc.Network.IsOnline = false;
            _pc.Restart();
            await _pc.SignIn.ExecuteAsync(); // offline, como o último jogador
            await _pc.SaveProgress.ExecuteAsync(Level(2));
            Assert.That(await _pc.Sync.NeedsSyncAsync(), Is.True);

            _pc.Network.IsOnline = true;
            var result = await _pc.Sync.SyncNowAsync();

            Assert.That(result, Is.EqualTo(SyncResult.Uploaded));
            Assert.That(_pc.Auth.IsOffline, Is.False);
            Assert.That(_pc.RemoteAuth.CurrentPlayer, Is.EqualTo(TestData.PlayerA));
            Assert.That((await _server.LoadAsync(TestData.PlayerA)).Data.Content, Is.EqualTo(Level(2)));
            Assert.That(await _pc.Sync.NeedsSyncAsync(), Is.False);
        }

        [Test]
        public async Task Reconnect_WhileStillWithoutNetwork_KeepsEverythingQueued()
        {
            await _pc.SignIn.ExecuteAsync();
            _pc.Network.IsOnline = false;
            _pc.Restart();
            await _pc.SignIn.ExecuteAsync();
            await _pc.SaveProgress.ExecuteAsync(Level(1));

            var result = await _pc.Sync.SyncNowAsync();

            Assert.That(result, Is.EqualTo(SyncResult.Offline));
            Assert.That(_pc.Auth.IsOffline, Is.True);
            Assert.That(await PcHasPendingAsync(), Is.True);
            Assert.That(await CloudVersionAsync(), Is.Null);
        }

        [Test]
        public async Task Reconnect_AsAnotherRemotePlayer_StaysOfflineAndKeepsThePending()
        {
            await _pc.SignIn.ExecuteAsync();
            await _pc.SaveProgress.ExecuteAsync(Level(1));
            _pc.Network.IsOnline = false;
            _pc.Restart();
            await _pc.SignIn.ExecuteAsync();
            await _pc.SaveProgress.ExecuteAsync(Level(2));
            _pc.RemoteAuth.SavedPlayer = TestData.PlayerC; // o token se perdeu: o provedor criará outro jogador

            _pc.Network.IsOnline = true;
            var result = await _pc.Sync.SyncNowAsync();

            Assert.That(result, Is.EqualTo(SyncResult.Offline));
            Assert.That(_pc.Auth.CurrentPlayer, Is.EqualTo(TestData.PlayerA));
            Assert.That(await PcHasPendingAsync(), Is.True);
            Assert.That(await _server.LoadAsync(TestData.PlayerC), Is.Null);
        }

        // ---------- Dois aparelhos ----------

        [Test]
        public async Task Reconnect_AfterAnotherDeviceSaved_ReportsConflictAndOverwritesNothing()
        {
            var phone = new OfflineDevice(_server, TestData.PlayerA, TestData.Phone, _clock);
            await _pc.SignIn.ExecuteAsync();
            await _pc.SaveProgress.ExecuteAsync(Level(1));               // nuvem v1, feita pelo PC
            _pc.Network.IsOnline = false;
            await _pc.SaveProgress.ExecuteAsync("{\"de\":\"pc\"}");      // PC offline: v2 na fila (base 1)

            await phone.SignIn.ExecuteAsync();
            await phone.SaveProgress.ExecuteAsync("{\"de\":\"celular\"}"); // celular online: nuvem v2

            _pc.Network.IsOnline = true;
            var result = await _pc.Sync.SyncNowAsync();

            Assert.That(result, Is.EqualTo(SyncResult.Conflict));
            Assert.That((await _server.LoadAsync(TestData.PlayerA)).Data.Content, Is.EqualTo("{\"de\":\"celular\"}"));
            Assert.That((await _pc.Disk.LoadAsync(TestData.PlayerA)).Data.Content, Is.EqualTo("{\"de\":\"pc\"}"));
            Assert.That(await PcHasPendingAsync(), Is.True);

            //foreach (var line in _pc.Log) TestContext.WriteLine(line);
        }

        [Test]
        public async Task NewDevice_DownloadsTheProgressOnlineAndThenWorksOffline()
        {
            await _pc.SignIn.ExecuteAsync();
            await _pc.SaveProgress.ExecuteAsync(Level(3));
            var phone = new OfflineDevice(_server, TestData.PlayerA, TestData.Phone, _clock);
            await phone.SignIn.ExecuteAsync();

            var online = await phone.LoadProgress.ExecuteAsync();
            phone.Network.IsOnline = false;
            var offline = await phone.LoadProgress.ExecuteAsync();

            Assert.That(online.Data.Content, Is.EqualTo(Level(3)));
            Assert.That(offline.Data.Content, Is.EqualTo(Level(3)));
        }

        [Test]
        public async Task CloudLostTheProgress_TheDeviceCopyIsUploadedAgain()
        {
            // Cópia que já esteve na nuvem (sem pendência); a nuvem foi apagada depois.
            await _pc.Disk.SaveAsync(TestData.Progress(content: Level(4), version: 4));
            await _pc.SignIn.ExecuteAsync();

            var loaded = await _pc.LoadProgress.ExecuteAsync();

            Assert.That(loaded.Version.Number, Is.EqualTo(4));
            Assert.That(await CloudVersionAsync(), Is.EqualTo(4));
            Assert.That(await PcHasPendingAsync(), Is.False);
        }

        [Test]
        public async Task NothingPending_NeedsNoSync()
        {
            await _pc.SignIn.ExecuteAsync();
            await _pc.SaveProgress.ExecuteAsync(Level(1));

            Assert.That(await _pc.Sync.NeedsSyncAsync(), Is.False);
            Assert.That(await _pc.Sync.SyncNowAsync(), Is.EqualTo(SyncResult.UpToDate));
        }
    }
}
