namespace HexaSave.Adapters.OfflineFirst
{
    /// <summary>Resultado de uma tentativa de sincronizar o aparelho com a nuvem.</summary>
    public enum SyncResult
    {
        UpToDate = 0,  // nada pendente: aparelho e nuvem têm o mesmo progresso
        Uploaded = 1,  // a pendência foi enviada agora
        Offline = 2,   // sem conexão (ou sem sessão remota): a pendência continua na fila
        Conflict = 3,  // outro aparelho gravou na nuvem depois da base da pendência
    }
}
