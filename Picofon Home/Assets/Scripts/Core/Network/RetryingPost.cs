using Picofon.Utils;

namespace Picofon.Core.Network
{
    using System;
    using System.Threading;
    using Cysharp.Threading.Tasks;

    /// <summary>
    /// POST que se repite si falla la conexión. Solo para endpoints idempotentes:
    /// la petición pudo llegar aunque se perdiera la respuesta.
    /// </summary>
    public static class RetryingPost
    {
        // Espera antes del segundo, tercer y cuarto intento.
        private static readonly float[] WaitSeconds = { 1f, 2f, 4f };

        public static async UniTask<byte[]> Send(
            string url,
            byte[] data,
            int timeoutSeconds,
            CancellationToken token = default
        )
        {
            for (int attempt = 0; ; attempt++)
            {
                try
                {
                    return await HttpClientUnity.PostAsyncBytes(url, data, timeoutSeconds, token);
                }
                catch (Exception e) when (attempt < WaitSeconds.Length && IsTemporary(e))
                {
                    PerformanceLog.LogWarning($"Intento {attempt + 1} fallido: {e.Message}, URL: {url}");
                }

                await UniTask.WaitForSeconds(WaitSeconds[attempt], ignoreTimeScale: true, cancellationToken: token);
            }
        }

        /// <summary>El servidor respondió que no acepta los datos: repetir no sirve.</summary>
        public static bool IsRejection(UnityWebRequestException e) =>
            e.ResponseCode is >= 400 and < 500 and not 408 and not 429;

        private static bool IsTemporary(Exception e) =>
            e is not OperationCanceledException
            && !(e is UnityWebRequestException web && IsRejection(web));
    }
}
