using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using static NaeDosi.Defs;

namespace NaeDosi.Render
{
    /// <summary>
    /// Puts the city on screen: loads a city, builds the layers, runs the simulation and lights the scene by the
    /// real sun over Seoul for the game's date and hour (port of render/scene.ts).
    /// </summary>
    public sealed class CityGame : MonoBehaviour
    {
        public static CityGame I;
        public Sim sim;
        public CityCam view;
        public GroundView ground;
        public RoadView roads;
        public BuildingView buildings;
        public VehicleView vehicles;
        public PeopleView people;
        public StreetView streets;
        public TransitView transit;
        public EffectsView effects;
        public BadgeView badges;
        Shader ghost;
        float iconTimer, stallTimer;
        public bool dayLock;
        /// <summary>그림체: 0 로우폴리, 1 툰. 미니어처: the tilt-shift blur.</summary>
        public int artStyle;
        bool realMeshes; GroundView realFor;
        public bool tiltShift;
        Instances clouds;
        readonly List<(float x, float z, float y, float s, float r)> cloudSeeds = new List<(float, float, float, float, float)>();
        Texture2D waterMap;
        public static float envGain = 1f, reflGain = 1f, upGain = 3.0f;
        Cubemap reflCube; float lastEnv = -1;
        /// <summary>Game speed: 0 paused, 1, 2, 3.</summary>
        public double speed = 1;
        Light sun;
        Material skyMat;
        GameObject sky;
        Volume volume;
        Bloom bloom;
        Shader shader;
        Texture2D roadSnow;
        string paintVer = "", paintMajor = "", busKey = "";
        float paintCool, snowTimer;
        HashSet<int> busCells = new HashSet<int>();
        float snow, paintTimer;
        Transform world;

        static readonly int NIGHT = Shader.PropertyToID("_Night"), SNOW = Shader.PropertyToID("_Snow"), TIME0 = Shader.PropertyToID("_Time0"), MAPSIZE = Shader.PropertyToID("_MapSize"), ROADSNOW = Shader.PropertyToID("_RoadSnow");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (FindAnyObjectByType<CityGame>() != null) return;
            new GameObject("City").AddComponent<CityGame>();
        }

