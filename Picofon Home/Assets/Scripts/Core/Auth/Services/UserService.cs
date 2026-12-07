using Picofon.Core.Auth.DTOs;
using Picofon.Core.Auth.Models.Login;
using Picofon.Core.Auth.Models.User;
using Picofon.Core.Network;
using Picofon.Utils;

namespace Picofon.Core.Auth.Services
{
    using System.Text.Json;
    using System.Threading;
    using Cysharp.Threading.Tasks;
    using Picofon.Core.MapPath.Services;

    public readonly struct LoginData
    {
        public readonly bool IsNewUser { get; init; }

        public readonly UserModel User { get; init; }
    }

    public readonly struct LoginMailData
    {
        public readonly string IdToken { get; init; }
    }

    public readonly struct UpdateUserRoleRequest
    {
        public readonly UserRole Role { get; init; }
    }

    public readonly struct RegisterRequest
    {
        public readonly string FirebaseIdToken { get; init; }

        public bool LegalAccepted { get; init; }

        public UserRole Role { get; init; }
    }

    public readonly struct RegisterResponse
    {
        public readonly UserModel User { get; init; }
    }

    public readonly struct RegisterChildResponse
    {
        public readonly string Id { get; init; }
    }

    public class UserService
    {
        private readonly string ChildrenURL = ApiConfig.BaseUrl + "children/";

        public async UniTask<ApiResult<RegisterResponse>> RegisterWithFirebaseToken(
            string firebaseToken,
            bool disclaimerAccepted,
            UserRole role,
            CancellationToken token = default
        )
        {
            string url = $"{ApiConfig.BaseUrl}auth/register";

            byte[] rawResponse;

            RegisterRequest request = new()
            {
                FirebaseIdToken = firebaseToken,
                LegalAccepted = disclaimerAccepted,
                Role = role,
            };

            byte[] jsonRequest = JsonHelper.ToBytes(in request);

            try
            {
                rawResponse = await HttpClientUnity.PostAsyncBytes(
                    url: url,
                    data: jsonRequest,
                    timeoutSeconds: 5,
                    cancellationToken: token
                );
            }
            catch (System.Exception e)
            {
                PerformanceLog.LogError(
                    $"Error registering user: {e.Message}, URL: {url}, Payload: {request}"
                );
                return ApiResult<RegisterResponse>.Fail("NET_ERR_REG_MAIL_CREDENTIALS");
            }

            using JsonDocument doc = JsonDocument.Parse(rawResponse);
            JsonElement root = doc.RootElement;

            ApiResponseView<RegisterResponse> responseView = new(root);

            if (!responseView.Success)
            {
                return ApiResult<RegisterResponse>.Fail(responseView.ErrorMessage);
            }

            return ApiResult<RegisterResponse>.Ok(responseView.Data);
        }

        public async UniTask<ApiResult<RegisterResponse>> RegisterCredentials(
            string email,
            string password,
            CancellationToken token = default
        )
        {
            string url =
                "https://identitytoolkit.googleapis.com/v1/accounts:signUp?key=AIzaSyCguAf29FXSGYB73ZPNb0uCBBdymzSrerc";

            byte[] rawResponse;

            FirebaseRequest request = new()
            {
                Email = email,
                Password = password,
                ReturnSecureToken = true,
            };

            byte[] jsonRequest = JsonHelper.ToBytes(in request);

            try
            {
                rawResponse = await HttpClientUnity.PostAsyncBytes(
                    url: url,
                    data: jsonRequest,
                    timeoutSeconds: 5,
                    cancellationToken: token
                );
            }
            catch (UnityWebRequestException e)
            {
                if (e.ResponseCode != 400)
                    return ApiResult<RegisterResponse>.Fail("NET_ERR_REG_MAIL_CREDENTIALS");

                using JsonDocument errorDoc = JsonDocument.Parse(e.Text);
                JsonElement errorRoot = errorDoc.RootElement;

                if (!errorRoot.TryGetProperty("error", out var errorElement))
                {
                    return ApiResult<RegisterResponse>.Fail("NET_ERR_REG_MAIL_CREDENTIALS");
                }

                return ApiResult<RegisterResponse>.Fail(
                    errorElement.GetProperty("message").GetString()
                );
            }

            using JsonDocument doc = JsonDocument.Parse(rawResponse);
            JsonElement root = doc.RootElement;

            if (!root.TryGetProperty("idToken", out var dataElement))
            {
                return ApiResult<RegisterResponse>.Fail("NET_ERR_REG_MAIL_CREDENTIALS");
            }

            ApiResult<RegisterResponse> result = await RegisterWithFirebaseToken(
                firebaseToken: dataElement.GetString(),
                disclaimerAccepted: true,
                UserRole.Parent,
                token
            );

            if (!result.Success)
            {
                return ApiResult<RegisterResponse>.Fail(result.Message);
            }

            return ApiResult<RegisterResponse>.Ok(result.Data);
        }

