#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

namespace HandCity.EditorTools
{
    /// <summary>웹 빌드(public/games/handcity, 사이트에 그대로 나감)와 윈도우 빌드(Builds/Windows, 저장소에 안 넣음).</summary>
    public static class BuildWeb
    {
        public const string OUT = "../../public/games/handcity";
        const string Scene = "Assets/Scenes/SampleScene.unity";

        static void Common()
        {
            Setup.Materials();
            PlayerSettings.companyName = "chococrown";
            PlayerSettings.productName = "내 손안의 도시";
            PlayerSettings.runInBackground = true;
        }

        [MenuItem("HandCity/Build Web")]
        public static void Build()
        {
            Common();
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;   // GitHub Pages는 압축 정보를 안 보냄
            PlayerSettings.WebGL.template = "PROJECT:HandCity";
            PlayerSettings.WebGL.dataCaching = true;
            PlayerSettings.WebGL.nameFilesAsHashes = true;
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.FullWithoutStacktrace;
            PlayerSettings.SetManagedStrippingLevel(UnityEditor.Build.NamedBuildTarget.WebGL, ManagedStrippingLevel.Low);
            Run(OUT, BuildTarget.WebGL);
        }

        [MenuItem("HandCity/Build Windows")]
        public static void BuildWindows()
        {
            Common();
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed; PlayerSettings.defaultScreenWidth = 1600; PlayerSettings.defaultScreenHeight = 900; PlayerSettings.resizableWindow = true;
            Run("Builds/Windows/HandCity.exe", BuildTarget.StandaloneWindows64);
        }

        static void Run(string outRel, BuildTarget target)
        {
            var outPath = Path.GetFullPath(Path.Combine(Application.dataPath, "..", outRel));
            var dir = target == BuildTarget.WebGL ? outPath : Path.GetDirectoryName(outPath);
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
            var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { Scene }, locationPathName = outPath, target = target });
            Debug.Log($"BUILD {outRel} {r.summary.result} {r.summary.totalSize / 1e6:0.0} MB {r.summary.totalTime}");
            if (Application.isBatchMode) EditorApplication.Exit(r.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded ? 0 : 1);
        }
    }
}
#endif
