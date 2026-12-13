#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace MazeProto.EditorTools
{
    /// <summary>웹 빌드: 빈 장면 하나 (게임은 MazeGame.cs가 시작할 때 스스로 만듦) → public/games/maze.</summary>
    public static class BuildWeb
    {
        public const string OUT = "../../public/games/maze";
        const string Scene = "Assets/Scenes/Main.unity";

        /// <summary>벽·바닥에 쓸 재질. 에셋으로 두어야 웹 빌드에 셰이더가 빠지지 않음.</summary>
        static void MakeAssets()
        {
            Directory.CreateDirectory("Assets/Resources/Mats");
            const string path = "Assets/Resources/Mats/Unlit.mat";
            if (AssetDatabase.LoadAssetAtPath<Material>(path) == null)
            {
                var m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                AssetDatabase.CreateAsset(m, path);
            }
            if (!File.Exists(Scene))
            {
                Directory.CreateDirectory("Assets/Scenes");
                var s = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                EditorSceneManager.SaveScene(s, Scene);
            }
            AssetDatabase.SaveAssets(); AssetDatabase.Refresh();
        }

        [MenuItem("Maze/Build Web")]
        public static void Build()
        {
            MakeAssets();
            PlayerSettings.companyName = "chococrown";
            PlayerSettings.productName = "미로 탈출 시제품";
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.runInBackground = true;
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.WebGL.template = "PROJECT:Maze";
            PlayerSettings.WebGL.dataCaching = true;
            PlayerSettings.WebGL.nameFilesAsHashes = true;
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.FullWithoutStacktrace;
            PlayerSettings.SetManagedStrippingLevel(UnityEditor.Build.NamedBuildTarget.WebGL, ManagedStrippingLevel.Low);
            var outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", OUT));
            if (Directory.Exists(outDir)) Directory.Delete(outDir, true);
            var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { Scene }, locationPathName = outDir, target = BuildTarget.WebGL });
            Debug.Log($"BUILD {r.summary.result} {r.summary.totalSize / 1e6:0.0} MB {r.summary.totalTime}");
            if (Application.isBatchMode) EditorApplication.Exit(r.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded ? 0 : 1);
        }
    }

    /// <summary>픽셀 그림은 픽셀 그대로: 점 필터, 압축 없음, 밉맵 없음.</summary>
    public class ArtImport : AssetPostprocessor
    {
        public override uint GetVersion() => 2;   // 바꾸면 그림을 다시 가져옴
        void OnPreprocessTexture()
        {
            if (!assetPath.Contains("/Resources/Art/")) return;
            var t = (TextureImporter)assetImporter;
            t.textureType = TextureImporterType.Default;
            t.filterMode = FilterMode.Point;
            t.textureCompression = TextureImporterCompression.Uncompressed;
            t.mipmapEnabled = false;
            t.npotScale = TextureImporterNPOTScale.None;   // 2의 거듭제곱으로 늘이지 않음 (효과 시트·캐릭터 칸이 깨짐)
            t.maxTextureSize = 4096;
            t.alphaIsTransparency = true;
            t.wrapMode = assetPath.Contains("/tex/") ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
        }
    }
}
#endif
