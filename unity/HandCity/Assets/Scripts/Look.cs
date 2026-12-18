// 재질과 코드로 만드는 무늬(아스팔트·땅). 재질 바탕은 Resources/Mats (편집기 Setup이 만듦: 빌드에 셰이더가 들어가게).
using System.Collections.Generic;
using UnityEngine;

namespace HandCity
{
    public static class Look
    {
        static Material lit, water, clay;
        static readonly Dictionary<Color, Material> cache = new();

        public static Material Lit => lit ??= Load("Mats/Lit");
        public static Material WaterMat => water ??= Load("Mats/Water");
        public static Material ClayBase => clay ??= Load("Mats/Clay");

        static Material Load(string p)
        {
            var m = Resources.Load<Material>(p);
            if (m == null) { Debug.LogError("missing material " + p); m = new Material(Shader.Find("Universal Render Pipeline/Lit")); }
            return m;
        }

        /// <summary>같은 색은 재질 하나를 같이 씀 (그리기 묶음이 줄어듦).</summary>
        public static Material Solid(Color c, float smooth = .15f)
        {
            var key = new Color(c.r, c.g, c.b, smooth);
            if (cache.TryGetValue(key, out var m)) return m;
            m = new Material(Lit); m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth); m.enableInstancing = true;
            cache[key] = m; return m;
        }

        public static Material Textured(Texture2D t, Color tint, float smooth = .1f)
        {
            var m = new Material(Lit); m.SetTexture("_BaseMap", t); m.SetColor("_BaseColor", tint); m.SetFloat("_Smoothness", smooth); return m;
        }

        static Material clayOk, clayBad;
        public static Material Clay(bool bad)
        {
            if (bad ? clayBad != null : clayOk != null) return bad ? clayBad : clayOk;
            var m = new Material(ClayBase); if (bad) clayBad = m; else clayOk = m; m.SetColor("_BaseColor", bad ? new Color(1f, .62f, .58f, .92f) : new Color(.97f, .97f, .95f, .92f)); return m;
        }

        public static Color Hex(string h) { ColorUtility.TryParseHtmlString(h, out var c); return c; }

        /// <summary>도로 무늬: 가로 u(0..1) = 도로 폭, 세로 v = 길이 방향 (12m에 한 번).</summary>
        public static Texture2D Asphalt(RoadKind k)
        {
            const int W = 128, H = 256;
            var t = new Texture2D(W, H, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 8 };
            var px = new Color32[W * H]; var rng = new System.Random((int)k + 3);
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float u = (x + .5f) / W, v = (y + .5f) / H;
                    float n = (float)rng.NextDouble() * .06f + Mathf.PerlinNoise(x * .15f, y * .15f) * .05f;
                    Color c;
                    if (k == RoadKind.Path) c = new Color(.78f + n, .70f + n, .56f + n * .8f);
                    else
                    {
                        c = new Color(.26f + n, .27f + n, .29f + n);
                        bool edge = u > .035f && u < .055f || u > .945f && u < .965f;
                        bool dash = v % 1 < .55f;
                        bool centre = k == RoadKind.Street ? Mathf.Abs(u - .5f) < .012f && dash : Mathf.Abs(u - .485f) < .008f || Mathf.Abs(u - .515f) < .008f;
                        bool lane = k == RoadKind.Avenue && (Mathf.Abs(u - .27f) < .007f || Mathf.Abs(u - .73f) < .007f) && dash;
                        if (edge || lane) c = new Color(.9f, .9f, .88f);
                        if (centre) c = k == RoadKind.Avenue ? new Color(.93f, .74f, .2f) : new Color(.92f, .92f, .9f);
                    }
                    px[y * W + x] = c;
                }
            t.SetPixels32(px); t.Apply(true); return t;
        }

        public static Texture2D Pavement()
        {
            const int S = 64; var t = new Texture2D(S, S, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear };
            var px = new Color32[S * S]; var rng = new System.Random(5);
            for (int y = 0; y < S; y++) for (int x = 0; x < S; x++)
                {
                    float n = (float)rng.NextDouble() * .05f; bool joint = x % 16 == 0 || y % 16 == 0;
                    px[y * S + x] = joint ? new Color(.58f, .58f, .56f) : new Color(.74f + n, .73f + n, .70f + n);
                }
            t.SetPixels32(px); t.Apply(true); return t;
        }

        /// <summary>땅 한 점(1m)의 색: 종류 + 잡음.</summary>
        public static Color32 GroundColor(Ground g, int i, int j)
        {
            float n = Mathf.PerlinNoise(i * .07f, j * .07f), m = Mathf.PerlinNoise(i * .013f + 40, j * .013f + 40), r = Hash(i, j) * .04f;
            Color c = g switch
            {
                Ground.Sand => new Color(.86f, .78f, .60f) * (.95f + n * .08f + r),
                Ground.Rock => Color.Lerp(new Color(.55f, .53f, .50f), new Color(.66f, .64f, .60f), n) * (.95f + r),
                Ground.Water => new Color(.42f, .48f, .40f),
                _ => Color.Lerp(new Color(.36f, .55f, .24f), new Color(.47f, .62f, .28f), m) * (.92f + n * .14f + r),
            };
            c.a = 1; return c;
        }

        static float Hash(int i, int j) { uint h = (uint)(i * 374761393 + j * 668265263); h = (h ^ (h >> 13)) * 1274126177; return (h & 0xffff) / 65535f; }
    }
}
