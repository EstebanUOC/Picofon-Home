using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// El resolver de Google (EDM4U) a veces regenera settingsTemplate.gradle con
/// la ruta Assets/GoogleSignIn/Editor/m2repository, y entonces el botón de
/// Google falla en Android. La ruta buena es Assets/GeneratedLocalRepo/...
/// Antes de cada build de Android se corrige sola (antes se hacía a mano).
/// </summary>
public class AndroidGradleTemplateFix : IPreprocessBuildWithReport
{
    private const string TemplatePath = "Assets/Plugins/Android/settingsTemplate.gradle";
    private const string WrongPath = "\"/Assets/GoogleSignIn/Editor/m2repository\"";
    private const string RightPath = "\"/Assets/GeneratedLocalRepo/GoogleSignIn/Editor/m2repository\"";

    public int callbackOrder => 0;

    public void OnPreprocessBuild(BuildReport report)
    {
        if (report.summary.platform == BuildTarget.Android)
        {
            Apply();
        }
    }

    public static void Apply()
    {
        if (!File.Exists(TemplatePath))
        {
            return;
        }

        string text = File.ReadAllText(TemplatePath);

        if (!text.Contains(WrongPath))
        {
            return;
        }

        File.WriteAllText(TemplatePath, text.Replace(WrongPath, RightPath));
        Debug.Log("[AndroidGradleTemplateFix] settingsTemplate.gradle corregido (GoogleSignIn m2repository).");
    }
}
