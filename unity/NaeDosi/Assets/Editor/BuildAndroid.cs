using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

/// <summary>
/// The phone app of 내 도시 더 크게: an APK to install directly (sideloading), signed with Unity's debug key.
/// ARM64 with IL2CPP (what Google Play and current phones want), turns with the phone, keeps the screen on.
/// </summary>
public static class BuildAndroid
{
    public const string OUT = "Builds/Android/naedosi.apk";

    [MenuItem("NaeDosi/Build Android APK")]
    public static void Build()
    {
        PlayerSettings.companyName = "chococrown";
        PlayerSettings.productName = "내 도시 더 크게";
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.naedosi.city");
        PlayerSettings.bundleVersion = "1.0";
        PlayerSettings.Android.bundleVersionCode = 1;
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.Android, ManagedStrippingLevel.Low);
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
        PlayerSettings.allowedAutorotateToPortrait = true;
        PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
        PlayerSettings.allowedAutorotateToLandscapeLeft = true;
        PlayerSettings.allowedAutorotateToLandscapeRight = true;
        PlayerSettings.Android.renderOutsideSafeArea = true;
        PlayerSettings.Android.startInFullscreen = true;
        PlayerSettings.runInBackground = false;
        EditorUserBuildSettings.buildAppBundle = false;
        var outPath = Path.GetFullPath(Path.Combine(Application.dataPath, "..", OUT));
        Directory.CreateDirectory(Path.GetDirectoryName(outPath));
        var opts = new BuildPlayerOptions
        {
            scenes = new[] { "Assets/Scenes/SampleScene.unity" },
            locationPathName = outPath,
            target = BuildTarget.Android,
            options = BuildOptions.None,
        };
        var r = BuildPipeline.BuildPlayer(opts);
        Debug.Log($"BUILD {r.summary.result} {r.summary.totalSize / 1e6:0.0} MB {r.summary.totalTime}");
        if (Application.isBatchMode) EditorApplication.Exit(r.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded ? 0 : 1);
    }
}