        void Awake()
        {
            I = this;
            Application.targetFrameRate = 60;
            Screen.sleepTimeout = SleepTimeout.NeverSleep; // a phone shouldn't dim while the city grows
            shader = Shader.Find("NaeDosi/City");
            ghost = Shader.Find("NaeDosi/Ghost");
            foreach (var c in FindObjectsByType<Camera>(FindObjectsSortMode.None)) if (c.gameObject != gameObject) Destroy(c.gameObject);
            foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None)) Destroy(l.gameObject);
            foreach (var v in FindObjectsByType<Volume>(FindObjectsSortMode.None)) Destroy(v.gameObject);

            var camGo = new GameObject("Camera");
            var cam = camGo.AddComponent<Camera>(); mainCam = cam;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.8f, 0.89f, 0.94f);
            var cd = cam.GetUniversalAdditionalCameraData();
            cd.renderPostProcessing = true;
            cd.antialiasing = AntialiasingMode.None;
            camGo.tag = "MainCamera";
            camGo.AddComponent<AudioListener>();
            view = new CityCam(cam);

            var sunGo = new GameObject("Sun");
            sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.shadows = LightShadows.Soft;
            sun.shadowBias = 0.05f; sun.shadowNormalBias = 0.4f;

            skyMat = new Material(Shader.Find("NaeDosi/Sky"));
            // A plain sphere without CreatePrimitive: that adds a collider, and the web build has no physics to make one.
            sky = new GameObject("Sky");
            sky.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
            sky.AddComponent<MeshRenderer>();
            sky.transform.localScale = Vector3.one * 10000;
            var sr = sky.GetComponent<MeshRenderer>();
            sr.sharedMaterial = skyMat; sr.shadowCastingMode = ShadowCastingMode.Off; sr.receiveShadows = false;

            // Post: the web's tone mapping, ink lines and grade run in the Post shader (a renderer feature);
            // URP's own post only adds bloom at night.
            var vg = new GameObject("Post");
            volume = vg.AddComponent<Volume>();
            volume.isGlobal = true;
            var prof = ScriptableObject.CreateInstance<VolumeProfile>();
            var tm = prof.Add<Tonemapping>(true); tm.mode.Override(TonemappingMode.None);
            bloom = prof.Add<Bloom>(true); bloom.threshold.Override(0.9f); bloom.intensity.Override(0f); bloom.scatter.Override(0.5f);
            volume.profile = prof;

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            reflCube = new Cubemap(16, TextureFormat.RGBAHalf, true);
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = reflCube;
            RenderSettings.reflectionIntensity = 1;

            MakeNoise();
            roadSnow = new Texture2D(N, N, TextureFormat.R8, false, true) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            Shader.SetGlobalTexture(ROADSNOW, roadSnow);
            Shader.SetGlobalFloat(MAPSIZE, N * CELL);

            world = new GameObject("World").transform;
            dayLock = PlayerPrefs.GetInt("city.daylock", 0) == 1;
            artStyle = PlayerPrefs.GetInt("city.style", 0);
            tiltShift = PlayerPrefs.GetInt("city.tilt", 0) == 1;
            MakeClouds();
            quality = PlayerPrefs.GetInt("city.quality", Application.isMobilePlatform ? 0 : 1) == 1; // phones start on the lighter setting
            SetWorld(WorldOps.createWorld());
            SetQuality(quality);
        }

        /// <summary>Swap in a different city (new game or load).</summary>
        public void SetWorld(World w, bool keepCamera = false)
        {
            foreach (Transform t in world) Destroy(t.gameObject);
            sim = SimLoop.createSim(w);
            ground = new GroundView(w, world, shader);
            roads = new RoadView(world, shader, ground.tex);
            buildings = new BuildingView(world, shader) { heightAt = (x, z) => ground.HeightAt(x, z) };
            buildings.onBorn = b => { if (KINDS[b.kind].zone != 0) Sfx.Play("grow"); };
            vehicles ??= new VehicleView(shader);
            people ??= new PeopleView(shader);
            streets = new StreetView(world, shader, ghost);
            transit = new TransitView(world, shader, ghost);
            effects ??= new EffectsView(ghost, shader);
            effects.heightAt = (x, z) => ground.HeightAt(x, z);
            badges ??= new BadgeView(Shader.Find("NaeDosi/Badge"));
            iconTimer = 0; stallTimer = 0;
            paintVer = ""; paintMajor = ""; busKey = "";
            ground.overlay = overlay;
            WaterMap(w);
        }

        /// <summary>A transit line is being drawn: buildings sink flat so the streets show.</summary>
        public bool transitDraft;
        public string overlay = "none";
        public bool quality = true;
        public void SetOverlay(string o) { overlay = o; ground.overlay = o; roads.trafficOverlay = o == "traffic"; paintVer = ""; }
        public void ForceRepaint() { paintVer = ""; paintMajor = ""; }
        /// <summary>High: sharp shadows and multisampling; normal: lighter for phones.</summary>
        public void SetQuality(bool high)
        {
            quality = high;
            var a = UniversalRenderPipeline.asset;
            if (a != null)
            {
                a.msaaSampleCount = high ? 4 : 1;
                // The page runs at the screen's full pixel density so the HUD is sharp; on phones the city itself is drawn
                // at about 1.5 CSS pixels' worth (1.2 on the lighter setting) and scaled up, which a 3x screen hides well.
                float ratio = Mathf.Max(1f, (Screen.dpi > 0 ? Screen.dpi : NaeDosi.Ui.Css.Dpi) / NaeDosi.Ui.Css.Dpi);
                float phone = Application.isMobilePlatform ? Mathf.Clamp(1.5f / ratio, 0.34f, 1f) : (ratio > 2.01f ? 2f / ratio : 1f);
                a.renderScale = (high ? 1f : 0.8f) * phone;
                // Sharper shadows on the high setting: a finer map and a second cascade near the camera.
                a.mainLightShadowmapResolution = high ? 2048 : 1024;
                a.shadowCascadeCount = high ? 2 : 1;
            }
            QualitySettings.shadows = UnityEngine.ShadowQuality.All;
            sun.shadowResolution = high ? UnityEngine.Rendering.LightShadowResolution.High : UnityEngine.Rendering.LightShadowResolution.Medium;
        }

        public void NoShadows() { sun.shadows = LightShadows.None; }

        /// <summary>The shaders' value noise, baked once: 128×128 random lattice values, 8 texels per cell, smoothstep between them,
        /// repeating. Sampled bilinearly it matches the per-pixel hash noise at a fraction of the cost on a phone.</summary>
        static void MakeNoise()
        {
            const int P = 128, R = 8, S = P * R;
            var lat = new float[P * P];
            var rnd = new System.Random(20291);
            for (int k = 0; k < lat.Length; k++) lat[k] = (float)rnd.NextDouble();
            var px = new byte[S * S];
            var wt = new float[R];
            for (int k = 0; k < R; k++) { float f = (k + 0.5f) / R; wt[k] = f * f * (3 - 2 * f); }
            for (int y = 0; y < S; y++)
            {
                int iy = y / R, y1 = (iy + 1) % P; float fy = wt[y % R];
                for (int x = 0; x < S; x++)
                {
                    int ix = x / R, x1 = (ix + 1) % P; float fx = wt[x % R];
                    float a = lat[iy * P + ix], b = lat[iy * P + x1], c = lat[y1 * P + ix], d = lat[y1 * P + x1];
                    float v = (a + (b - a) * fx) + ((c + (d - c) * fx) - (a + (b - a) * fx)) * fy;
                    px[y * S + x] = (byte)Mathf.Clamp(Mathf.RoundToInt(v * 255f), 0, 255);
                }
            }
            var tex = new Texture2D(S, S, TextureFormat.R8, false, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear, name = "Noise" };
            tex.LoadRawTextureData(px);
            tex.Apply(false, true);
            Shader.SetGlobalTexture("_NoiseTex", tex);
        }

        // The view instanced meshes are culled against; picked again only when the camera has moved.
        readonly Plane[] cullPlanes = new Plane[6];
        Vector3 cullPos; Quaternion cullRot; float cullAspect, cullFov;
        void SetCullCamera()
        {
            var c = view.cam; var t = c.transform;
            if (Instances.planes == null || t.position != cullPos || t.rotation != cullRot || c.aspect != cullAspect || c.fieldOfView != cullFov)
            {
                cullPos = t.position; cullRot = t.rotation; cullAspect = c.aspect; cullFov = c.fieldOfView;
                GeometryUtility.CalculateFrustumPlanes(c, cullPlanes);
                Instances.planes = cullPlanes; Instances.camPos = cullPos; Instances.camVer++;
            }
        }

        Camera mainCam;

        /// <summary>A paused city that nobody touches changes only by the clouds' shade, so it's drawn 15 times a second instead
        /// of 60: the phone stays cooler (heat, not any one picture setting, was what slowed it most). Any touch, key, wheel or
        /// camera move brings 60 back on that frame. ?prof&noidle turns this off.</summary>
        public bool idleOff;
        public bool Idle { get; private set; }
        float stillFor; Vector3 paceCamPos; Quaternion paceCamRot;
        const int IDLE_FPS = 15;
        void PaceFrames()
        {
            var t = mainCam != null ? mainCam.transform : null;
            bool camMoved = t != null && (t.position != paceCamPos || t.rotation != paceCamRot);
            if (t != null) { paceCamPos = t.position; paceCamRot = t.rotation; }
            bool busy = speed > 0 || idleOff || benchOn || camMoved || InputActive();
            stillFor = busy ? 0 : stillFor + Time.unscaledDeltaTime;
            bool idle = stillFor > 1f;
            if (idle != Idle) { Idle = idle; Application.targetFrameRate = idle ? IDLE_FPS : 60; }
        }
        static bool InputActive()
        {
            var p = Pointer.current;
            if (p != null && (p.press.isPressed || p.press.wasPressedThisFrame || p.press.wasReleasedThisFrame || p.delta.ReadValue().sqrMagnitude > 0)) return true;
            var m = Mouse.current; if (m != null && m.scroll.ReadValue().sqrMagnitude > 0) return true;
            var k = Keyboard.current; if (k != null && (k.anyKey.isPressed || k.anyKey.wasPressedThisFrame)) return true;
            var ts = Touchscreen.current; if (ts != null && (ts.primaryTouch.press.isPressed || ts.primaryTouch.press.wasPressedThisFrame)) return true;
            return false;
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern float CanvasDpr(float v);
#else
        static float CanvasDpr(float v) => 1;
#endif

        /// <summary>?prof=0&bench: on the player's own phone, try each picture setting for a few seconds with the city paused
        /// and the camera still, then show what a frame took under each (the cloud has no GPU to weigh these).</summary>
        public string benchText;
        bool benchOn;
        public void StartBench() => StartCoroutine(Bench());
        System.Collections.IEnumerator Bench()
        {
            if (!finishSought) { finishSought = true; finish = FindFinish(); }
            benchOn = true;
            float dpr0 = CanvasDpr(0); int mask0 = mainCam.cullingMask;
            var a = UniversalRenderPipeline.asset;
            float rs0 = a != null ? a.renderScale : 1; int style0 = artStyle; var sh0 = sun.shadows;
            int smap0 = a != null ? a.mainLightShadowmapResolution : 1024;
            void Reset() { artStyle = 2; inkOff = false; sun.shadows = sh0; Shader.SetGlobalFloat("_OldNoise", 0); if (a != null) { a.renderScale = rs0; a.mainLightShadowmapResolution = smap0; } if (finish != null) finish.SetActive(true); mainCam.cullingMask = mask0; if (CanvasDpr(0) != dpr0) CanvasDpr(dpr0); }
            // Each setting is weighed against plain 실사 in short turns (base, setting, base, setting ...), so a phone
            // heating up over the run slows both alike and the ratio still holds. ASCII names: the overlay font has no Korean.
            var cases = new (string name, Action set)[]
            {
                ("lowpoly", () => artStyle = 0),
                ("old-noise", () => Shader.SetGlobalFloat("_OldNoise", 1)),
                ("no-ink-normals", () => inkOff = true),
                ("no-finish-pass", () => { if (finish != null) finish.SetActive(false); }),
                ("no-shadow", () => sun.shadows = LightShadows.None),
                ("shadowmap-512", () => { if (a != null) a.mainLightShadowmapResolution = 512; }),
                ("res x0.85", () => { if (a != null) a.renderScale = rs0 * 0.85f; }),
                ("res x0.7", () => { if (a != null) a.renderScale = rs0 * 0.7f; }),
                // What a frame costs with no city in it at all: the HUD, the finish pass and handing the full-density canvas to the browser.
                ("city hidden", () => mainCam.cullingMask = 0),
                ("city hidden no-finish", () => { mainCam.cullingMask = 0; if (finish != null) finish.SetActive(false); }),
                // Half the canvas density with the city drawn at the same pixels (render scale doubled): only the canvas, its
                // final copy and the HUD get cheaper. (The HUD looks softer while this runs.)
                ("canvas x0.5 same city", () => { CanvasDpr(dpr0 * 0.5f); if (a != null) a.renderScale = Mathf.Min(2f, rs0 * 2f); }),
            };
            const int ROUNDS = 4; const float SETTLE = 0.6f, WINDOW = 1.6f;
            float measured = 0, settled = 0;
            var sb = new System.Text.StringBuilder($"BENCH2 {Screen.width}x{Screen.height} rs {rs0:0.00} {(finish != null ? "" : "(no finish pass) ")}- each vs real, taken in turns. setting / real ms = ratio. Do not touch.\n");
            System.Collections.IEnumerator Window(Action set)
            {
                Reset(); set();
                float t0 = Time.realtimeSinceStartup;
                while (Time.realtimeSinceStartup - t0 < SETTLE) yield return null;
                float sum = 0; int n = 0; t0 = Time.realtimeSinceStartup;
                while (Time.realtimeSinceStartup - t0 < WINDOW) { yield return null; sum += Time.unscaledDeltaTime * 1000; n++; }
                measured = sum; settled = n;
            }
            float firstBase = 0, lastBase = 0;
            foreach (var (name, set) in cases)
            {
                float bs = 0, bn = 0, vs = 0, vn = 0;
                for (int r = 0; r < ROUNDS; r++)
                {
                    benchText = sb + $"measuring: {name} ({r + 1}/{ROUNDS})";
                    // alternate which goes first so a steady rise in heat doesn't favour one side
                    bool baseFirst = r % 2 == 0;
                    yield return Window(baseFirst ? (Action)(() => { }) : set); if (baseFirst) { bs += measured; bn += settled; } else { vs += measured; vn += settled; }
                    yield return Window(baseFirst ? set : () => { }); if (baseFirst) { vs += measured; vn += settled; } else { bs += measured; bn += settled; }
                }
                float bAvg = bs / Mathf.Max(1, bn), vAvg = vs / Mathf.Max(1, vn);
                if (firstBase == 0) firstBase = bAvg; lastBase = bAvg;
                sb.Append($"{name}: {vAvg:0.0} / {bAvg:0.0} = x{vAvg / Mathf.Max(0.01f, bAvg):0.00}\n");
                Debug.Log($"BENCH2 {name} variant {vAvg:0.0} base {bAvg:0.0} ratio {vAvg / Mathf.Max(0.01f, bAvg):0.00}");
            }
            sb.Append($"real at start {firstBase:0.0} ms, at end {lastBase:0.0} ms (heat drift)\n");
            Reset(); artStyle = style0; benchOn = false;
            benchText = sb.ToString();
        }

        /// <summary>?prof&noink: skip the normals pass the ink lines read (the whole city drawn once more).</summary>
        public bool inkOff;
        static FullScreenPassRendererFeature finish;
        static bool finishSought;
        bool inkNormals = true;
        public bool InkNormals => inkNormals;
        /// <summary>The "Finish" full-screen pass (ink, colour, tilt-shift). FindObjectsOfTypeAll does not see it in a web
        /// player, so read it from the live renderer's own feature list first.</summary>
        static FullScreenPassRendererFeature FindFinish()
        {
            try
            {
                var r = UniversalRenderPipeline.asset != null ? UniversalRenderPipeline.asset.scriptableRenderer : null;
                var prop = typeof(ScriptableRenderer).GetProperty("rendererFeatures", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
                if (r != null && prop?.GetValue(r) is List<ScriptableRendererFeature> list)
                    foreach (var f in list) if (f is FullScreenPassRendererFeature fs) return fs;
            }
            catch (Exception e) { Debug.LogWarning("Finish pass lookup: " + e.Message); }
            foreach (var f in Resources.FindObjectsOfTypeAll<FullScreenPassRendererFeature>()) return f;
            return null;
        }
        void SetInkNormals(bool on)
        {
            if (!finishSought) { finishSought = true; finish = FindFinish(); }
            if (finish != null) finish.requirements = on ? ScriptableRenderPassInput.Depth | ScriptableRenderPassInput.Normal : ScriptableRenderPassInput.Depth;
            Shader.SetGlobalFloat("_InkNormals", on ? 1 : 0);
            inkNormals = on;
        }

        /// <summary>?prof: the latest PROF line in the corner, so it can be read on a phone.</summary>
        void OnGUI()
        {
            if (!Prof.On || (Prof.last == "" && benchText == null)) return;
            var st = new GUIStyle(GUI.skin.label) { fontSize = Mathf.Max(12, Screen.height / 70), wordWrap = true };
            st.normal.textColor = Color.black;
            GUI.color = new Color(1, 1, 1, 0.85f);
            GUI.DrawTexture(new Rect(4, Screen.height * 0.55f, Screen.width - 8, Screen.height * 0.44f), Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(10, Screen.height * 0.55f + 4, Screen.width - 20, Screen.height * 0.44f - 8), benchText ?? Prof.last.Replace("; ", " · "), st);
        }

        static float Smooth(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3 - 2 * t); }
        static Color Lerp(Color a, Color b, float t) => new Color(a.r + (b.r - a.r) * t, a.g + (b.g - a.g) * t, a.b + (b.b - a.b) * t);

        float night;
        Vector3 sunDir = Vector3.down;
        float shadowDist;

        /// <summary>Daylight from the real sun over Seoul (37.5°N) on the game's date.</summary>
        void Lighting(double clock, int gameDay)
        {
            double doy = (((gameDay + 59) % 360) * 365) / 360.0;
            double decl = 23.44 * Math.PI / 180 * Math.Sin(2 * Math.PI * (284 + doy) / 365);
            double lat = 37.5 * Math.PI / 180, H = (clock - 12.5) * 15 * Math.PI / 180;
            double sinEl = Math.Sin(lat) * Math.Sin(decl) + Math.Cos(lat) * Math.Cos(decl) * Math.Cos(H);
            float elDeg = (float)(Math.Asin(sinEl) * 180 / Math.PI);
            double azm = Math.Atan2(Math.Sin(H), Math.Cos(H) * Math.Sin(lat) - Math.Tan(decl) * Math.Cos(lat)) + Math.PI;
            float day = Smooth(-3, 8, elDeg);
            night = 1 - Smooth(-5, 5, elDeg);
            float dusk = Mathf.Max(0, 1 - Mathf.Abs(elDeg - 3) / 9) * (day > 0.02f ? 1 : 0.4f);
            double el = day > 0.01 ? Math.Max(0.12, sinEl) : 0.8;
            double ce = Math.Sqrt(1 - el * el);
            double dx = day > 0.01 ? Math.Sin(azm) * ce : 0.3, dz = day > 0.01 ? -Math.Cos(azm) * ce : 0.4;
            // Towards the sun, in Unity space (web z mirrored).
            var toSun = new Vector3((float)dx, (float)el, (float)-dz).normalized;
            // The sun steps rather than glides: a shadow map re-aimed every frame makes every shadow edge crawl. Small steps
            // (half a degree) keep the day's sweep but leave the shadows still in between.
            if (Vector3.Angle(sunDir, toSun) > 0.5f) { sunDir = toSun; sun.transform.rotation = Quaternion.LookRotation(-toSun); }
            // three.js lights divide by π in the BRDF; Unity's don't.
            sun.intensity = (0.22f + day * 2.4f) / Mathf.PI * (artStyle == 2 ? 1.2f : 1f);
            Color sc = day < 0.1f ? new Color(0.6f, 0.7f, 1f) : new Color(1, 0.9f - dusk * 0.18f, 0.77f - dusk * 0.32f);
            sun.color = sc.gamma;
            // Hemisphere light plus the web's soft studio environment (RoomEnvironment, bright from above).
            float hemi = (0.22f + day * 0.6f) / Mathf.PI, env = (0.12f + day * 0.4f) * envGain;
            Color skyC = MeshKit.Lin("#dbe8f2"), gnd = MeshKit.Lin("#8a7a58"), envC = MeshKit.Lin("#f4f1ec");
            RenderSettings.ambientSkyColor = (skyC * hemi + envC * env * upGain).gamma;
            RenderSettings.ambientEquatorColor = (Lerp(skyC, gnd, 0.5f) * hemi + envC * env).gamma;
            RenderSettings.ambientGroundColor = (gnd * hemi + envC * env * 0.6f).gamma;
            // The same studio environment in reflections: glass, car paint and a soft sheen on everything.
            if (Mathf.Abs(env - lastEnv) > 0.002f)
            {
                lastEnv = env;
                for (int f = 0; f < 6; f++)
                {
                    float k = f == 2 ? 1.3f : f == 3 ? 0.5f : 0.9f;
                    var px = new Color[16 * 16];
                    for (int i = 0; i < px.Length; i++) px[i] = envC * env * k * reflGain;
                    reflCube.SetPixels(px, (CubemapFace)f);
                }
                reflCube.Apply(true);
            }
            Color top = Lerp(Lerp(MeshKit.Lin("#071022"), MeshKit.Lin("#3f84cc"), day), MeshKit.Lin("#5d5f9c"), Mathf.Min(0.6f, dusk * 0.7f));
            Color hor = Lerp(Lerp(MeshKit.Lin("#16223a"), MeshKit.Lin("#cde3ef"), day), MeshKit.Lin("#f2a874"), Mathf.Min(0.75f, dusk * 0.85f));
            Color sunC = Lerp(MeshKit.Lin("#fff1d6"), MeshKit.Lin("#ffb070"), Mathf.Min(1, dusk));
            skyMat.SetVector("_SkyTop", (Vector4)top); skyMat.SetVector("_SkyHorizon", (Vector4)hor);
            skyMat.SetVector("_SunDir", toSun); skyMat.SetVector("_SunColor", (Vector4)sunC); skyMat.SetFloat("_Night", night);
            RenderSettings.fogColor = hor.gamma;
            RenderSettings.fogStartDistance = (float)(view.dist * 1.25);
            RenderSettings.fogEndDistance = (float)(view.dist * 4.2 + 650);
            bloom.intensity.Override(night * 0.45f * 2f);
            Shader.SetGlobalFloat(NIGHT, night);
            Shader.SetGlobalVector("_Fade", new Vector4((float)(view.dist * 1.1), (float)(view.dist * 3.6), 0, 0));
            Shader.SetGlobalFloat("_InkStrength", artStyle == 2 ? 0.12f : (artStyle == 1 ? 0.9f : 0.55f) - night * 0.2f);
            Shader.SetGlobalFloat("_Real", artStyle == 2 ? 1 : 0);
            bool real = artStyle == 2;
            if (real != realMeshes || ground != realFor) { realMeshes = real; realFor = ground; ground?.SetReal(real); roads?.SetReal(real); vehicles?.SetReal(real); people?.SetReal(real); } BuildingView.Real = real;
            Shader.SetGlobalFloat("_ArtStyle", artStyle);
            bool wantInk = !inkOff; if (wantInk != inkNormals || !finishSought) SetInkNormals(wantInk);
            Shader.SetGlobalFloat("_TiltShift", tiltShift ? 1 : 0);
            Shader.SetGlobalFloat("_TiltFocus", 0.47f);
            Shader.SetGlobalVector("_SkyTopC", (Vector4)top); Shader.SetGlobalVector("_SkyHorizonC", (Vector4)hor);
            // Shadow reach follows the zoom in steps of 25%, not continuously: every change resizes the shadow map's texels,
            // which reads as shimmering while zooming.
            if (UniversalRenderPipeline.asset != null)
            {
                float want = (float)Math.Min(1600, Math.Max(300, view.dist * 2.6));
                if (shadowDist == 0 || want > shadowDist || want < shadowDist / 1.6f)
                {
                    shadowDist = Mathf.Min(1600f, 300f * Mathf.Pow(1.25f, Mathf.Ceil(Mathf.Log(want / 300f) / Mathf.Log(1.25f))));
                    UniversalRenderPipeline.asset.shadowDistance = shadowDist;
                }
            }
        }

        void Update()
        {
            PaceFrames();
            float dt = Mathf.Min(0.1f, Time.deltaTime);
            Prof.Begin("sim"); SimLoop.tick(sim, dt, speed); Prof.End();
            var w = sim.w;
            view.Update(dt);
            sky.transform.position = view.cam.transform.position;
            Shader.SetGlobalFloat(TIME0, Time.time);
            Prof.Begin("lighting"); Lighting(dayLock ? 14 : sim.clock, w.day); Prof.End();

            string bk = $"{w.ver.transit}:{w.ver.roads}:{w.lines.Count}";
            if (bk != busKey)
            {
                busKey = bk;
                busCells = new HashSet<int>();
                foreach (var l in w.lines) if (l.kind == "bus") { var route = Transit.busRoute(w, l.stops, l.id); if (route != null) foreach (int n in route) if (n < Graph.NN) busCells.Add(n); }
            }
            int month = SimLoop.calendarMonth(w.day);
            Prof.Begin("roads"); roads.Update(w, bk, busCells, month, night); Prof.End();
            Prof.Begin("groundShape"); ground.Shape(w); Prof.End();
            ground.month = month;
            float want = month == 12 ? 0.45f : month == 1 ? 0.9f : month == 2 ? 0.6f : 0;
            snow += (want - snow) * Mathf.Min(1, dt * 0.8f);
            Shader.SetGlobalFloat(SNOW, snow);
            Prof.Begin("buildings"); buildings.Update(w, night); Prof.End();
            // Laying out a line (or looking at the transit map): buildings sink flat.
            float want2 = transitDraft || overlay == "transit" ? 0.04f : 1f;
            var bs = buildings.root.transform.localScale;
            if (Mathf.Abs(bs.y - want2) > 0.001f) buildings.root.transform.localScale = new Vector3(1, bs.y + (want2 - bs.y) * Mathf.Min(1, dt * 8), 1);
            // Roads, zones and the season repaint the ground at once; buildings growing on their own are gathered up and
            // repainted at most once a second (each repaint is a pass over the whole map).
            string major = $"{w.ver.roads}:{w.ver.zones}:{month}";
            string ver = $"{major}:{w.ver.buildings}";
            paintTimer -= dt; paintCool -= dt;
            bool now = major != paintMajor || (ver != paintVer && paintCool <= 0) || (overlay != "none" && paintTimer <= 0);
            if (now)
            {
                paintTimer = 0.5f; paintCool = 1f;
                paintVer = ver; paintMajor = major;
                Prof.Begin("groundPaint"); ground.Paint(w); ground.PlantTrees(w); Prof.End();
            }
            // Snow lying on the roads (row 0 is the map's north edge, as the shader reads it); a pass over the whole map, so
            // a few times a second is plenty.
            if ((snowTimer -= dt) <= 0)
            {
                snowTimer = 0.25f;
                var px = roadSnow.GetPixelData<byte>(0);
                bool any = false;
                for (int i = 0; i < N * N; i++) { byte v = (byte)Math.Min(255, w.snow[i] * 2.55); if (px[i] != v) { px[i] = v; any = true; } }
                if (any) roadSnow.Apply(false);
            }

            double pace = speed * SimLoop.GAME_PACE;
            Synth.Night(night);
            Prof.Begin("vehicles"); vehicles.Update(w, sim.tr); Prof.End();
            Prof.Begin("streets"); streets.Update(w, sim.tr.clock, view.dist); Prof.End();
            Prof.Begin("people"); people.Update(w, sim.tr, dt, pace, night, view.dist, vehicles.spots); Prof.End();
            var ui = NaeDosi.Ui.CityUi.I;
            transit.showRoutes = transitDraft || overlay == "transit";
            Prof.Begin("transit"); transit.Update(w, w.day * SimLoop.DAY_SECONDS + sim.acc, ui != null ? ui.draft : null, vehicles.busPoses); Prof.End();
            Prof.Begin("effects"); effects.Update(w, dt, view.tx, view.tz, night); Prof.End();
            iconTimer -= dt;
            Prof.Begin("badges");
            if (iconTimer <= 0)
            {
                iconTimer = 0.5f;
                badges.UpdateIcons(w, overlay == "power" || overlay == "water", overlay == "parking");
                badges.UpdateJams(w);
                if ((stallTimer -= 0.5f) <= 0) { stallTimer = 3; badges.UpdateStalls(w); }
            }
            Prof.End();
            badges.hidden = transitDraft || overlay == "transit";
            Prof.Begin("draw");
            SetCullCamera();
            ground.Draw();
            roads.Draw();
            buildings.Draw();
            vehicles.Draw();
            people.Draw();
            streets.Draw();
            transit.Draw();
            effects.Draw();
            badges.Draw();
            if (quality) { UpdateClouds(); clouds.Draw(); }
            Prof.End();
            Prof.Frame(Time.unscaledDeltaTime * 1000, 3, () => $"day {w.day} pop {w.stats.pop} cars {sim.tr.cars.Count} speed {speed} | style {artStyle} ink {(InkNormals ? 1 : 0)} rs {(UniversalRenderPipeline.asset != null ? UniversalRenderPipeline.asset.renderScale : 0):0.00} {Screen.width}x{Screen.height}{(Idle ? " idle" : "")}");
        }

        /// <summary>
        /// Clouds that only cast shadows (render/atmosphere.ts): seen from above a city they read as boulders, so only
        /// their shade drifts across the town.
        /// </summary>
        void MakeClouds()
        {
            var sh = new MeshKit.Shape();
            foreach (var (x, y, z, r) in new[] { (0f, 0f, 0f, 22f), (20f, -3f, 4f, 16f), (-18f, -4f, -3f, 15f), (6f, 6f, -8f, 13f), (-6f, 3f, 10f, 12f) })
                sh.Ico(r, new Vector3(x, y, -z), Color.white, new Vector3(1, 0.55f, 1));
            var m = new Material(shader) { enableInstancing = true }; m.SetFloat("_Mode", 1);
            clouds = new Instances(sh.ToMesh("cloud"), m) { shadowsOnly = true, cull = false };
            long seed = 7;
            double rnd() { seed = seed * 16807 % 2147483647; return seed / 2147483647.0; }
            float S = N * CELL;
            for (int i = 0; i < 14; i++) cloudSeeds.Add(((float)(rnd() * S * 1.6 - S * 0.3), (float)(rnd() * S), (float)(210 + rnd() * 70), (float)(0.8 + rnd() * 1.1), (float)(rnd() * 6.28)));
        }

        void UpdateClouds()
        {
            float S = N * CELL, span = S * 1.8f, t = Time.time;
            var mats = new List<Matrix4x4>();
            foreach (var c in cloudSeeds)
            {
                float x = ((c.x + t * 6) % span + span) % span - S * 0.4f;
                mats.Add(Matrix4x4.TRS(MeshKit.P(x, c.y, c.z), Quaternion.Euler(0, -c.r * Mathf.Rad2Deg, 0), Vector3.one * c.s));
            }
            clouds.Set(mats, null);
        }

        /// <summary>How far each water cell is from the shore (in cells, up to 8): the water shader's depth and foam.</summary>
        void WaterMap(World w)
        {
            if (waterMap == null) { waterMap = new Texture2D(N, N, TextureFormat.R8, false, true) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp }; Shader.SetGlobalTexture("_WaterMap", waterMap); }
            var d = new int[N * N]; var q = new Queue<int>();
            for (int i = 0; i < N * N; i++) { if (w.ground[i] == Ground.Water) d[i] = 99; else { d[i] = 0; q.Enqueue(i); } }
            while (q.Count > 0)
            {
                int i = q.Dequeue(), x = i % N, y = i / N;
                foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                {
                    int nx = x + dx, ny = y + dy;
                    if (nx < 0 || ny < 0 || nx >= N || ny >= N) continue;
                    int j = ny * N + nx;
                    if (d[j] > d[i] + 1) { d[j] = d[i] + 1; q.Enqueue(j); }
                }
            }
            var px = waterMap.GetPixelData<byte>(0);
            for (int i = 0; i < N * N; i++) px[i] = (byte)(Math.Min(8, d[i]) * 255 / 8);
            waterMap.Apply(false);
        }

        /// <summary>Put the camera straight on a view (for comparison shots).</summary>
        public static void Shot(double x, double z, double dist, double yaw, double pitch) { I.view.Jump(x, z, dist, yaw, pitch); I.dayLock = true; }
    }
}
