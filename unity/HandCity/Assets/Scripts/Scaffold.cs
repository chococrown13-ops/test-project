// 공사 중 표시: 건물을 고치는 동안(그리고 고친 뒤 잠깐) 비계·초록 그물·바닥 가림막을 두름.
// 고치는 건물이 사라진 것처럼 보였음 (2026-12-19 사용자 시험).
using UnityEngine;

namespace HandCity
{
    public static class Scaffold
    {
        public const int Pipe = 0, Plank = 1, Net = 2, Fence = 3, Stripe = 4, Subs = 5;
        const float Off = 1.1f;     // 벽에서 비계까지
        const float FenceOff = 2.4f, FenceH = 2.4f, Gate = 5f;

        /// <summary>건물 로컬 좌표(가운데 바닥 0, 앞면 -z)의 비계 메시.</summary>
        public static Mesh Make(Bld b)
        {
            var k = new MeshKit(Subs);
            float hx = b.w / 2 + Off, hz = b.d / 2 + Off, top = Rules.Height(b) + 1.4f;
            int lv = Mathf.Max(1, Mathf.RoundToInt((top - 1) / 2.6f)); float step = (top - .4f) / lv;
            // 네 옆면: 기둥, 층마다 발판과 난간, 위쪽 그물
            var corners = new[] { new Vector2(-hx, -hz), new Vector2(hx, -hz), new Vector2(hx, hz), new Vector2(-hx, hz) };
            for (int s = 0; s < 4; s++)
            {
                var a = corners[s]; var e = corners[(s + 1) % 4]; float len = Vector2.Distance(a, e);
                int n = Mathf.Max(1, Mathf.CeilToInt(len / 2.6f));
                for (int i = 0; i < n; i++) { var p = Vector2.Lerp(a, e, i / (float)n); k.Box(Pipe, new Vector3(p.x - .07f, 0, p.y - .07f), new Vector3(p.x + .07f, top, p.y + .07f)); }
                var dir = (e - a) / len; var nor = new Vector2(dir.y, -dir.x);   // 바깥쪽
                for (int j = 1; j <= lv; j++)
                {
                    float y = j * step;
                    Bar(k, Plank, a - nor * .75f, e - nor * .75f, y - .06f, y, .75f, nor);           // 발판 (벽 쪽으로)
                    Bar(k, Pipe, a, e, y + .9f, y + 1.0f, .08f, nor);                                  // 난간
                }
                // 그물: 가림막 위부터 꼭대기까지, 바깥·안 양면
                Vector3 A = new(a.x + nor.x * .05f, FenceH, a.y + nor.y * .05f), B = new(e.x + nor.x * .05f, FenceH, e.y + nor.y * .05f);
                var up = Vector3.up * (top - FenceH);
                var uv = new Vector2(len / 4, (top - FenceH) / 4);
                k.Quad(Net, A, A + up, B + up, B, uv); k.Quad(Net, B, B + up, A + up, A, uv);
            }
            // 바닥 가림막: 앞(-z) 가운데에 들어가는 문
            float fx = b.w / 2 + FenceOff, fz = b.d / 2 + FenceOff;
            var f = new[] { new Vector2(-fx, -fz), new Vector2(fx, -fz), new Vector2(fx, fz), new Vector2(-fx, fz) };
            for (int s = 0; s < 4; s++)
            {
                var a = f[s]; var e = f[(s + 1) % 4];
                if (s == 0 && fx > Gate) { Panel(k, a, new Vector2(-Gate / 2, a.y)); Panel(k, new Vector2(Gate / 2, a.y), e); }
                else Panel(k, a, e);
            }
            return k.Build("scaffold");
        }

        /// <summary>가림막 한 줄: 흰 판 + 위쪽 초록 띠.</summary>
        static void Panel(MeshKit k, Vector2 a, Vector2 e)
        {
            var dir = (e - a).normalized; var nor = new Vector2(dir.y, -dir.x);
            Bar(k, Fence, a, e, 0, FenceH - .45f, .08f, nor, true);
            Bar(k, Stripe, a, e, FenceH - .45f, FenceH, .08f, nor, true);
        }

        /// <summary>a→e를 따라가는 얇은 막대 (y0~y1 높이, 바깥쪽 nor로 두께 t).</summary>
        static void Bar(MeshKit k, int s, Vector2 a, Vector2 e, float y0, float y1, float t, Vector2 nor, bool centered = false)
        {
            var c = (a + e) / 2; if (!centered) c += nor * (t / 2);
            var ax = new Vector3(e.x - a.x, 0, e.y - a.y); var az = new Vector3(nor.x, 0, nor.y);
            k.OBox(s, new Vector3(c.x, y0, c.y), ax, az, ax.magnitude / 2, t / 2, y1 - y0);
        }

        static Material[] ok, bad;
        public static Material[] Mats(bool isBad)
        {
            ref var m = ref isBad ? ref bad : ref ok;
            if (m != null) return m;
            var net = new Material(Look.ClayBase);
            net.SetColor("_BaseColor", isBad ? new Color(.95f, .35f, .3f, .55f) : new Color(.18f, .55f, .34f, .55f));
            m = new[] { Look.Solid(new Color(.62f, .64f, .66f), .45f), Look.Solid(new Color(.78f, .58f, .32f), .1f), net,
                        Look.Solid(new Color(.95f, .95f, .92f), .2f), Look.Solid(isBad ? new Color(.85f, .3f, .28f) : new Color(.16f, .5f, .32f), .2f) };
            return m;
        }

        public static GameObject Spawn(Bld b, Transform parent, bool isBad)
        {
            var go = new GameObject("scaffold", typeof(MeshFilter), typeof(MeshRenderer)); go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(b.c.x, 0, b.c.y); go.transform.rotation = Quaternion.Euler(0, b.yaw, 0);
            go.GetComponent<MeshFilter>().sharedMesh = Make(b);
            go.GetComponent<MeshRenderer>().sharedMaterials = Mats(isBad);
            return go;
        }
    }
}
