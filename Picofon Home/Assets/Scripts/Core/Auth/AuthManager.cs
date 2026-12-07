using Picofon.Core.Auth.Components;
using Picofon.Core.Auth.DTOs;
using Picofon.Core.Auth.Modals;
using Picofon.Core.Auth.Models.User;
using Picofon.Core.Auth.Services;
using Picofon.Core.Network;
using Picofon.Utils;

namespace Picofon.Core.Auth
{
    using System.Threading;
    using Cysharp.Threading.Tasks;
    using Firebase.Auth;
    using Google;
    using UnityEngine;
    using UnityEngine.Localization.Settings;
#if UNITY_IOS
    using System.Text;
    using AppleAuth;
    using AppleAuth.Enums;
    using AppleAuth.Extensions;
    using AppleAuth.Interfaces;
    using AppleAuth.Native;
#endif

    public struct InitializeData
    {
        public bool Initialized { get; set; }

        public bool FirebaseReady { get; set; }

        public bool FailedLogin { get; set; }

        public UserDataDTO CurrentUser { get; set; }
    }

    public class ChildDataDTO
    {
        public string Id { get; set; }

        public string FirstName { get; set; }

        public string LastName { get; set; }

        public string BirthDate { get; set; }
    }

    public class AuthManager : MonoBehaviour
    {
        private const string GoogleClientId =
            "1068789468608-otkna5ad1hgh9qqn0vt67630k67ri69r.apps.googleusercontent.com";

        private static InitializeData _initializeData;

        [SerializeField]
        private UIManager _uiManager;

        [SerializeField]
        private RectTransform _panel;

        public UserService UserService => _userService;

        public UserDataDTO CurrentUser => _initializeData.CurrentUser;

        public ChildDataDTO CurrentChild { get; private set; }

        public string NewUserFirebaseToken { get; internal set; }

        public bool IsNewUser { get; internal set; }

        private UserService _userService;

        private bool _existsConnection = false;

        public void Start()
        {
            BootAppProcess().Forget();
        }

        public void Logout()
        {
            FirebaseAuth.DefaultInstance.SignOut();
            GamePrefs.ClearAll();

            _initializeData = new InitializeData();

            _uiManager.ShowPanel(PanelEnum.Login);
        }

        /// <summary>
        /// "Eliminar cuenta": borra la cuenta en el backend (que también la borra
        /// de Firebase Auth) y, si va bien, cierra la sesión local y vuelve al login.
        /// Si la sesión del backend ha caducado y hay usuario de Firebase, la renueva
        /// una vez y reintenta.
        /// </summary>
        public async UniTask<bool> DeleteAccount()
        {
            // Sign in with Apple: se vuelve a pedir para obtener un authorization
            // code fresco (caduca en 5 min) con el que el backend revoca el acceso.
            string appleCode = await GetAppleAuthorizationCodeIfNeeded();

            ApiResult result = await UserService.DeleteAccount(appleCode);

            Debug.Log($"[DeleteAccount] Primer intento: success={result.Success} message={result.Message}");

            if (
                !result.Success
                && result.Message == UserService.DeleteAccountUnauthorized
                && FirebaseAuth.DefaultInstance.CurrentUser != null
            )
            {
                try
                {
                    string firebaseIdToken = await FirebaseAuth
                        .DefaultInstance.CurrentUser.TokenAsync(true)
                        .AsUniTask();

                    ApiResult<LoginData> login = await UserService.LoginWithFirebaseToken(
                        firebaseIdToken
                    );

                    Debug.Log($"[DeleteAccount] Sesión renovada: success={login.Success}");

                    if (login.Success && !login.Data.IsNewUser)
                    {
                        result = await UserService.DeleteAccount(appleCode);
                        Debug.Log($"[DeleteAccount] Reintento: success={result.Success} message={result.Message}");
                    }
                }
                catch (System.Exception e)
                {
                    PerformanceLog.LogError($"Error refreshing session to delete account: {e.Message}");
                }
            }

            if (!result.Success)
            {
                return false;
            }

            Logout();

            return true;
        }

#if UNITY_IOS
        private IAppleAuthManager _appleAuthManager;

        public void Update()
        {
            _appleAuthManager?.Update();
        }
#endif

