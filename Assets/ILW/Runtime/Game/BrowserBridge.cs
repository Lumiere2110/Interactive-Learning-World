using UnityEngine;
#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace ILW.Game
{
    /// <summary>Web 版だけで使う、ブラウザへの問い合わせ（Plugins/ILWBrowser.jslib）。</summary>
    internal static class BrowserBridge
    {
        public static bool IsWeb => Application.platform == RuntimePlatform.WebGLPlayer;

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern int ILW_IsPointerLocked();
        /// <summary>マウスが画面に閉じ込められている（ブラウザに聞く）。</summary>
        public static bool PointerLocked => ILW_IsPointerLocked() == 1;
#else
        public static bool PointerLocked => Cursor.lockState == CursorLockMode.Locked;
#endif
    }
}
