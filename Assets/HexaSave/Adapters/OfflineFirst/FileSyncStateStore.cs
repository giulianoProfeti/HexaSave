using System;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using HexaSave.Application.Errors;
using HexaSave.Domain.Shared;

namespace HexaSave.Adapters.OfflineFirst
{
    /// <summary>
    /// Guarda o estado da sincronização em arquivos de texto pequenos:
    /// "pending/&lt;jogador&gt;.txt" com a versão-base e "last-player.txt" com o último jogador.
    /// Usa só System.IO: este assembly continua sem depender da Unity.
    /// </summary>
    public sealed class FileSyncStateStore : ISyncStateStore
    {
        private const string PendingFolderName = "pending";
        private const string LastPlayerFileName = "last-player.txt";
        private const string FileExtension = ".txt";
        private const string TempSuffix = ".tmp";

        private readonly string _lastPlayerPath;
        private readonly string _pendingDirectory;

        public FileSyncStateStore(string baseDirectory)
        {
            if (string.IsNullOrWhiteSpace(baseDirectory))
                throw new ArgumentException("O diretório base não pode ser vazio.", nameof(baseDirectory));

            _lastPlayerPath = Path.Combine(baseDirectory, LastPlayerFileName);
            _pendingDirectory = Path.Combine(baseDirectory, PendingFolderName);
        }

        public async Task<int?> GetPendingBaseAsync(PlayerId playerId)
        {
            var text = await ReadAsync(PendingPathFor(playerId));
            if (text is null)
                return null;

            // Arquivo ilegível: na dúvida, HÁ pendência e a base é 0. O pior caso vira um
            // conflito para o R15 resolver; nunca um progresso esquecido ou sobrescrito.
            return int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var baseVersion)
                ? baseVersion
                : 0;
        }

        public Task SetPendingBaseAsync(PlayerId playerId, int baseVersion)
        {
            if (baseVersion < 0)
                throw new ArgumentOutOfRangeException(nameof(baseVersion), "A versão-base não pode ser negativa.");

            return WriteAsync(PendingPathFor(playerId), baseVersion.ToString(CultureInfo.InvariantCulture));
        }

        public Task ClearPendingAsync(PlayerId playerId)
        {
            try
            {
                var path = PendingPathFor(playerId);
                if (File.Exists(path))
                    File.Delete(path);

                return Task.CompletedTask;
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                return Task.FromException(Unavailable(exception));
            }
        }

        public async Task<PlayerId?> GetLastPlayerAsync()
        {
            var text = await ReadAsync(_lastPlayerPath);
            if (string.IsNullOrEmpty(text))
                return null;

            try
            {
                return new PlayerId(text);
            }
            catch (DomainException)
            {
                return null; // conteúdo inválido: é como se nunca tivesse havido um jogador
            }
        }

        public Task SetLastPlayerAsync(PlayerId playerId) => WriteAsync(_lastPlayerPath, playerId.Value);

        // Mesmo cuidado do adapter Local: IDs podem ter caracteres proibidos em nomes de arquivo.
        private string PendingPathFor(PlayerId playerId)
            => Path.Combine(_pendingDirectory, Uri.EscapeDataString(playerId.Value) + FileExtension);

        private static async Task<string> ReadAsync(string path)
        {
            try
            {
                return File.Exists(path) ? (await File.ReadAllTextAsync(path)).Trim() : null;
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                throw Unavailable(exception);
            }
        }

        // Grava num temporário e só então substitui. Para casos de queda no meio não deixar um arquivo pela metade.
        private static async Task WriteAsync(string path, string content)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                var tempPath = path + TempSuffix;

                await File.WriteAllTextAsync(tempPath, content);

                if (File.Exists(path))
                    File.Delete(path);

                File.Move(tempPath, path);
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                throw Unavailable(exception);
            }
        }

        private static PersistenceUnavailableException Unavailable(Exception exception)
            => new PersistenceUnavailableException("Não foi possível ler ou gravar o estado da sincronização.", exception);
    }
}