        public const string DeleteAccountUnauthorized = "DELETE_ACCOUNT_UNAUTHORIZED";

        /// <summary>
        /// Elimina la cuenta del usuario de la sesión actual (DELETE /auth/me).
        /// Contrato: docs/auth/eliminar-cuenta.md del backend.
        /// </summary>
        public async UniTask<ApiResult> DeleteAccount(
            string appleAuthorizationCode = null,
            CancellationToken token = default
        )
        {
            string url = $"{ApiConfig.BaseUrl}auth/me";

            UnityEngine.Debug.Log($"[DeleteAccount] DELETE {url}");

            // Sign in with Apple: el backend revoca el acceso con este código.
            System.Collections.Generic.Dictionary<string, string> headers = null;

            if (!string.IsNullOrEmpty(appleAuthorizationCode))
            {
                headers = new() { ["X-Apple-Authorization-Code"] = appleAuthorizationCode };
            }

            try
            {
                await HttpClientUnity.DeleteAsyncBytes(
                    url: url,
                    timeoutSeconds: 20,
                    cancellationToken: token,
                    headers: headers
                );
            }
            catch (UnityWebRequestException e)
            {
                PerformanceLog.LogError(
                    $"Error deleting account: {e.ResponseCode} {e.Text}, URL: {url}"
                );

                if (e.ResponseCode == 401)
                {
                    return ApiResult.Fail(DeleteAccountUnauthorized);
                }

                return ApiResult.Fail("NET_ERR_DELETE_ACCOUNT");
            }
            catch (System.Exception e)
            {
                PerformanceLog.LogError($"Error deleting account: {e.Message}, URL: {url}");
                return ApiResult.Fail("NET_ERR_DELETE_ACCOUNT");
            }

            UnityEngine.Debug.Log("[DeleteAccount] DELETE /auth/me OK");

            return ApiResult.Ok();
        }

        public async UniTask<ApiResult<LoginData>> LoginWithFirebaseToken(
            string firebaseToken,
            CancellationToken token = default
        )
        {
            string url = $"{ApiConfig.BaseUrl}auth/login";

            byte[] rawResponse;

            LoginFirebaseRequest loginRequest = new() { FirebaseIdToken = firebaseToken };

            byte[] jsonRequest = JsonHelper.ToBytes(in loginRequest);

            try
            {
                rawResponse = await HttpClientUnity.PostAsyncBytes(
                    url: url,
                    data: jsonRequest,
                    timeoutSeconds: 5,
                    cancellationToken: token
                );
            }
            catch (UnityWebRequestException e)
            {
                if (e.ResponseCode != 404)
                {
                    PerformanceLog.LogError(
                        $"Error logging in user with Firebase token: {firebaseToken}\n"
                    );
                    return ApiResult<LoginData>.Fail("Network error occurred while logging in.");
                }

                LoginData newUserData = new() { IsNewUser = true };

                return ApiResult<LoginData>.Ok(newUserData);
            }
            catch (System.Exception)
            {
                return ApiResult<LoginData>.Fail("Network error occurred while logging in.");
            }

            using JsonDocument doc = JsonDocument.Parse(rawResponse);
            JsonElement root = doc.RootElement;

            ApiResponseView<LoginData> responseView = new(root);

            if (!responseView.Success)
            {
                return ApiResult<LoginData>.Fail(responseView.ErrorMessage);
            }

            return ApiResult<LoginData>.Ok(responseView.Data);
        }

