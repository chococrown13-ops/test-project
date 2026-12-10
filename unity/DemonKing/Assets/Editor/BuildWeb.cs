#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DemonKing.EditorTools
{
    /// <summary>The browser build: one empty scene (the game builds itself at start, see Game.cs), WebGL into public/games/demonking.</summary>
    public static class BuildWeb
    {
        public const string OUT = "../../public/games/demonking";
        const string Scene = "Assets/Scenes/Main.unity";

        public static void MakeScene()
        {
            if (File.Exists(Scene)) return;
            Directory.CreateDirectory("Assets/Scenes");
            var s = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorSceneManager.SaveScene(s, Scene);
            AssetDatabase.Refresh();
        }

        [MenuItem("DemonKing/Build Web")]
        public static void Build()
        {
            MakeScene();
            PlayerSettings.companyName = "chococrown";
            PlayerSettings.productName = "대타 용사는 마왕";
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.runInBackground = true;
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.WebGL.template = "PROJECT:DemonKing";
            PlayerSettings.WebGL.dataCaching = true;
            PlayerSettings.WebGL.nameFilesAsHashes = true;   // 버전마다 파일 이름이 달라서, 브라우저에 남은 옛 데이터와 새 코드가 섞이지 않음
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.FullWithoutStacktrace;
            PlayerSettings.SetManagedStrippingLevel(UnityEditor.Build.NamedBuildTarget.WebGL, ManagedStrippingLevel.Low);
            var outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", OUT));
            if (Directory.Exists(outDir)) Directory.Delete(outDir, true);
            var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { Scene }, locationPathName = outDir, target = BuildTarget.WebGL });
            Debug.Log($"BUILD {r.summary.result} {r.summary.totalSize / 1e6:0.0} MB {r.summary.totalTime}");
            if (Application.isBatchMode) EditorApplication.Exit(r.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded ? 0 : 1);
        }
    }
}
#endif
