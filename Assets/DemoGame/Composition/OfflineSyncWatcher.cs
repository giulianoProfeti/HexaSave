using System;
using System.Threading.Tasks;
using UnityEngine;
using HexaSave.Adapters.OfflineFirst;

namespace DemoGame.Composition
{
    /// <summary>
    /// O "despertador" do offline-first: a cada poucos segundos, se o jogo estiver offline ou com
    /// progresso na fila, pede ao Coordinator para reconectar e enviar. É a única peça do
    /// offline-first que conhece a Unity (Update e Time), por isso mora na composição.
    /// </summary>
    public sealed class OfflineSyncWatcher : MonoBehaviour
    {
        [Tooltip("Intervalo entre as tentativas, em segundos.")]
        [SerializeField] private float intervalSeconds = 10f;

        private OfflineSyncCoordinator _sync;
        private float _nextCheckTime;
        private bool _checking;

        public void Construct(OfflineSyncCoordinator sync)
        {
            _sync = sync ?? throw new ArgumentNullException(nameof(sync));
            _nextCheckTime = Time.unscaledTime + intervalSeconds;
        }

        private void Update()
        {
            if (_sync == null || _checking || Time.unscaledTime < _nextCheckTime)
                return;

            _nextCheckTime = Time.unscaledTime + intervalSeconds;
            _ = CheckAsync(); // dispara sem esperar; o discard (_ =): deixa explícito que ignoramos a Task de propósito. Isso só é seguro porque CheckAsync captura todas as exceções. É a alternativa correta ao async void fora de handlers de evento.
        }

        private async Task CheckAsync()
        {
            _checking = true;
            try
            {
                if (!await _sync.NeedsSyncAsync())
                    return;

                var result = await _sync.SyncNowAsync();

                if (this == null)
                    return; // o objeto foi destruído durante o await (ex.: troca de cena)

                if (result == SyncResult.Conflict)
                {
                    Debug.LogWarning("[HexaSave] Conflito entre aparelhos: a sincronização automática foi pausada. " +
                                     "Os dois progressos estão guardados; a escolha entre eles chega com o R15.", this);
                    enabled = false;
                }
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, this);
            }
            finally
            {
                _checking = false;
            }
        }
    }
}