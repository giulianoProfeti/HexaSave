using HexaSave.Application.Errors;

namespace HexaSave.Tests.EditMode.Support
{
    /// <summary>
    /// A "internet" de UM aparelho nos testes offline: liga, desliga e derruba o próximo envio
    /// em um ponto exato. O login e o save remotos simulados do mesmo aparelho a compartilham.
    /// </summary>
    internal sealed class SimulatedNetwork
    {
        public bool IsOnline { get; set; } = true;

        /// <summary>O próximo envio falha ANTES de chegar ao servidor.</summary>
        public bool DropNextUpload { get; set; }

        /// <summary>O próximo envio CHEGA ao servidor, mas a resposta se perde no caminho.</summary>
        public bool LoseNextUploadResponse { get; set; }

        /// <summary>Qualquer requisição: sem rede, falha.</summary>
        public void EnsureOnline()
        {
            if (!IsOnline)
                throw Unavailable("sem conexão");
        }

        /// <summary>Antes de um envio: sem rede, ou com queda programada, falha.</summary>
        public void BeforeUpload()
        {
            EnsureOnline();

            if (DropNextUpload)
            {
                DropNextUpload = false;
                throw Unavailable("a conexão caiu antes de o envio chegar ao servidor");
            }
        }

        /// <summary>Depois que o servidor gravou: a resposta ainda pode se perder.</summary>
        public void AfterUpload()
        {
            if (LoseNextUploadResponse)
            {
                LoseNextUploadResponse = false;
                throw Unavailable("a conexão caiu antes de a confirmação voltar");
            }
        }

        private static PersistenceUnavailableException Unavailable(string reason)
            => new PersistenceUnavailableException($"Rede simulada: {reason}.");
    }
}
