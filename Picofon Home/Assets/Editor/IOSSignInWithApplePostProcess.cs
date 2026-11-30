#if UNITY_IOS
using AppleAuth.Editor;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.iOS.Xcode;

/// <summary>
/// Añade la capacidad "Sign in with Apple" al proyecto de Xcode (entitlement
/// com.apple.developer.applesignin y AuthenticationServices.framework).
/// Con firma automática, Xcode la activa también en el App ID al archivar.
/// </summary>
public static class IOSSignInWithApplePostProcess
{
    [PostProcessBuild(110)]
    public static void OnPostProcessBuild(BuildTarget target, string buildPath)
    {
        if (target != BuildTarget.iOS)
        {
            return;
        }

        string projectPath = PBXProject.GetPBXProjectPath(buildPath);
        var project = new PBXProject();
        project.ReadFromFile(projectPath);

        var manager = new ProjectCapabilityManager(
            projectPath,
            "Entitlements.entitlements",
            null,
            project.GetUnityMainTargetGuid()
        );

        manager.AddSignInWithAppleWithCompatibility();
        manager.WriteToFile();
    }
}
#endif
