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
        static Material litEmit;
        public static Material LitEmit => litEmit ??= Load("Mats/LitEmit");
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

        /// <summary>밤 정도 (0 낮 ~ 1 밤): 창문·가로등 불빛 세기. 셰이더 전역 값으로도 넘김.</summary>
        public static float Night { get; private set; }
        public static event System.Action<float> NightChanged;
        public static void SetNight(float t) { if (Mathf.Abs(t - Night) < .002f) return; Night = t; Shader.SetGlobalFloat("_HCNight", t); NightChanged?.Invoke(t); }

        public static Color Hex(string h) { ColorUtility.TryParseHtmlString(h, out var c); return c; }

        /// <summary>도로 무늬: 가로 u(0..1) = 도로 폭, 세로 v = 길이 방향 (12m에 한 번).
        /// 바탕(색·잡음)은 AsphaltPlain과 같은 식이라 교차로 판과 이음매가 안 보임.</summary>
        public static Texture2D Asphalt(RoadKind k)
        {
            const int W = 256, H = 256;
            var t = new Texture2D(W, H, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 8 };
            var px = new Color32[W * H];
            float width = Rules.RoadWidth(k);
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float u = (x + .5f) / W, v = (y + .5f) / H, m = u * width;   // m: 왼쪽 가장자리에서 미터
                    Color c = k == RoadKind.Path ? PathColor(x, y) : AsphaltColor(x * width / W * 16, y * 12f / H * 16);
                    if (k != RoadKind.Path)
                    {
                        bool dash = v % 1 < .5f; const float lw = .15f;
                        bool white = false, yellow = false;
                        if (k == RoadKind.Highway)
                        {
                            // 갓길 3m | 차로 3.5 | 차로 3.5 | .75 + 분리대 1 + .75 | 차로 | 차로 | 갓길
                            white = Near(m, 3, lw) || Near(m, width - 3, lw) || (Near(m, 6.5f, lw) || Near(m, width - 6.5f, lw)) && dash;
                            yellow = Near(m, 9.85f, lw) || Near(m, width - 9.85f, lw);
                        }
                        else
                        {
                            white = Near(m, .45f, lw) || Near(m, width - .45f, lw);
                            if (k == RoadKind.Street) white |= Near(m, width / 2, lw) && dash;
                            else { yellow = Near(m, width / 2 - .2f, .13f) || Near(m, width / 2 + .2f, .13f); white |= (Near(m, 3.5f, lw) || Near(m, width - 3.5f, lw)) && dash; }
                        }
                        if (white) c = new Color(.9f, .9f, .88f);
                        if (yellow) c = new Color(.93f, .74f, .2f);
                    }
                    px[y * W + x] = c;
                }
            t.SetPixels32(px); t.Apply(true); return t;
        }

        static bool Near(float m, float at, float w) => Mathf.Abs(m - at) < w * .5f;

        /// <summary>아스팔트 바탕 한 점 (cx, cy = 1/16m 단위 세상 좌표). 이어 붙여도 같은 결.</summary>
        static Color AsphaltColor(float cx, float cy)
        {
            float n = Hash((int)cx, (int)cy) * .05f + Mathf.PerlinNoise(cx * .06f, cy * .06f) * .05f;
            return new Color(.27f + n, .28f + n, .30f + n);
        }
        static Color PathColor(int x, int y) { float n = Hash(x, y) * .06f; return new Color(.78f + n, .70f + n, .56f + n * .8f); }

        /// <summary>줄 없는 아스팔트 (교차로 판). 8m 한 장, 세상 좌표로 깔아 늘어나지 않음.</summary>
        public static Texture2D AsphaltPlain()
        {
            const int S = 128;
            var t = new Texture2D(S, S, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 8 };
            var px = new Color32[S * S];
            for (int y = 0; y < S; y++) for (int x = 0; x < S; x++) px[y * S + x] = AsphaltColor(x, y);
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
