// PC 카메라: WASD·방향키 이동, Q/E 돌리기, 휠 확대(한 칸 약 25%, +/- 키도), 오른쪽 끌기 돌리기·기울이기, 가운데 끌기 옮기기.
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;

namespace HandCity
{
    public class CamCtl
    {
        public readonly Camera Cam;
        public Vector3 Pivot;
        public float Yaw = 25, Pitch = 48, Dist = 170;
        Vector2 lastMouse; bool rot, pan; Vector3 panGrab;
        float zoomTo = -1, lastWheel = -9;
        public const float ZoomStep = .25f, MinDist = 12, MaxDist = 950;
        public static bool Log;

        public CamCtl(Camera cam) { Cam = cam; Cam.fieldOfView = 40; Apply(); }

        public void Update(float dt, bool pointerFree)
        {
            var kb = Keyboard.current; var ms = Mouse.current;
            if (kb != null && !Ui.Typing)
            {
                var mv = Vector2.zero;
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) mv.y += 1;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) mv.y -= 1;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) mv.x += 1;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) mv.x -= 1;
                float sp = Dist * .9f * (kb.leftShiftKey.isPressed ? 2.5f : 1);
                var f = Quaternion.Euler(0, Yaw, 0); Pivot += f * new Vector3(mv.x, 0, mv.y) * sp * dt;
                if (kb.qKey.isPressed) Yaw += 70 * dt; if (kb.eKey.isPressed) Yaw -= 70 * dt;
                if (kb.rKey.isPressed && !kb.ctrlKey.isPressed) Pitch = Mathf.Min(88, Pitch + 40 * dt); if (kb.fKey.isPressed) Pitch = Mathf.Max(15, Pitch - 40 * dt);
            }
            if (ms != null)
            {
                var m = ms.position.ReadValue();
                float wheel = ms.scroll.ReadValue().y;
                if (pointerFree && Mathf.Abs(wheel) > .01f)
                {
                    // 휠 한 칸 = 약 22% (예전엔 휠 값 1에 0.11%라 거의 안 움직였음: 2026-12-19 사용자). 값이 100 단위로 오는 경우도 받음
                    float a = Mathf.Abs(wheel), notch = Mathf.Min(a >= 20 ? a / 100f : a, 3);   // 유니티 웹은 한 칸 = 1
                    if (Time.unscaledTime - lastWheel < .06f) notch *= .35f;   // 터치패드처럼 잘게 쏟아지면 덜 움직임
                    lastWheel = Time.unscaledTime;
                    zoomTo = Mathf.Clamp((zoomTo > 0 ? zoomTo : Dist) * Mathf.Exp(-Mathf.Sign(wheel) * notch * ZoomStep), MinDist, MaxDist);
                    if (Log) Debug.Log($"ZOOM wheel={wheel:0.##} notch={notch:0.##} to={zoomTo:0.#}");
                }
                if (kb != null && !Ui.Typing)
                {
                    bool zin = kb.equalsKey.wasPressedThisFrame || kb.numpadPlusKey.wasPressedThisFrame || kb.pageUpKey.wasPressedThisFrame;
                    bool zout = kb.minusKey.wasPressedThisFrame || kb.numpadMinusKey.wasPressedThisFrame || kb.pageDownKey.wasPressedThisFrame;
                    if (zin || zout) zoomTo = Mathf.Clamp((zoomTo > 0 ? zoomTo : Dist) * Mathf.Exp((zin ? -1 : 1) * ZoomStep * 1.6f), MinDist, MaxDist);
                }
                if (zoomTo > 0)
                {
                    // 부드럽게 따라감. 커서 쪽으로 확대: 확대 전후 커서 아래 땅이 같은 자리에 있게 중심을 옮김
                    var before = Ground(m);
                    Dist = Mathf.Lerp(Dist, zoomTo, 1 - Mathf.Exp(-dt * 16));
                    if (Mathf.Abs(Dist - zoomTo) < Dist * .003f) { Dist = zoomTo; zoomTo = -1; }
                    Apply();
                    if (before.HasValue) { var after = Ground(m); if (after.HasValue) Pivot += before.Value - after.Value; }
                }
                if (ms.rightButton.wasPressedThisFrame && pointerFree) { rot = true; lastMouse = m; }
                if (!ms.rightButton.isPressed) rot = false;
                if (rot) { var d = m - lastMouse; Yaw += d.x * .25f; Pitch = Mathf.Clamp(Pitch - d.y * .2f, 15, 88); lastMouse = m; }
                if (ms.middleButton.wasPressedThisFrame && pointerFree) { var g = Ground(m); if (g.HasValue) { pan = true; panGrab = g.Value; } }
                if (!ms.middleButton.isPressed) pan = false;
                if (pan) { Apply(); var g = Ground(m); if (g.HasValue) Pivot += panGrab - g.Value; }
            }
            Pivot.x = Mathf.Clamp(Pivot.x, -Rules.Half, Rules.Half); Pivot.z = Mathf.Clamp(Pivot.z, -Rules.Half, Rules.Half); Pivot.y = 0;
            Apply();
        }

        public void Apply()
        {
            var rotq = Quaternion.Euler(Pitch, Yaw, 0);
            Cam.transform.position = Pivot + rotq * Vector3.back * Dist;
            Cam.transform.rotation = rotq;
            Cam.nearClipPlane = Mathf.Clamp(Dist * .02f, .3f, 10); Cam.farClipPlane = 5000;
            if (UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset u) u.shadowDistance = Mathf.Clamp(Dist * 2.6f, 90, 1400);
        }

        /// <summary>화면 점 → 땅(높이 0) 위 점.</summary>
        public Vector3? Ground(Vector2 screen)
        {
            var ray = Cam.ScreenPointToRay(screen);
            if (Mathf.Abs(ray.direction.y) < 1e-4f) return null;
            float t = -ray.origin.y / ray.direction.y; if (t < 0) return null;
            return ray.origin + ray.direction * t;
        }
    }
}
