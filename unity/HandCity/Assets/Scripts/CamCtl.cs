// PC 카메라: WASD·방향키 이동, Q/E 돌리기, 휠 확대, 오른쪽 끌기 돌리기·기울이기, 가운데 끌기 옮기기.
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
                    // 커서 쪽으로 확대: 확대 전후 커서 아래 땅이 같은 자리에 있게 중심을 옮김
                    var before = Ground(m);
                    Dist = Mathf.Clamp(Dist * Mathf.Exp(-Mathf.Sign(wheel) * Mathf.Min(Mathf.Abs(wheel), 240) * .0011f), 12, 950);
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
