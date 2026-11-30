using System;
using System.Linq;
using UnityEditor;
using UnityEditor.AddressableAssets.Settings;
using UnityEngine;

public class BuildScript
{
    public static void BuildAndroid()
    {
        PlayerSettings.Android.useCustomKeystore = false;

        EditorUserBuildSettings.SwitchActiveBuildTarget(
            BuildTargetGroup.Android,
            BuildTarget.Android
        );

        AddressableAssetSettings.BuildPlayerContent();

        BuildPlayerOptions options = new()
        {
            scenes = new[]
            {
                "Assets/Scenes/AuthScene.unity",
                "Assets/Scenes/MapPathScene.unity",
                "Assets/Scenes/Activities/BasketScene_J.unity",
                "Assets/Scenes/Activities/BasketScene_R.unity",
                "Assets/Scenes/Activities/BasketScene_S.unity",
            },

            locationPathName = "BUILD/Picofon.apk",
            target = BuildTarget.Android,
            options = BuildOptions.Development,
        };

        BuildPipeline.BuildPlayer(options);
    }
    /// <summary>
    /// AAB firmado para Google Play (BUILD/Picofon-<versión>-<código>.aab).
    /// Las contraseñas del keystore se leen de las variables de entorno
    /// KEYSTORE_PASS y KEYALIAS_PASS (tools/android/build_android.sh las carga
    /// de ~/.picofon/android-signing.env). Nunca se guardan en el proyecto.
    /// Uso: Unity -batchmode -quit -projectPath "Picofon Home" -executeMethod BuildScript.BuildAndroidRelease
    /// </summary>
    public static void BuildAndroidRelease()
    {
        string keystorePass = Environment.GetEnvironmentVariable("KEYSTORE_PASS");
        string keyaliasPass = Environment.GetEnvironmentVariable("KEYALIAS_PASS");

        // Si no hay contraseña propia del alias, se usa la del keystore (lo habitual).
        if (string.IsNullOrEmpty(keyaliasPass))
        {
            keyaliasPass = keystorePass;
        }

        if (string.IsNullOrEmpty(keystorePass) || string.IsNullOrEmpty(keyaliasPass))
        {
            Debug.LogError("BuildAndroidRelease: faltan KEYSTORE_PASS o KEYALIAS_PASS.");
            EditorApplication.Exit(1);
            return;
        }

        EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);

        PlayerSettings.Android.useCustomKeystore = true;
        PlayerSettings.Android.keystoreName = "Release/Keystore/picofon-release.keystore";
        PlayerSettings.Android.keyaliasName = "picofon";
        PlayerSettings.Android.keystorePass = keystorePass;
        PlayerSettings.Android.keyaliasPass = keyaliasPass;
        EditorUserBuildSettings.buildAppBundle = true;

        AndroidGradleTemplateFix.Apply();

        AddressableAssetSettings.BuildPlayerContent();

        string output =
            $"BUILD/Picofon-{PlayerSettings.bundleVersion}-{PlayerSettings.Android.bundleVersionCode}.aab";

        BuildPlayerOptions options = new()
        {
            scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
            locationPathName = output,
            target = BuildTarget.Android,
            options = BuildOptions.None,
        };

        var report = BuildPipeline.BuildPlayer(options);

        // Las contraseñas no se quedan en memoria del editor ni en disco.
        PlayerSettings.Android.keystorePass = string.Empty;
        PlayerSettings.Android.keyaliasPass = string.Empty;

        if (Application.isBatchMode && report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
        {
            EditorApplication.Exit(1);
        }
    }

    /// <summary>
    /// Genera el proyecto Xcode en Builds/iOS (fuera de Assets, ignorado por git).
    /// Usa las escenas activas de Build Settings. Con el argumento -iosSimulator
    /// se genera para el SDK de simulador; sin el, para dispositivo (App Store).
    /// Uso: Unity -batchmode -quit -projectPath "Picofon Home" -executeMethod BuildScript.BuildIOS [-iosSimulator]
    /// </summary>
    public static void BuildIOS()
    {
        bool simulator = Environment.GetCommandLineArgs().Contains("-iosSimulator");

        EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.iOS, BuildTarget.iOS);

        // El SDK y la arquitectura de simulador se fijan solo durante esta build y se
        // restauran al final, para que ProjectSettings quede siempre en DeviceSDK.
        iOSSdkVersion previousSdk = PlayerSettings.iOS.sdkVersion;
        AppleMobileArchitectureSimulator previousSimArch = PlayerSettings.iOS.simulatorSdkArchitecture;
        PlayerSettings.iOS.sdkVersion = simulator ? iOSSdkVersion.SimulatorSDK : iOSSdkVersion.DeviceSDK;
        if (simulator)
        {
            // Macs con Apple Silicon: el simulador necesita arm64.
            PlayerSettings.iOS.simulatorSdkArchitecture = AppleMobileArchitectureSimulator.ARM64;
        }

        AddressableAssetSettings.BuildPlayerContent();

        BuildPlayerOptions options = new()
        {
            scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
            locationPathName = simulator ? "Builds/iOS-Simulator" : "Builds/iOS",
            target = BuildTarget.iOS,
            options = BuildOptions.None,
        };

        var report = BuildPipeline.BuildPlayer(options);

        PlayerSettings.iOS.sdkVersion = previousSdk;
        PlayerSettings.iOS.simulatorSdkArchitecture = previousSimArch;
        AssetDatabase.SaveAssets();

        if (Application.isBatchMode && report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
        {
            EditorApplication.Exit(1);
        }
    }
}
