#if UNITY_EDITOR
// 재질 바탕 만들기: Resources/Mats에 두면 빌드에 셰이더 변형이 함께 들어감 (코드에서 Shader.Find만 쓰면 빠짐).
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace HandCity.EditorTools
{
    public static class Setup
    {
        const string Dir = "Assets/Resources/Mats";

        [MenuItem("HandCity/Make Materials")]
        public static void Materials()
        {
            Directory.CreateDirectory(Dir);
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            Make("Lit", lit, m => { m.SetColor("_BaseColor", Color.white); m.SetFloat("_Smoothness", .15f); m.enableInstancing = true; });
            // 불빛 재질 (_EMISSION 변형이 빌드에 들어가게): 밤 창문·가로등
            Make("LitEmit", lit, m => { m.SetColor("_BaseColor", Color.white); m.SetFloat("_Smoothness", .7f); m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", Color.black); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; m.enableInstancing = true; });
            Make("Water", lit, m => { Transparent(m); m.SetColor("_BaseColor", new Color(.22f, .45f, .58f, .82f)); m.SetFloat("_Smoothness", .93f); m.SetFloat("_Metallic", 0); });
            Make("Clay", lit, m => { Transparent(m); m.SetColor("_BaseColor", new Color(.97f, .97f, .95f, .92f)); m.SetFloat("_Smoothness", .3f); });
            AssetDatabase.SaveAssets();
        }

        static void Transparent(Material m)
        {
            m.SetFloat("_Surface", 1); m.SetFloat("_Blend", 0);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One); m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)RenderQueue.Transparent; m.SetShaderPassEnabled("DepthOnly", false); m.SetShaderPassEnabled("ShadowCaster", true);
        }

        static void Make(string name, Shader s, System.Action<Material> f)
        {
            var path = $"{Dir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(s); AssetDatabase.CreateAsset(m, path); }
            f(m); EditorUtility.SetDirty(m);
        }
    }
}
#endif
