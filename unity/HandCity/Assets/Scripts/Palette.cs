// 색 판 (2026-12-18, 10만 명 시험): 건물 색을 64×64 그림의 한 점으로 두고, 꼭짓점 uv가 그 점을 가리킴.
// 그래서 색이 다른 건물 수백 채를 재질 하나·그리기 한 번으로 묶을 수 있음. 불 켜진 창은 빛 그림의 같은 자리가 따뜻한 색.
using System.Collections.Generic;
using UnityEngine;

namespace HandCity
{
    public static class Palette
    {
        const int S = 64;
        static Texture2D baseTex, glowTex;
        static readonly Dictionary<(Color32, bool), int> slots = new();
        static readonly Color32[] basePx = new Color32[S * S], glowPx = new Color32[S * S];
        static bool dirty;

        public static Texture2D Base { get { Init(); return baseTex; } }
        public static Texture2D Glow { get { Init(); return glowTex; } }

        static void Init()
        {
            if (baseTex != null) return;
            baseTex = new Texture2D(S, S, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "palette" };
            glowTex = new Texture2D(S, S, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "palette-glow" };
            for (int i = 0; i < basePx.Length; i++) { basePx[i] = new Color32(255, 255, 255, 255); glowPx[i] = new Color32(0, 0, 0, 255); }
            dirty = true;
        }

        /// <summary>색 c(불 켜짐 lit)의 uv. 판이 차면 가장 가까운 기존 색을 씀.</summary>
        public static Vector2 Uv(Color c, bool lit = false)
        {
            Init();
            var key = ((Color32)c, lit);
            if (!slots.TryGetValue(key, out int i))
            {
                if (slots.Count >= S * S) i = 0;
                else
                {
                    i = slots.Count; slots[key] = i; basePx[i] = key.Item1;
                    // 창 불빛: 집은 따뜻한 노랑, 조금씩 다르게
                    float h = (i * 0.618f) % 1;
                    glowPx[i] = lit ? (Color32)Color.Lerp(new Color(1f, .74f, .42f), new Color(1f, .86f, .62f), h) : new Color32(0, 0, 0, 255);
                    dirty = true;
                }
            }
            return new Vector2((i % S + .5f) / S, (i / S + .5f) / S);
        }

        /// <summary>바뀐 색을 그림에 올림 (덩어리 메시를 만든 뒤 한 번).</summary>
        public static void Apply()
        {
            Init(); if (!dirty) return;
            baseTex.SetPixels32(basePx); baseTex.Apply(false); glowTex.SetPixels32(glowPx); glowTex.Apply(false); dirty = false;
        }
    }
}