        public async UniTask<ApiResult<LoginData>> LoginWithCredentials(
            string email,
            string password,
            CancellationToken token = default
        )
        {
            string url =
                "https://identitytoolkit.googleapis.com/v1/accounts:signInWithPassword?key=AIzaSyCguAf29FXSGYB73ZPNb0uCBBdymzSrerc";

            byte[] rawResponse;

            FirebaseRequest request = new()
            {
                Email = email,
                Password = password,
                ReturnSecureToken = true,
            };

            byte[] jsonRequest = JsonHelper.ToBytes(in request);

            try
            {
                rawResponse = await HttpClientUnity.PostAsyncBytes(
                    url: url,
                    data: jsonRequest,
                    timeoutSeconds: 5,
                    cancellationToken: token
                );
            }
            catch (UnityWebRequestException e)
            {
                if (e.ResponseCode != 400)
                    return ApiResult<LoginData>.Fail("NET_ERR_LOGIN_MAIL_CREDENTIALS");

                using JsonDocument errorDoc = JsonDocument.Parse(e.Text);
                JsonElement errorRoot = errorDoc.RootElement;

                if (!errorRoot.TryGetProperty("error", out var errorElement))
                {
                    return ApiResult<LoginData>.Fail("NET_ERR_LOGIN_MAIL_CREDENTIALS");
                }

                return ApiResult<LoginData>.Fail(errorElement.GetProperty("message").GetString());
            }

            using JsonDocument doc = JsonDocument.Parse(rawResponse);
            JsonElement root = doc.RootElement;

            if (!root.TryGetProperty("idToken", out var dataElement))
            {
                return ApiResult<LoginData>.Fail("NET_ERR_LOGIN_MAIL_CREDENTIALS");
            }

            ApiResult<LoginData> result = await LoginWithFirebaseToken(
                dataElement.GetString(),
                token
            );

            if (!result.Success)
            {
                return ApiResult<LoginData>.Fail(result.Message);
            }

            return ApiResult<LoginData>.Ok(result.Data);
        }

        public async UniTask<ApiResult> UpdateUserRole(
            string userId,
            UserRole newRole,
            CancellationToken token = default
        )
        {
            if (newRole == UserRole.Admin)
            {
                return ApiResult.Fail("Cannot assign Admin role through this method.");
            }

            string url = $"{ApiConfig.BaseUrl}/users/{userId}/role";

            byte[] rawResponse;

            UpdateUserRoleRequest requestData = new() { Role = newRole };

            byte[] jsonRequest = JsonHelper.ToBytes(requestData);

            try
            {
                rawResponse = await HttpClientUnity.PatchAsyncBytes(
                    url: url,
                    data: jsonRequest,
                    timeoutSeconds: 5,
                    cancellationToken: token
                );
            }
            catch (System.Exception)
            {
                return ApiResult.Fail("Network error occurred while updating user role.");
            }

            using JsonDocument doc = JsonDocument.Parse(rawResponse);
            JsonElement root = doc.RootElement;

            ApiResponseView responseView = new(root);

            if (!responseView.Success)
            {
                return ApiResult.Fail(responseView.ErrorMessage);
            }

            return ApiResult.Ok();
        }