        /// <summary>
        /// Si el usuario entró con Apple, pide de nuevo Sign in with Apple y
        /// devuelve el authorization code. En otro caso (o si Apple falla), null.
        /// Si el usuario cancela, lanza OperationCanceledException.
        /// </summary>
        private async UniTask<string> GetAppleAuthorizationCodeIfNeeded()
        {
#if UNITY_IOS
            FirebaseUser firebaseUser = FirebaseAuth.DefaultInstance.CurrentUser;

            if (firebaseUser == null || !AppleAuthManager.IsCurrentPlatformSupported)
            {
                return null;
            }

            bool isAppleUser = false;

            foreach (IUserInfo info in firebaseUser.ProviderData)
            {
                if (info.ProviderId == "apple.com")
                {
                    isAppleUser = true;
                    break;
                }
            }

            if (!isAppleUser)
            {
                return null;
            }

            _appleAuthManager ??= new AppleAuthManager(new PayloadDeserializer());

            var completion = new UniTaskCompletionSource<ICredential>();

            _appleAuthManager.LoginWithAppleId(
                new AppleAuthLoginArgs(LoginOptions.None),
                credential => completion.TrySetResult(credential),
                error =>
                {
                    // Cancelar en la hoja de Apple detiene el borrado de la cuenta.
                    if (error.GetAuthorizationErrorCode() == AuthorizationErrorCode.Canceled)
                    {
                        completion.TrySetCanceled();
                        return;
                    }

                    completion.TrySetException(new System.Exception(error?.ToString()));
                }
            );

            try
            {
                ICredential credential = await completion.Task;

                if (credential is IAppleIDCredential appleId && appleId.AuthorizationCode != null)
                {
                    return Encoding.UTF8.GetString(appleId.AuthorizationCode);
                }
            }
            catch (System.OperationCanceledException)
            {
                throw;
            }
            catch (System.Exception e)
            {
                // Un fallo de Apple (no una cancelación) no impide borrar la cuenta.
                PerformanceLog.LogError($"[DeleteAccount] Apple re-auth failed: {e.Message}");
            }

            return null;
#else
            await UniTask.CompletedTask;
            return null;
#endif
        }

        public void SetCurrentUser(UserModel user)
        {
            _initializeData.CurrentUser = new()
            {
                Id = user.Id,
                Email = user.Email,
                Username = user.FirstName,
                ProfileComplete = user.ProfileCompleted,
                Role = user.Role,
                LegalAccepted = user.LegalAccepted,
            };
        }

        public void SetCurrentChild(ChildDataDTO child)
        {
            PerformanceLog.Log(
                $"Setting current child: {child.Id}, {child.FirstName} {child.LastName}"
            );

            CurrentChild = new()
            {
                Id = child.Id,
                FirstName = child.FirstName,
                LastName = child.LastName,
                BirthDate = child.BirthDate,
            };
        }

        public void HandleDebugMenu(DebugMenuResult result)
        {
            GamePrefs.DebugMode = true;

            UserDataDTO user;

            switch (result)
            {
                case DebugMenuResult.Children:
                    user = new()
                    {
                        Id = "noXJSkWJnCW5iSEu32n5Kvofq5a2",
                        // Id = "vraMinvYwmcaiaTuVgSxrBCNMA93",
                        Email = "test@gmail.com",
                        Username = "Debug User",
                        Role = UserRole.Parent,
                        ProfileComplete = true,
                    };

                    _initializeData.CurrentUser = user;

                    _uiManager.ShowPanel(PanelEnum.Children);

                    break;
                case DebugMenuResult.Map:

                    UnityEngine.SceneManagement.SceneManager.LoadScene("MapPathScene");

                    // Prueba().Forget();

                    break;
                default:
                    break;
            }
        }

        private async UniTaskVoid Prueba()
        {
            // Metodo usado para pruebas de desarrollo, se puede eliminar en el futuro

            UserService userService = UserService;

            // CreateChildDTO _childData = new()
            // {
            //     FirstName = "Test",
            //     LastName = "Child",
            //     BirthDate = "2023-03-30",
            //     Disorder = "NONE",
            //     CenterId = 2,
            //     IsAiPersonalizationEnabled = true,
            //     LanguagePreference = 1,
            //     UserId = "noXJSkWJnCW5iSEu32n5Kvofq5a2",
            //     Relationship = UserRole.Parent,
            // };

            ApiResult<ChildListItemDTO[]> result = await userService.GetUserChildren(
                "noXJSkWJnCW5iSEu32n5Kvofq5a2"
            );

            foreach (ChildListItemDTO child in result.Data)
            {
                Debug.Log($"Child: {child.Id}, {child.FirstName} ");
            }
        }

