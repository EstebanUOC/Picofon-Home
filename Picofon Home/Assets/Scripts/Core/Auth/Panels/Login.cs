using Picofon.Core.Auth.Components;
using Picofon.Core.Auth.Models.User;
using Picofon.Core.Auth.Services;
using Picofon.Core.Network;
using Picofon.Utils;

namespace Picofon.Core.Auth.Panels
{
    using System;
    using Cysharp.Threading.Tasks;
    using Firebase.Auth;
    using Google;
    using UnityEngine;
#if UNITY_IOS
    using System.Security.Cryptography;
    using System.Text;
    using AppleAuth;
    using AppleAuth.Enums;
    using AppleAuth.Interfaces;
    using AppleAuth.Native;
    using TMPro;
    using UnityEngine.Localization.Settings;
    using UnityEngine.UI;
#endif

    public class Login : MonoBehaviour
    {
        [SerializeField]
        public UIManager _uiManager;

        [SerializeField]
        public AuthManager _authManager;

        [SerializeField]
        public RectTransform _contentPanel;

        [SerializeField]
        private SimpleButton _optionsButton;

        [Space]
        [SerializeField]
        private CustomButtonLoading _loginButton;

        [SerializeField]
        private CustomButton _loginMailButton;

        [SerializeField]
        private CustomButton _debugButton;

        private RectTransform _panel;

#if UNITY_IOS
        private IAppleAuthManager _appleAuthManager;
#endif

        public void Start()
        {
            _panel = GetComponent<RectTransform>();

            _optionsButton.OnClick += ShowOptions;

            _loginMailButton.OnClick += () => _uiManager.ShowPanel(PanelEnum.RegisterParent);

            _debugButton.OnClick += ShowDebugMenu;

            if (!Debug.isDebugBuild)
            {
                _contentPanel.sizeDelta = new Vector2(_contentPanel.sizeDelta.x, 700);
                _debugButton.gameObject.SetActive(false);
            }

#if UNITY_IOS
            // iOS: el botón de Google se reutiliza como "Continuar con Apple"
            // (Sign in with Apple). Correo y contraseña siguen igual.
            SetUpAppleButton();
            return;
#else
            if (Application.isEditor)
            {
                _loginButton.Interactable = false;
                return;
            }
#endif

            _loginButton.OnClick += AuthenticateWithGoogle;
        }

#if UNITY_IOS
        public void Update()
        {
            // El plugin de Apple procesa sus callbacks en el hilo principal.
            _appleAuthManager?.Update();
        }

        private void SetUpAppleButton()
        {
            if (!AppleAuthManager.IsCurrentPlatformSupported)
            {
                _loginButton.gameObject.SetActive(false);
                return;
            }

            _appleAuthManager = new AppleAuthManager(new PayloadDeserializer());

            bool catalan = LocalizationSettings.SelectedLocale != null
                && LocalizationSettings.SelectedLocale.Identifier.Code.StartsWith("ca");

            // El texto del botón venía localizado ("Continúa con Google"): se quita la
            // localización para que no lo vuelva a escribir al cargar el idioma.
            foreach (
                UnityEngine.Localization.Components.LocalizeStringEvent localized in _loginButton.GetComponentsInChildren<UnityEngine.Localization.Components.LocalizeStringEvent>(true)
            )
            {
                localized.enabled = false;
            }

            foreach (TMP_Text text in _loginButton.GetComponentsInChildren<TMP_Text>(true))
            {
                text.SetText(catalan ? "Continua amb Apple" : "Continuar con Apple");
            }

            // Icono: logo oficial de Apple en Resources/Images/Auth/Icons/apple.
            // Si no está, se oculta el de Google y queda solo el texto.
            Sprite appleLogo = Resources.Load<Sprite>("Images/Auth/Icons/apple");

            foreach (Image image in _loginButton.GetComponentsInChildren<Image>(true))
            {
                if (image.sprite == null || !image.sprite.name.ToLowerInvariant().Contains("google"))
                {
                    continue;
                }

                if (appleLogo != null)
                {
                    image.sprite = appleLogo;
                }
                else
                {
                    image.gameObject.SetActive(false);
                }
            }

            _loginButton.OnClick += AuthenticateWithApple;
        }

