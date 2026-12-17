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
        public static void Build() => Make(OUT, true, WebGLCompressionFormat.Gzip);

        /// <summary>CrazyGames 올리기용: 압축 풀기 대비(decompression fallback)를 끈 빌드. CrazyGames 서버가 압축을 알려 주므로 필요 없고, 켜면 업로드가 거부됨.
        /// GitHub Pages는 압축 정보를 안 보내서 우리 사이트 빌드(Build)는 켠 채로 둠. 결과는 저장소에 넣지 않음(Builds/는 무시 목록).</summary>
        [MenuItem("DemonKing/Build CrazyGames")]
        public static void BuildCrazy() => Make("Builds/CrazyGames", false, WebGLCompressionFormat.Brotli);   // 업로드 화면이 Gzip을 거부함 (문서와 다름, 2026-12-17)

        static void Make(string outRel, bool fallback, WebGLCompressionFormat comp)
        {
            // Unity는 새 빌드를 만들 때 바로 전 빌드 폴더의 게임 파일을 지움 (사이트 빌드 ↔ CrazyGames 빌드가 서로 지움, 2026-12-17 두 번 겪음)
            // → 다른 쪽 폴더를 잠시 옮겨 두었다가 되돌림
            var other = Path.GetFullPath(Path.Combine(Application.dataPath, "..", outRel == OUT ? "Builds/CrazyGames" : OUT));
            var keep = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Temp", "keep_other_build"));
            if (Directory.Exists(keep)) Directory.Delete(keep, true);
            if (Directory.Exists(other)) { Directory.CreateDirectory(Path.GetDirectoryName(keep)); CopyDir(other, keep); }
            bool ok = false;
            try { ok = MakeInner(outRel, fallback, comp); }
            finally
            {
                if (Directory.Exists(keep)) { if (Directory.Exists(other)) Directory.Delete(other, true); CopyDir(keep, other); Directory.Delete(keep, true); }
            }
            if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
        }

        static void CopyDir(string from, string to)
        {
            Directory.CreateDirectory(to);
            foreach (var f in Directory.GetFiles(from)) File.Copy(f, Path.Combine(to, Path.GetFileName(f)), true);
            foreach (var d in Directory.GetDirectories(from)) CopyDir(d, Path.Combine(to, Path.GetFileName(d)));
        }

        static bool MakeInner(string outRel, bool fallback, WebGLCompressionFormat comp)
        {
            MakeScene();
            PlayerSettings.companyName = "chococrown";
            PlayerSettings.productName = "대타 용사는 마왕";
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.runInBackground = true;
            PlayerSettings.WebGL.compressionFormat = comp;
            PlayerSettings.WebGL.decompressionFallback = fallback;
            PlayerSettings.WebGL.template = "PROJECT:DemonKing";
            PlayerSettings.WebGL.dataCaching = true;
            PlayerSettings.WebGL.nameFilesAsHashes = true;   // 버전마다 파일 이름이 달라서, 브라우저에 남은 옛 데이터와 새 코드가 섞이지 않음
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.FullWithoutStacktrace;
            PlayerSettings.SetManagedStrippingLevel(UnityEditor.Build.NamedBuildTarget.WebGL, ManagedStrippingLevel.Low);
            var outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", outRel));
            if (Directory.Exists(outDir)) Directory.Delete(outDir, true);
            var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { Scene }, locationPathName = outDir, target = BuildTarget.WebGL });
            Debug.Log($"BUILD {outRel} {r.summary.result} {r.summary.totalSize / 1e6:0.0} MB {r.summary.totalTime}");
            return r.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded;
        }
    }
}
#endif
