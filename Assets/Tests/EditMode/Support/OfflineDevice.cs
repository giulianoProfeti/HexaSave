using System.Collections.Generic;
using HexaSave.Domain.Shared;
using HexaSave.Application.UseCases;
using HexaSave.Adapters.InMemory;
using HexaSave.Adapters.OfflineFirst;

namespace HexaSave.Tests.EditMode.Support
{
    /// <summary>
    /// Um aparelho completo, montado como no HexaSaveModule (provedor de nuvem + offline-first),
    /// mas com dublês. Vários aparelhos podem compartilhar o mesmo servidor.
    /// O disco e o estado da sincronização sobrevivem a Restart(); a sessão remota não.
    /// </summary>
    internal sealed class OfflineDevice
    {
        private readonly InMemorySaveRepository _server;
        private readonly ManualClock _clock;
        private readonly DeviceId _deviceId;

        public PlayerId Player { get; }
        public SimulatedNetwork Network { get; } = new SimulatedNetwork();
        public InMemorySaveRepository Disk { get; } = new InMemorySaveRepository();
        public InMemorySyncStateStore SyncState { get; } = new InMemorySyncStateStore();
        public List<string> Log { get; } = new List<string>();

        public UnreliableAuthService RemoteAuth { get; private set; }
        public OfflineFirstAuthService Auth { get; private set; }
        public UnreliableSaveRepository Cloud { get; private set; }
        public OfflineFirstSaveRepository Saves { get; private set; }
        public OfflineSyncCoordinator Sync { get; private set; }

        public SignInUseCase SignIn { get; private set; }
        public SaveProgressUseCase SaveProgress { get; private set; }
        public LoadProgressUseCase LoadProgress { get; private set; }

        public OfflineDevice(InMemorySaveRepository server, PlayerId player, DeviceId deviceId, ManualClock clock)
        {
            _server = server;
            _clock = clock;
            _deviceId = deviceId;
            Player = player;
            Start();
        }

        /// <summary>Fecha e reabre o jogo: mesmos disco e fila, sessão remota nova (ainda sem login).</summary>
        public void Restart() => Start();

        private void Start()
        {
            RemoteAuth = new UnreliableAuthService(Network, Player);
            Cloud = new UnreliableSaveRepository(_server, Network);
            Auth = new OfflineFirstAuthService(RemoteAuth, SyncState, Log.Add);
            Saves = new OfflineFirstSaveRepository(Disk, Cloud, RemoteAuth, SyncState, Log.Add);
            Sync = new OfflineSyncCoordinator(Auth, Saves);

            SignIn = new SignInUseCase(Auth);
            SaveProgress = new SaveProgressUseCase(Saves, Auth, _clock, new FixedDeviceInfo(_deviceId));
            LoadProgress = new LoadProgressUseCase(Saves, Auth);
        }
    }
}
