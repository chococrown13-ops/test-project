#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

using UnityEngine;

namespace NaeDosi.Ui
{
    /// <summary>
    /// How many screen dots make one CSS pixel's worth of inch. Browsers report 96 dpi per CSS pixel; a phone app gets the panel's
    /// true density, where a phone's CSS pixel is about 1/160 inch: so the app sizes its HUD the way the phone browser does.
    /// </summary>
    public static class Css
    {
        public static float Dpi => Application.isMobilePlatform && Application.platform != RuntimePlatform.WebGLPlayer ? 160f : 96f;
    }

    /// <summary>How far the phone's notch, rounded corners and home bar reach into the screen, in CSS pixels.</summary>
    public static class SafeArea
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern float SafeInset(int side);
        public static float Top => SafeInset(0);
        public static float Right => SafeInset(1);
        public static float Bottom => SafeInset(2);
        public static float Left => SafeInset(3);
#else
        // The app on a phone: Unity's own safe area, in pixels, turned into the same CSS pixels the web version uses.
        static float K => Screen.dpi > 0 ? Screen.dpi / Css.Dpi : 1f;
        public static float Top => (Screen.height - Screen.safeArea.yMax) / K;
        public static float Bottom => Screen.safeArea.yMin / K;
        public static float Left => Screen.safeArea.xMin / K;
        public static float Right => (Screen.width - Screen.safeArea.xMax) / K;
#endif
    }
}
