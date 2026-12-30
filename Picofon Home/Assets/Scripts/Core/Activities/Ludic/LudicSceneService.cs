using Picofon.Core.Network;
using Picofon.Utils;

namespace Picofon.Activities
{
    using System.Text.Json;
    using System.Threading;
    using Cysharp.Threading.Tasks;

    public readonly struct LudicSceneStartData
    {
        public readonly int TherapyPlanId { get; init; }

        public readonly int Shots { get; init; }

        public readonly int OralnitasSinceLastScene { get; init; }

        public readonly int FriendsTotal { get; init; }

        public readonly bool AlreadyPlayed { get; init; }
    }

    public readonly struct LudicSceneResultRequest
    {
        public readonly int ShotsUsed { get; init; }

        public readonly int FriendsFreed { get; init; }

        public readonly float DurationSeconds { get; init; }
    }

    public readonly struct LudicSceneResultData
    {
        public readonly int FriendsFreed { get; init; }

        public readonly int FriendsTotal { get; init; }

        public readonly bool ShouldGenerateNextLevels { get; init; }
    }

    /// <summary>
    /// Backend de la escena lúdica (docs/ludic-scene/ludic-mission-dust.md):
    /// disparos = oralnitas desde la escena anterior, y amigos de Lluni liberados.
    /// </summary>
    public readonly struct LudicSceneService
    {
        private readonly string _url;

        public LudicSceneService(byte _)
        {
            _url = ApiConfig.BaseUrl + "ludic-scene/plan";
        }

        public async UniTask<ApiResult<LudicSceneStartData>> GetStart(
            int planId,
            CancellationToken token = default
        )
        {
            byte[] raw;

            try
            {
                raw = await HttpClientUnity.GetAsyncBytes(
                    url: $"{_url}/{planId}",
                    timeoutSeconds: 10,
                    cancellationToken: token
                );
            }
            catch (System.Exception e)
            {
                PerformanceLog.LogError($"[Ludic] GET start failed: {e.Message}");
                return ApiResult<LudicSceneStartData>.Fail("Network error while loading the ludic scene.");
            }

            using JsonDocument doc = JsonDocument.Parse(raw);
            ApiResponseView<LudicSceneStartData> view = new(doc.RootElement);

            return view.Success
                ? ApiResult<LudicSceneStartData>.Ok(view.Data)
                : ApiResult<LudicSceneStartData>.Fail(view.ErrorMessage);
        }

        public async UniTask<ApiResult<LudicSceneResultData>> PostResult(
            int planId,
            LudicSceneResultRequest request,
            CancellationToken token = default
        )
        {
            byte[] raw;

            try
            {
                raw = await RetryingPost.Send(
                    url: $"{_url}/{planId}/result",
                    data: JsonHelper.ToBytes(in request),
                    timeoutSeconds: 8,
                    token: token
                );
            }
            catch (UnityWebRequestException e) when (RetryingPost.IsRejection(e))
            {
                return ApiResult<LudicSceneResultData>.Fail(ApiError.From(e));
            }
            catch (System.Exception e)
            {
                PerformanceLog.LogError($"[Ludic] POST result failed: {e.Message}");
                return ApiResult<LudicSceneResultData>.Fail("Network error while saving the ludic scene.");
            }

            using JsonDocument doc = JsonDocument.Parse(raw);
            ApiResponseView<LudicSceneResultData> view = new(doc.RootElement);

            return view.Success
                ? ApiResult<LudicSceneResultData>.Ok(view.Data)
                : ApiResult<LudicSceneResultData>.Fail(view.ErrorMessage);
        }
    }
}