        private async UniTask InitializeApp()
        {
            _initializeData = new InitializeData { Initialized = true };

#if !UNITY_IOS
            GoogleSignIn.Configuration = new GoogleSignInConfiguration
            {
                WebClientId = GoogleClientId,
                RequestIdToken = true,
                RequestEmail = true,
            };
#endif

            // El idioma guardado manda sobre el que elige Localization al
            // arrancar. Sin idioma guardado se queda el de arranque (castellano).
            await LocalizationSettings.InitializationOperation;

            if (PlayerPrefs.HasKey(nameof(GamePrefs.PreferredLanguage)))
            {
                GamePrefs.ApplyLocale(GamePrefs.PreferredLanguage);
            }

            if (Application.isEditor)
            {
                return;
            }

            CancellationToken ct = this.GetCancellationTokenOnDestroy();

            _initializeData.FirebaseReady = await CheckFirebaseDependencies(ct);

            if (!_initializeData.FirebaseReady)
            {
                return;
            }

            await UniTask.WaitForSeconds(1f);

            FirebaseAuth firebaseInstance = FirebaseAuth.DefaultInstance;

            if (firebaseInstance.CurrentUser == null)
            {
                return;
            }

            string firebaseIdToken = await firebaseInstance
                .CurrentUser.TokenAsync(false)
                .AsUniTask()
                .AttachExternalCancellation(ct);

            ApiResult<LoginData> result = await UserService.LoginWithFirebaseToken(firebaseIdToken);

            if (!result.Success)
            {
                _initializeData.FailedLogin = true;
                return;
            }

            UserModel user = result.Data.User;

            _initializeData.CurrentUser = new UserDataDTO
            {
                Id = user.Id,
                Email = user.Email,
                Username = user.FirstName,
                Role = user.Role,
                ProfileComplete = user.ProfileCompleted,
                LegalAccepted = user.LegalAccepted,
            };
        }

        private async UniTaskVoid CheckAppState()
        {
            if (!_existsConnection)
            {
                _ = _uiManager.ShowModal(
                    new ModalData
                    {
                        Title = "Error",
                        Message =
                            "No internet connection detected. Please check your connection and try again, or you can use the app in debug mode.",
                        Panel = _panel,
                    }
                );
                return;
            }

            if (Application.isEditor)
            {
                _uiManager.ShowPanel(PanelEnum.Login, animate: false);
                return;
            }

            if (!_initializeData.FirebaseReady)
            {
                await _uiManager.ShowModal(
                    new ModalData
                    {
                        Title = "Error",
                        Message =
                            "Failed to initialize Firebase services. Please check your internet connection and try again, or you can use the app in debug mode.",
                        Panel = _panel,
                    }
                );

                Application.Quit();
            }

            if (_initializeData.FailedLogin)
            {
                await _uiManager.ShowModal(
                    new ModalData
                    {
                        Title = "Error",
                        Message =
                            "Failed to log in with existing session. Please try logging in again, or you can use the app in debug mode.",
                        Panel = _panel,
                    }
                );

                Logout();
                return;
            }

            if (_initializeData.CurrentUser == null)
            {
                ShowPanel(PanelEnum.Login);
                return;
            }

            if (!_initializeData.CurrentUser.LegalAccepted)
            {
                ShowPanel(PanelEnum.Disclaimer);
                return;
            }

            if (_initializeData.CurrentUser.Role == UserRole.Invited)
            {
                ShowPanel(PanelEnum.Role);
                return;
            }

            ShowPanel(PanelEnum.Children);
        }

        private void ShowPanel(PanelEnum panel)
        {
            _uiManager.ShowPanel(panel, animate: false);
        }

        private async UniTaskVoid BootAppProcess()
        {
            _uiManager.ShowLoading(LoadingEnum.Boot);

            _existsConnection = await ApiConfig.Ping();

            await UniTask.WaitForSeconds(1f);

            if (!_existsConnection)
            {
                _ = CheckAppState();

                Logout();

                return;
            }

            _userService = new UserService();

            if (!_initializeData.Initialized)
            {
                await InitializeApp();
            }

            _uiManager.HideLoading(LoadingEnum.Boot);

            _ = CheckAppState();
        }

        private async UniTask<bool> CheckFirebaseDependencies(CancellationToken ct)
        {
            FirebaseService firebaseService = new();

            bool success = await firebaseService.RunAsync(ct);

            if (!success)
            {
                PerformanceLog.LogError("Firebase failed to initialize.");
                return false;
            }

            return true;
        }
    }
}