        public async UniTask<ApiResult<ChildListItemDTO[]>> GetUserChildren(
            string userId,
            int centerId = -1,
            CancellationToken token = default
        )
        {
            string url;

            if (centerId != -1)
            {
                url = $"{ChildrenURL}/user/{userId}/center/{centerId}";
            }
            else
            {
                url = $"{ChildrenURL}/user/{userId}";
            }

            byte[] rawResponse;

            try
            {
                rawResponse = await HttpClientUnity.GetAsyncBytes(
                    url: url,
                    timeoutSeconds: 5,
                    cancellationToken: token
                );
            }
            catch (System.Exception)
            {
                return ApiResult<ChildListItemDTO[]>.Fail(
                    "Network error occurred while fetching activities."
                );
            }

            using JsonDocument doc = JsonDocument.Parse(rawResponse);
            JsonElement root = doc.RootElement;

            ApiResponseView<ChildListItemDTO[]> responseView = new(root);

            if (!responseView.Success)
            {
                return ApiResult<ChildListItemDTO[]>.Fail(responseView.ErrorMessage);
            }

            return ApiResult<ChildListItemDTO[]>.Ok(responseView.Data);
        }

        public async UniTask<ApiResult> RegisterChild(
            CreateChildDTO childCreateDTO,
            CancellationToken token = default
        )
        {
            string url = ChildrenURL;

            byte[] rawResponse;

            byte[] jsonRequest = JsonHelper.ToBytes(childCreateDTO);

            try
            {
                rawResponse = await HttpClientUnity.PostAsyncBytes(
                    url: url,
                    data: jsonRequest,
                    timeoutSeconds: 5,
                    cancellationToken: token
                );
            }
            catch (System.Exception e)
            {
                PerformanceLog.LogError(
                    $"Error registering child: {e.Message}, URL: {url}, Payload: {childCreateDTO}"
                );

                return ApiResult.Fail("Network error occurred while registering child.");
            }

            using JsonDocument doc = JsonDocument.Parse(rawResponse);
            JsonElement root = doc.RootElement;

            ApiResponseView<RegisterChildResponse> responseView = new(root);

            if (!responseView.Success)
            {
                return ApiResult.Fail(responseView.ErrorMessage);
            }

            string childId = responseView.Data.Id;

            PerformanceLog.Log(
                $"Child registered successfully: {responseView.Data.Id}, Name: {childCreateDTO.FirstName} {childCreateDTO.LastName}"
            );

            // Después de crear el niño se crean sus primeros niveles. Si no se
            // pueden crear (p. ej. edad sin home discovery), el niño se da de
            // baja para que no quede uno sin niveles: al volver atrás y
            // repetir el alta se creaba un segundo niño y el primero no
            // cargaba el mapa.
            ApiResult plans = await CreateInitialPlans(childId, childCreateDTO.UserId, token);

            if (!plans.Success)
            {
                await DeactivateChild(childId);

                return ApiResult.Fail(InitialPlansFailedMessage);
            }

            return ApiResult.Ok();
        }

        public static string InitialPlansFailedMessage =>
            UiLanguage.Text(
                "No hemos podido preparar los niveles para este niño o niña. Revisa la fecha de nacimiento (debe tener entre 3 y 6 años) e inténtalo de nuevo.",
                "No hem pogut preparar els nivells per a aquest infant. Revisa la data de naixement (ha de tenir entre 3 i 6 anys) i torna-ho a provar."
            );

        /// <summary>Baja lógica del niño (DELETE /children/{id}).</summary>
        private async UniTask DeactivateChild(string childId)
        {
            try
            {
                await HttpClientUnity.DeleteAsyncBytes(url: ChildrenURL + childId, timeoutSeconds: 5);
                PerformanceLog.Log($"Child {childId} deactivated: initial plans could not be created");
            }
            catch (System.Exception e)
            {
                PerformanceLog.LogError($"Error deactivating child {childId}: {e.Message}");
            }
        }

