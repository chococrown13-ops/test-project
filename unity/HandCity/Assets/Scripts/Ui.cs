// 작은 UI 도구: 코드로 uGUI 만들기 (1920×1080 기준, 왼쪽 위가 0,0).
using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace HandCity
{
    public static class Ui
    {
        public static bool Typing => false;
        public static TMP_FontAsset Body, Title;
        public static RectTransform Root;
        static Sprite white, round;

        public static readonly Color Ink = Look.Hex("#2b2722"), Dim = Look.Hex("#7a7066"), Paper = Look.Hex("#fbf7ef"), Line = Look.Hex("#e2d8c6"),
            Accent = Look.Hex("#e98a3a"), Good = Look.Hex("#3f8f5a"), Bad = Look.Hex("#c4473a"), Sel = Look.Hex("#ffe6c7");

        public static void Init()
        {
            var es = new GameObject("EventSystem"); es.AddComponent<EventSystem>(); es.AddComponent<InputSystemUIInputModule>();
            var canvas = new GameObject("Canvas").AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var sc = canvas.gameObject.AddComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = .5f;
            canvas.gameObject.AddComponent<GraphicRaycaster>();
            Root = canvas.GetComponent<RectTransform>();
            Body = Font("Fonts/GowunDodum-Regular"); Title = Font("Fonts/DoHyeon-Regular"); Title.fallbackFontAssetTable = new List<TMP_FontAsset> { Body };
            var tex = new Texture2D(1, 1); tex.SetPixel(0, 0, Color.white); tex.Apply(); white = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(.5f, .5f));
            round = RoundSprite();
        }

        static TMP_FontAsset Font(string path) => TMP_FontAsset.CreateFontAsset(Resources.Load<Font>(path), 64, 6, UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 1024, 1024, TMPro.AtlasPopulationMode.Dynamic, true);

        static Sprite RoundSprite()
        {
            const int S = 64, R = 18; var t = new Texture2D(S, S, TextureFormat.RGBA32, false); var px = new Color32[S * S];
            for (int y = 0; y < S; y++) for (int x = 0; x < S; x++)
                {
                    float dx = Mathf.Max(R - x, x - (S - 1 - R), 0), dy = Mathf.Max(R - y, y - (S - 1 - R), 0);
                    float a = Mathf.Clamp01(R + .5f - Mathf.Sqrt(dx * dx + dy * dy)); px[y * S + x] = new Color(1, 1, 1, a);
                }
            t.SetPixels32(px); t.Apply();
            return Sprite.Create(t, new Rect(0, 0, S, S), new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect, new Vector4(R, R, R, R));
        }

        public static RectTransform Box(Transform p, float x, float y, float w, float h, Color c, bool rounded = true, string name = "box")
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image)); var rt = go.GetComponent<RectTransform>(); rt.SetParent(p, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0, 1); rt.anchoredPosition = new Vector2(x, -y); rt.sizeDelta = new Vector2(w, h);
            var im = go.GetComponent<Image>(); im.color = c; im.sprite = rounded ? round : white; im.type = rounded ? Image.Type.Sliced : Image.Type.Simple; im.pixelsPerUnitMultiplier = 2;
            im.raycastTarget = c.a > .01f;
            return rt;
        }

        /// <summary>화면 아래쪽에 붙는 상자 (y는 아래에서).</summary>
        public static RectTransform Anchor(RectTransform rt, Vector2 anchor)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = anchor; return rt;
        }

        public static TextMeshProUGUI Text(Transform p, string s, float x, float y, float w, float h, float size, Color c, TextAlignmentOptions al = TextAlignmentOptions.Left, bool title = false)
        {
            var go = new GameObject("t", typeof(RectTransform)); var rt = go.GetComponent<RectTransform>(); rt.SetParent(p, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0, 1); rt.anchoredPosition = new Vector2(x, -y); rt.sizeDelta = new Vector2(w, h);
            var t = go.AddComponent<TextMeshProUGUI>(); t.font = title ? Title : Body; t.fontSize = size; t.color = c; t.alignment = al; t.text = s;
            t.raycastTarget = false; t.textWrappingMode = TextWrappingModes.Normal; t.overflowMode = TextOverflowModes.Overflow;
            return t;
        }

        public static Button Btn(Transform p, string s, float x, float y, float w, float h, Action click, Color bg, float size = 24)
        {
            var b = Box(p, x, y, w, h, bg, true, "btn:" + s);
            var bt = b.gameObject.AddComponent<Button>(); bt.onClick.AddListener(() => click());
            var cb = bt.colors; cb.highlightedColor = new Color(.95f, .95f, .95f); cb.pressedColor = new Color(.85f, .85f, .85f); bt.colors = cb;
            Text(b, s, 4, 0, w - 8, h, size, Ink, TextAlignmentOptions.Center);
            return bt;
        }

        public static void Clear(Transform t) { for (int i = t.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(t.GetChild(i).gameObject); }

        public static bool PointerOverUi() => EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();

        public static string Won(long v) => (v < 0 ? "-₩" : "₩") + Math.Abs(v).ToString("N0");
    }
}
