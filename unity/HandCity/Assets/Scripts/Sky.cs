// 하루의 빛 (2026-12-18, "심시티처럼 밤낮"): 해 높이·색, 하늘·안개·주변광, 밤에는 창문·가로등이 켜짐.
// 시간 h(0~24)만 정하면 나머지가 따라옴. 고정(낮·노을·밤) 또는 자동(게임 속도에 맞춰 6분에 하루).
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HandCity
{
    public class Sky
    {
        public enum Mode { Day, Dusk, Night, Auto }
        public static readonly string[] ModeNames = { "낮", "노을", "밤", "자동" };
        public Mode Current = Mode.Day;
        public float Hour = 15.5f;
        public float NightT { get; private set; }   // 0 낮 ~ 1 밤 (불 켜짐 정도)

        readonly Light sun; readonly Camera cam;
        readonly ColorAdjustments grade;

        public Sky(Light sun, Camera cam)
        {
            this.sun = sun; this.cam = cam;
            cam.clearFlags = CameraClearFlags.SolidColor;   // 하늘 상자 대신 시간에 맞춘 색 (안개와 이어짐)
            var vgo = new GameObject("Grade"); var vol = vgo.AddComponent<Volume>(); vol.isGlobal = true; vol.priority = 10;
            var prof = ScriptableObject.CreateInstance<VolumeProfile>(); vol.profile = prof;
            grade = prof.Add<ColorAdjustments>(true);
            Apply();
        }

        public static float HourOf(Mode m) => m switch { Mode.Dusk => 17.45f, Mode.Night => 21.8f, _ => 15.2f };

        public void Set(Mode m) { Current = m; if (m != Mode.Auto) Hour = HourOf(m); Apply(); }

        /// <summary>자동이면 시간을 흘림: 게임 1배속에서 6분에 하루.</summary>
        public void Tick(float dt, int speed)
        {
            if (Current != Mode.Auto || speed <= 0) return;
            Hour = Mathf.Repeat(Hour + dt * speed * 24f / 360f, 24); Apply();
        }

        public void Apply()
        {
            // 해 높이: 6시 뜸, 12시 가장 높음(58도), 18시 짐. 밤에는 달빛(같은 빛을 푸르고 약하게)
            float t = (Hour - 6) / 12f;
            float elev = Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI) * 58f;
            float day = Mathf.Clamp01(elev / 18f);                       // 0 해 짐 ~ 1 충분히 뜸
            float low = 1 - Mathf.Clamp01((elev - 4) / 26f);             // 낮게 뜬 해(노을빛)
            NightT = Mathf.Clamp01(1 - (elev + 2) / 14f);                 // 해가 지평선 근처에서 불이 켜지기 시작
            float yaw = Mathf.Lerp(-110, 110, Mathf.Clamp01(t)) - 35;
            if (NightT > .99f) { elev = 42; yaw = 160; }                  // 달

            var noon = new Color(1f, .96f, .9f); var dusk = new Color(1f, .66f, .4f); var moon = new Color(.55f, .66f, .95f);
            var sunC = Color.Lerp(noon, dusk, low * day);
            sun.color = Color.Lerp(sunC, moon, NightT);
            sun.intensity = Mathf.Lerp(Mathf.Lerp(1.3f, 1.05f, low), .28f, NightT);
            sun.shadowStrength = Mathf.Lerp(.75f, .45f, NightT);
            sun.transform.rotation = Quaternion.Euler(Mathf.Max(elev, 8), yaw, 0);

            Color skyDay = new(.62f, .74f, .88f), skyDusk = new(.93f, .66f, .52f), skyNight = new(.07f, .09f, .17f);
            var skyC = Color.Lerp(Color.Lerp(skyDay, skyDusk, low * day), skyNight, NightT);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Color.Lerp(Color.Lerp(new Color(.62f, .70f, .80f), new Color(.70f, .58f, .58f), low * day), new Color(.16f, .20f, .34f), NightT);
            RenderSettings.ambientEquatorColor = Color.Lerp(Color.Lerp(new Color(.55f, .58f, .55f), new Color(.62f, .50f, .44f), low * day), new Color(.12f, .14f, .22f), NightT);
            RenderSettings.ambientGroundColor = Color.Lerp(new Color(.35f, .33f, .30f), new Color(.06f, .06f, .09f), NightT);
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = Color.Lerp(skyC, new Color(.85f, .88f, .92f), .25f * (1 - NightT));
            RenderSettings.fogStartDistance = Mathf.Lerp(700, 450, NightT); RenderSettings.fogEndDistance = Mathf.Lerp(2600, 1800, NightT);
            cam.backgroundColor = skyC;

            // 색 보정: 낮은 살짝 선명하게, 노을은 따뜻하게, 밤은 푸르고 어둡게
            grade.saturation.Override(Mathf.Lerp(12, -8, NightT));
            grade.contrast.Override(Mathf.Lerp(8, 14, NightT));
            grade.colorFilter.Override(Color.Lerp(Color.Lerp(Color.white, new Color(1f, .93f, .86f), low * day), new Color(.80f, .86f, 1f), NightT));
            grade.postExposure.Override(Mathf.Lerp(0, -.35f, NightT));

            Look.SetNight(NightT);
        }
    }
}
