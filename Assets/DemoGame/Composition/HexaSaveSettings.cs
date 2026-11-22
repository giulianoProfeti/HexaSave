using UnityEngine;

namespace DemoGame.Composition
{
    /// <summary>
    /// Configuração do HexaSave guardada como asset no projeto.
    /// Trocar o provedor aqui não exige recompilar: basta alterar o asset no Inspector.
    /// </summary>
    [CreateAssetMenu(fileName = "HexaSaveSettings", menuName = "HexaSave/Settings")]
    public sealed class HexaSaveSettings : ScriptableObject
    {
        // TODO: Cobrir o caso de mudar o provider com o jogo rodando
        [Tooltip("Qual conjunto de adapters será injetado nos ports.")]
        [SerializeField] private SaveProvider provider = SaveProvider.InMemory;
 
        [Tooltip("Identificador do ranking usado pelo jogo.")]
        [SerializeField] private string leaderboardKey = "pontuacao-geral";

        [Tooltip("Provedores de nuvem: grava primeiro no aparelho e envia quando houver conexão (R10).")]
        [SerializeField] private bool offlineFirst = true;
 
        public SaveProvider Provider => provider;
        public string LeaderboardKey => leaderboardKey;
        public bool OfflineFirst => offlineFirst;
    }
}
