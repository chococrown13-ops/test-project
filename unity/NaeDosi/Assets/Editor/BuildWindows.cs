using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// The PC build of 내 도시 더 크게: a Windows 64-bit program in a resizable window (starts full screen at the
/// monitor's size), saves as files in the user's AppData folder. Zipped to Builds/NaeDosi-Windows.zip.
/// </summary>
public static class BuildWindows
{
    public const string DIR = "Builds/Windows";

    [MenuItem("NaeDosi/Build Windows")]
    public static void Build()
    {
        PlayerSettings.companyName = "chococrown";
        PlayerSettings.productName = "내 도시 더 크게";
        PlayerSettings.runInBackground = true;
        PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
        PlayerSettings.defaultScreenWidth = 1600;
        PlayerSettings.defaultScreenHeight = 900;
        PlayerSettings.resizableWindow = true;
        PlayerSettings.allowFullscreenSwitch = true;
        PlayerSettings.visibleInBackground = true;
        PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
        var root = Path.GetFullPath(Path.Combine(Application.dataPath, "..", DIR));
        if (Directory.Exists(root)) Directory.Delete(root, true);
        var opts = new BuildPlayerOptions
        {
            scenes = new[] { "Assets/Scenes/SampleScene.unity" },
            locationPathName = Path.Combine(root, "NaeDosi.exe"),
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None,
        };
        var r = BuildPipeline.BuildPlayer(opts);
        Debug.Log($"BUILD {r.summary.result} {r.summary.totalSize / 1e6:0.0} MB {r.summary.totalTime}");
        if (Application.isBatchMode) EditorApplication.Exit(r.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded ? 0 : 1);
    }
}
