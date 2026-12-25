using System;
using UnityEngine;

namespace ILW.LearningUI
{
    /// <summary>文字をクリップボードに写す。Web 版は OS のクリップボードに直接書けないので、Game Core が書き方を差し替える。</summary>
    public static class TextClipboard
    {
        /// <summary>写し方（文, 終わったら呼ぶ：写せたか）。null なら OS のクリップボードに書く。</summary>
        public static Action<string, Action<bool>> Writer { get; set; }

        public static void Copy(string text, Action<bool> done)
        {
            if (Writer != null) { Writer(text, done); return; }
            GUIUtility.systemCopyBuffer = text;
            done(true);
        }
    }
}