        private void AuthenticateWithApple()
        {
            AuthenticateWithAppleAsync().Forget();
        }

        private async UniTaskVoid AuthenticateWithAppleAsync()
        {
            // Firebase exige un nonce: a Apple se le pasa su SHA-256 y a Firebase el original.
            string rawNonce = GenerateNonce();

            var completion = new UniTaskCompletionSource<ICredential>();

            _appleAuthManager.LoginWithAppleId(
                new AppleAuthLoginArgs(
                    LoginOptions.IncludeEmail | LoginOptions.IncludeFullName,
                    Sha256(rawNonce)
                ),
                credential => completion.TrySetResult(credential),
                error => completion.TrySetException(new Exception(error?.ToString()))
            );

            ICredential appleCredential;

            try
            {
                appleCredential = await completion.Task;
            }
            catch (Exception e)
            {
                // Cancelar en la hoja de Apple también llega aquí: entonces no se avisa.
                PerformanceLog.LogError("<DEBUG> Apple sign-in failed, Error: " + e.Message);
                _loginButton.EndLoading();

                if (!e.Message.Contains("1001"))
                {
                    ShowLoginError("Apple: " + e.Message);
                }

                return;
            }

            if (appleCredential is not IAppleIDCredential appleIdCredential
                || appleIdCredential.IdentityToken == null)
            {
                PerformanceLog.LogError("<DEBUG> Apple sign-in returned no identity token");
                _loginButton.EndLoading();
                ShowLoginError("Apple: sin identity token");
                return;
            }

            string identityToken = Encoding.UTF8.GetString(appleIdCredential.IdentityToken);

            // Firebase necesita también el authorization code (como "access token");
            // sin él responde "Invalid OAuth response from apple.com".
            string authorizationCode = appleIdCredential.AuthorizationCode != null
                ? Encoding.UTF8.GetString(appleIdCredential.AuthorizationCode)
                : null;

            Credential credential = OAuthProvider.GetCredential(
                "apple.com",
                identityToken,
                rawNonce,
                authorizationCode
            );

            await SignInWithFirebaseCredentialAsync(credential);
        }

        private void ShowLoginError(string detail)
        {
            ModalData modalData = new()
            {
                Title = "Error",
                Message = UiLanguage.Text(
                    $"No se ha podido iniciar sesión. Inténtalo de nuevo.\n({detail})",
                    $"No s'ha pogut iniciar la sessió. Torna-ho a provar.\n({detail})"
                ),
                Panel = _panel,
            };

            _uiManager.ShowModal(modalData).Forget();
        }

        private static string GenerateNonce(int length = 32)
        {
            const string charset = "0123456789ABCDEFGHIJKLMNOPQRSTUVXYZabcdefghijklmnopqrstuvwxyz-._";

            byte[] bytes = new byte[length];
            using (RandomNumberGenerator rng = RandomNumberGenerator.Create())
            {
                rng.GetBytes(bytes);
            }

            var builder = new StringBuilder(length);
            foreach (byte b in bytes)
            {
                builder.Append(charset[b % charset.Length]);
            }

            return builder.ToString();
        }

        private static string Sha256(string input)
        {
            using SHA256 sha = SHA256.Create();
            byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(input));

            var builder = new StringBuilder(hash.Length * 2);
            foreach (byte b in hash)
            {
                builder.Append(b.ToString("x2"));
            }

            return builder.ToString();
        }
#endif

