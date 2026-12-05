#if UNITY_EDITOR
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Ssuksuk.EditorTools
{
    /// <summary>
    /// The permanent-realm prototype: makes its (empty) scene, which IdleUi fills at start, and builds the portrait APK.
    /// Menu: 셋모아 쑥쑥 / 방치형 장면 만들기, 방치형 APK 빌드.
    /// </summary>
    public static class IdleBuild
    {
        public const string Scene = "Assets/Scenes/Idle.unity";
        public const string Apk = "Builds/Android/setmoa.apk";

        const string RpPath = "Assets/Idle/Render/IdleRP.asset", RendererPath = "Assets/Idle/Render/IdleRenderer.asset";

        /// <summary>
        /// The idle game draws only UI, so it builds with its own bare URP asset (no SSAO or other renderer features):
        /// the shared one's SSAO feature loses its shaders when only this scene is built, and the player then draws nothing.
        /// Returns what to put back afterwards.
        /// </summary>
        static (RenderPipelineAsset def, RenderPipelineAsset[] quality) UseIdlePipeline()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Idle/Render")) AssetDatabase.CreateFolder("Assets/Idle", "Render");
            var rp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(RpPath);
            if (rp == null)
            {
                var data = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(data, RendererPath);
                rp = UniversalRenderPipelineAsset.Create(data);
                rp.supportsHDR = false; rp.msaaSampleCount = 1; rp.shadowDistance = 0;
                AssetDatabase.CreateAsset(rp, RpPath);
                AssetDatabase.SaveAssets();
            }
            var before = (GraphicsSettings.defaultRenderPipeline, new RenderPipelineAsset[QualitySettings.count]);
            for (int i = 0; i < QualitySettings.count; i++)
            {
                before.Item2[i] = QualitySettings.GetRenderPipelineAssetAt(i);
                QualitySettings.SetQualityLevel(i, false); QualitySettings.renderPipeline = rp;
            }
            GraphicsSettings.defaultRenderPipeline = rp;
            return before;
        }

        static void Restore((RenderPipelineAsset def, RenderPipelineAsset[] quality) b)
        {
            for (int i = 0; i < b.quality.Length; i++) { QualitySettings.SetQualityLevel(i, false); QualitySettings.renderPipeline = b.quality[i]; }
            GraphicsSettings.defaultRenderPipeline = b.def;
            AssetDatabase.SaveAssets();
        }

        static UnityEditor.Build.Reporting.BuildReport Build(BuildPlayerOptions o)
        {
            var before = UseIdlePipeline();
            try { return BuildPipeline.BuildPlayer(o); }
            finally { Restore(before); }
        }

        [MenuItem("셋모아 쑥쑥/방치형 장면 만들기")]
        public static void MakeScene()
        {
            if (!File.Exists(Scene))
            {
                var s = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var cam = new GameObject("Main Camera").AddComponent<Camera>();
                cam.tag = "MainCamera"; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color32(255, 247, 234, 255); cam.cullingMask = 0;
                EditorSceneManager.SaveScene(s, Scene);
            }
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(Scene, true) };
            AssetDatabase.SaveAssets();
            Debug.Log("IDLE SCENE READY");
        }

        [MenuItem("셋모아 쑥쑥/방치형 APK 빌드")]
        public static void BuildAndroid()
        {
            MakeScene();
            PlayerSettings.companyName = "chococrown";
            PlayerSettings.productName = "셋모아 쑥쑥";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.setmoa.ssuksuk");
            PlayerSettings.bundleVersion = "0.1";
            PlayerSettings.Android.bundleVersionCode = 1;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.Android.renderOutsideSafeArea = true;
            PlayerSettings.Android.startInFullscreen = true;
            EditorUserBuildSettings.buildAppBundle = false;
            var outPath = Path.GetFullPath(Path.Combine(Application.dataPath, "..", Apk));
            Directory.CreateDirectory(Path.GetDirectoryName(outPath));
            var r = Build(new BuildPlayerOptions { scenes = new[] { Scene }, locationPathName = outPath, target = BuildTarget.Android, options = BuildOptions.None });
            Debug.Log("IDLE APK " + r.summary.result + " " + r.summary.totalSize + " " + outPath);
            if (r.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded) EditorApplication.Exit(1);
        }

        /// <summary>The browser version: public/games/setmoa on the site (gzip with a JS fallback, any static host).</summary>
        public static void BuildWeb()
        {
            MakeScene();
            PlayerSettings.companyName = "chococrown";
            PlayerSettings.productName = "셋모아 쑥쑥";
            PlayerSettings.bundleVersion = "0.1";
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.WebGL.template = "PROJECT:Setmoa";
            PlayerSettings.WebGL.dataCaching = true;
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.FullWithoutStacktrace;
            PlayerSettings.WebGL.memoryGrowthMode = WebGLMemoryGrowthMode.Geometric;
            PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.WebGL, ManagedStrippingLevel.Low);
            var outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "../../public/games/setmoa"));
            if (Directory.Exists(outDir)) Directory.Delete(outDir, true);
            var r = Build(new BuildPlayerOptions { scenes = new[] { Scene }, locationPathName = outDir, target = BuildTarget.WebGL });
            Debug.Log($"IDLE WEB {r.summary.result} {r.summary.totalSize / 1e6:0.0} MB");
            if (r.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded) EditorApplication.Exit(1);
        }

        /// <summary>A Linux player at phone proportions, to look at it here.</summary>
        public static void BuildLinux()
        {
            MakeScene();
            PlayerSettings.defaultScreenWidth = 540; PlayerSettings.defaultScreenHeight = 1170;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            var outPath = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Builds/IdleLinux/setmoa"));
            var r = Build(new BuildPlayerOptions { scenes = new[] { Scene }, locationPathName = outPath, target = BuildTarget.StandaloneLinux64 });
            Debug.Log("IDLE LINUX " + r.summary.result);
            if (r.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded) EditorApplication.Exit(1);
        }
    }
}
#endif
