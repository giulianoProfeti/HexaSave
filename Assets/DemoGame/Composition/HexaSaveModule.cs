using System;
using System.IO;
using HexaSave.Domain.Leaderboard;
using HexaSave.Application.Ports;
using HexaSave.Application.UseCases;
using HexaSave.Adapters.Platform;
using HexaSave.Adapters.InMemory;
using HexaSave.Adapters.Local;
using HexaSave.Adapters.Ugs;
using HexaSave.Adapters.OfflineFirst;
 
namespace DemoGame.Composition
{
    /// <summary>
    /// O grafo de objetos montado: os casos de uso prontos para o jogo usar.
    /// Compose() é o ÚNICO lugar do projeto onde adapters são criados com "new".
    /// </summary>
    public sealed class HexaSaveModule
    {
        private const string LocalFolderName = "HexaSave";
        private const string OfflineFolderName = "offline-first";

        public SignInUseCase SignIn { get; }
        public SaveProgressUseCase SaveProgress { get; }
        public LoadProgressUseCase LoadProgress { get; }
        public SubmitScoreUseCase SubmitScore { get; }
        public GetTopScoresUseCase GetTopScores { get; }
        public GetAccountStatusUseCase GetAccountStatus { get; }
        public LinkAccountUseCase LinkAccount { get; }
        public SignInToAccountUseCase SignInToAccount { get; }

        /// <summary>Qual adapter atende cada port, em texto, para exibir no jogo e no Console.</summary>
        public string Description { get; }

        /// <summary>Sincronização offline-first; null quando a composição não usa esse modo.</summary>
        public OfflineSyncCoordinator OfflineSync { get; private set; }
 
        private HexaSaveModule(SignInUseCase signIn, SaveProgressUseCase saveProgress,
                               LoadProgressUseCase loadProgress, SubmitScoreUseCase submitScore,
                               GetTopScoresUseCase getTopScores, GetAccountStatusUseCase getAccountStatus,
                               LinkAccountUseCase linkAccount, SignInToAccountUseCase signInToAccount,
                               string description)
        {
            SignIn = signIn;
            SaveProgress = saveProgress;
            LoadProgress = loadProgress;
            SubmitScore = submitScore;
            GetTopScores = getTopScores;
            GetAccountStatus = getAccountStatus;
            LinkAccount = linkAccount;
            SignInToAccount = signInToAccount;
            Description = description;
        }
 
        public static HexaSaveModule Compose(SaveProvider provider, LeaderboardId leaderboardId, bool offlineFirst)
        {
            IClock clock = new SystemClock();
            IDeviceInfo device = new UnityDeviceInfo();

            ISaveRepository saveRepository;
            ILeaderboardService leaderboard;
            IAuthService auth;
            IAccountService account;
            string description;

            OfflineSyncCoordinator offlineSync = null;

            switch (provider)
            {
                case SaveProvider.InMemory:
                    var memoryAuth = new InMemoryAuthService();
                    auth = memoryAuth;
                    account = new InMemoryAccountService(memoryAuth); // as duas peças trabalham em par
                    saveRepository = new InMemorySaveRepository();
                    leaderboard = new InMemoryLeaderboardService();
                    description = "Memória (login, conta, save e ranking)";
                    break;

                case SaveProvider.Local:
                    var localDirectory = LocalDirectory();
                    saveRepository = new LocalJsonSaveRepository(localDirectory);
                    auth = new LocalAuthService(localDirectory);
                    account = new UnavailableAccountService(); // Null Object: o provedor local não tem contas
                    leaderboard = new InMemoryLeaderboardService(); // ranking persistente chega com o UGS
                    description = "Local (login e save) · Memória (ranking) · sem contas";
                    break;

                case SaveProvider.Ugs:
                    // Todos os ports atendidos pelo Unity Gaming Services.
                    var ugsAuth = new UgsAuthService();
                    var cloudSaves = new UgsCloudSaveRepository();
                    account = new UgsAccountService();
                    leaderboard = new UgsLeaderboardService();

                    if (offlineFirst)
                    {
                        var offlineDirectory = Path.Combine(LocalDirectory(), OfflineFolderName);
                        var syncState = new FileSyncStateStore(offlineDirectory);
                        var offlineAuth = new OfflineFirstAuthService(ugsAuth, syncState, Log);
                        var offlineSaves = new OfflineFirstSaveRepository(
                            new LocalJsonSaveRepository(offlineDirectory), cloudSaves, ugsAuth, syncState, Log);

                        auth = offlineAuth;
                        saveRepository = offlineSaves;
                        offlineSync = new OfflineSyncCoordinator(offlineAuth, offlineSaves);
                        description = "UGS (login, conta, save e ranking) · offline-first";
                    }
                    else
                    {
                        auth = ugsAuth;
                        saveRepository = cloudSaves;
                        description = "UGS (login, conta, save e ranking)";
                    }
                    break;

                default:
                    throw new ArgumentOutOfRangeException(nameof(provider), provider,
                        "Provedor ainda não suportado pelo composition root.");
            }

            var module = new HexaSaveModule
            (
                new SignInUseCase(auth),
                new SaveProgressUseCase(saveRepository, auth, clock, device),
                new LoadProgressUseCase(saveRepository, auth),
                new SubmitScoreUseCase(leaderboard, auth, clock, leaderboardId),
                new GetTopScoresUseCase(leaderboard, leaderboardId),
                new GetAccountStatusUseCase(account),
                new LinkAccountUseCase(account, auth),
                new SignInToAccountUseCase(account),
                description
            );

            // Opcional: só existe na composição offline-first.
            module.OfflineSync = offlineSync;
            return module;
        }

        private static void Log(string message) => UnityEngine.Debug.Log(message);

        private static string LocalDirectory()
        {
            var directory = Path.Combine(UnityEngine.Application.persistentDataPath, LocalFolderName);
            UnityEngine.Debug.Log($"[HexaSave] Saves locais em: {directory}");
            return directory;
        }
    }
}