        /// <summary>
        /// Pide al backend los primeros niveles del niño y los crea. También
        /// sirve para un niño ya creado que se quedó sin ningún nivel.
        /// </summary>
        public async UniTask<ApiResult> CreateInitialPlans(
            string childId,
            string assignedById,
            CancellationToken token = default
        )
        {
            byte[] rawResponse;

            string url =
                $"{ApiConfig.BaseUrl}/segment-levels/generate-initial-level-params?child_id={childId}";

            try
            {
                rawResponse = await HttpClientUnity.GetAsyncBytes(
                    url: url,
                    timeoutSeconds: 5,
                    cancellationToken: token
                );
            }
            // catch (UnityWebRequestException e) when (e.ResponseCode >= 400)
            // {
            //     // Errores de Policy: 404 / 409 con error_code (antes 400 genérico).
            //     ApiError error = ApiError.From(e);
            //
            //     if (error.MeansReloadPlans)
            //     {
            //         // POLICY_CURRICULUM_ALREADY_STARTED / HOME_DISCOVERY_IN_PROGRESS:
            //         // el niño ya tiene ruta; el mapa cargará sus planes.
            //         PerformanceLog.LogWarning($"generate-initial-level-params: {error}");
            //         return ApiResult.Ok();
            //     }
            //
            //     PerformanceLog.LogError(
            //         $"Error generating initial level params for child {childId}: {error}, URL: {url}"
            //     );
            //     return ApiResult.Fail(error);
            // }
            catch (System.Exception e)
            {
                PerformanceLog.LogError(
                    $"Error generating initial level params for child {childId}: {e.Message}, URL: {url}"
                );
                return ApiResult.Fail(
                    "Network error occurred while generating initial level parameters."
                );
            }

            using JsonDocument planDoc = JsonDocument.Parse(rawResponse);
            JsonElement planRoot = planDoc.RootElement;

            ApiResponseView<LearningRateData> planResponseView = new(planRoot);

            if (!planResponseView.Success)
            {
                return ApiResult.Fail(planResponseView.ErrorMessage);
            }

            PerformanceLog.Log(
                $"Initial level parameters generated successfully for child: {childId}"
            );

            TherapyPlanBulkData data = new()
            {
                ChildId = childId,
                AssignedById = assignedById,
                Levels = planResponseView.Data.Levels,
            };

            LearningRateService service = new();

            ApiResult resultCreate = await service.CreateTherapyPlanBulk(data);

            if (!resultCreate.Success)
            {
                // HOME_DISCOVERY_ALREADY_STARTED: otro cliente ya inició la ruta.
                if (resultCreate.Error is { MeansReloadPlans: true })
                {
                    return ApiResult.Ok();
                }

                // 409 de Policy pinning / 422 HOME_DISCOVERY_*: ya registrado, sin reintento.
                return resultCreate.Error is { } error
                    ? ApiResult.Fail(error)
                    : ApiResult.Fail(resultCreate.Message);
            }

            PerformanceLog.Log(
                $"Therapy plan created successfully for child: {childId}"
            );

            return ApiResult.Ok();
        }

        public async UniTask<ApiResult<CenterDTO[]>> GetCenters(
            string userId,
            CancellationToken token = default
        )
        {
            string url = $"{ApiConfig.BaseUrl}/centers/user/{userId}";

            byte[] rawResponse;

            try
            {
                rawResponse = await HttpClientUnity.GetAsyncBytes(
                    url: url,
                    timeoutSeconds: 5,
                    cancellationToken: token
                );
            }
            catch (System.Exception e)
            {
                PerformanceLog.LogError(
                    $"Error fetching centers for user {userId}: {e.Message}, URL: {url}"
                );
                return ApiResult<CenterDTO[]>.Fail(
                    "Network error occurred while fetching centers."
                );
            }

            using JsonDocument doc = JsonDocument.Parse(rawResponse);

            JsonElement root = doc.RootElement;

            ApiResponseView<CenterDTO[]> responseView = new(root);

            if (!responseView.Success)
            {
                return ApiResult<CenterDTO[]>.Fail(responseView.ErrorMessage);
            }

            return ApiResult<CenterDTO[]>.Ok(responseView.Data);
        }
    }
}