        private void OnLoginSuccess(UserModel user)
        {
            _authManager.SetCurrentUser(user);
            _loginButton.EndLoading();

            if (!user.LegalAccepted)
            {
                _uiManager.ShowPanel(PanelEnum.Disclaimer);
                return;
            }

            if (user.Role == UserRole.Invited)
            {
                _uiManager.ShowPanel(PanelEnum.Role);
                return;
            }

            _uiManager.ShowPanel(PanelEnum.Children);
        }

        private async UniTaskVoid AuthenticateWithGoogleAsync()
        {
            GoogleSignIn googleInstance = GoogleSignIn.DefaultInstance;

            googleInstance.SignOut();

            GoogleSignInUser googleUser;

            try
            {
                googleUser = await googleInstance.SignIn().AsUniTask();
            }
            catch (Exception e)
            {
                PerformanceLog.LogError("<DEBUG> Google sign-in failed, Error: " + e.Message);
                return;
            }

            string googleIdToken = googleUser.IdToken;
            Credential credential = GoogleAuthProvider.GetCredential(googleIdToken, null);

            await SignInWithFirebaseCredentialAsync(credential);
        }

        /// <summary>
        /// Común a Google y Apple: entra en Firebase con la credencial del
        /// proveedor y hace login en el backend con el ID token de Firebase.
        /// </summary>
        private async UniTask SignInWithFirebaseCredentialAsync(Credential credential)
        {
            FirebaseAuth firebaseInstance = FirebaseAuth.DefaultInstance;

            FirebaseUser firebaseUser;

            try
            {
                firebaseUser = await firebaseInstance
                    .SignInWithCredentialAsync(credential)
                    .AsUniTask();
            }
            catch (Exception e)
            {
                PerformanceLog.LogError(
                    "<DEBUG> Firebase authentication failed, Error: " + e.Message
                );
                _loginButton.EndLoading();
#if UNITY_IOS
                ShowLoginError("Firebase: " + e.Message);
#endif
                return;
            }

            string firebaseIdToken;

            try
            {
                firebaseIdToken = await firebaseUser.TokenAsync(true).AsUniTask();
            }
            catch (Exception e)
            {
                PerformanceLog.LogError(
                    "<DEBUG> Failed to retrieve Firebase ID token, Error: " + e.Message
                );
                _loginButton.EndLoading();
                return;
            }

            ApiResult<LoginData> result = await _authManager.UserService.LoginWithFirebaseToken(
                firebaseIdToken
            );

            if (!result.Success)
            {
                ModalData modalData = new()
                {
                    Title = "Error",
                    Message = "Could not log in. Please try again later.",
                    Panel = _panel,
                };

                _loginButton.EndLoading();

                await _uiManager.ShowModal(modalData);

                return;
            }

            if (result.Data.IsNewUser)
            {
                _authManager.IsNewUser = true;

                _authManager.NewUserFirebaseToken = firebaseIdToken;

                _loginButton.EndLoading();

                _uiManager.ShowPanel(PanelEnum.Role);

                return;
            }

            _authManager.IsNewUser = false;

            if (result.Data.User.Role == UserRole.Therapist && !result.Data.User.ProfileCompleted)
            {
                ModalData modalData = new()
                {
                    Title = "Profile Incomplete",
                    Message =
                        "Your profile is incomplete. Please complete your profile in the web portal to access the app.",
                    Panel = _panel,
                };

                _loginButton.EndLoading();

                await _uiManager.ShowModal(modalData);

                _authManager.Logout();
                return;
            }

            _loginButton.EndLoading();

            OnLoginSuccess(result.Data.User);
        }

        private void AuthenticateWithGoogle()
        {
            AuthenticateWithGoogleAsync().Forget();
        }

        private void ShowOptions()
        {
            _uiManager.ShowModal(_panel, ModalEnum.Options);
        }

        private void ShowDebugMenu()
        {
            _uiManager.ShowModal(_panel, ModalEnum.DebugMenu);
        }
    }
}
