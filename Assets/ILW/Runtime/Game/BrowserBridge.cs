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

        [DllImport("__Internal")] private static extern void ILW_CopyText(string text, string target);
        [DllImport("__Internal")] private static extern void ILW_SaveFile(string name, string text);
        [DllImport("__Internal")] private static extern void ILW_PickFile(string target);
        /// <summary>文字を写す。結果は target の OnCopied(1 か 0) に返る。写せないときは、手で写せる枠を出す。</summary>
        public static void CopyText(string text, string target) => ILW_CopyText(text, target);
        /// <summary>文字をファイルとしてダウンロードさせる。</summary>
        public static void SaveFile(string name, string text) => ILW_SaveFile(name, text);
        /// <summary>ファイルを選んでもらう。中身は target の OnFileText、読めない理由は OnFileProblem に返る。</summary>
        public static void PickFile(string target) => ILW_PickFile(target);
#else
        public static bool PointerLocked => Cursor.lockState == CursorLockMode.Locked;
        public static void CopyText(string text, string target) => throw new System.NotSupportedException("Web 版だけの機能。");
        public static void SaveFile(string name, string text) => throw new System.NotSupportedException("Web 版だけの機能。");
        public static void PickFile(string target) => throw new System.NotSupportedException("Web 版だけの機能。");
#endif
    }
}
