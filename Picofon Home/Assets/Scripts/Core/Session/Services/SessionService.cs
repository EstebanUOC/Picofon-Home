using Picofon.Core.Network;
using Picofon.Core.Session.Models;
using Picofon.Utils;

namespace Picofon.Core.Session.Services
{
    using System.Text.Json;
    using System.Threading;
    using Cysharp.Threading.Tasks;

    public class SessionService
    {
        private readonly string url = ApiConfig.BaseUrl + "therapy-task-result/bulk-v2";

        public async UniTask<ApiResult> CreateTherapySession(
            GeneralSessionDTO sessionInfo,
            TherapySessionDTO[] sessions,
            CancellationToken token = default
        )
        {
            string url = this.url;

            byte[] rawResponse;

            TherapySessionCreateRequest sessionRequest = new()
            {
                General = sessionInfo,
                Tasks = sessions,
            };

            byte[] jsonRequest = JsonHelper.ToBytes(in sessionRequest);

            PerformanceLog.Log(
                $"Therapy session creation request \nURL: {url} \nRequest: {JsonHelper.ToJson(sessionRequest)}"
            );

            try
            {
                rawResponse = await RetryingPost.Send(
                    url: url,
                    data: jsonRequest,
                    timeoutSeconds: 8,
                    token: token
                );
            }
            catch (UnityWebRequestException e) when (RetryingPost.IsRejection(e))
            {
                return ApiResult.Fail(ApiError.From(e));
            }
            catch (System.Exception e)
            {
                PerformanceLog.LogError($"Network request failed with error: {e.Message}");
                return ApiResult.Fail("Network error occurred while creating therapy session.");
            }

            using JsonDocument doc = Parse(rawResponse);

            if (doc == null)
                return ApiResult.Fail("Invalid response while creating therapy session.");

            JsonElement root = doc.RootElement;

            ApiResponseView responseView = new(root);

            if (!responseView.Success)
            {
                PerformanceLog.Log(
                    $"Failed to create therapy session \nURL: {url} \nRoot: {root} \nRequest: {JsonHelper.ToJson(sessionRequest)}"
                );
                return ApiResult.Fail(responseView.ErrorMessage);
            }

            return ApiResult.Ok();
        }

        // Una wifi con portal de acceso puede responder con una página web.
        private static JsonDocument Parse(byte[] response)
        {
            try
            {
                return JsonDocument.Parse(response);
            }
            catch (JsonException)
            {
                return null;
            }
        }
    }
}
