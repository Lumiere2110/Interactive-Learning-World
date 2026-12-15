using TMPro;
using UnityEngine;

namespace ILW.Visualization.Text
{
    /// <summary>
    /// 同梱の日本語フォント Noto Sans JP（SIL OFL 1.1、Assets/ILW/Resources/Fonts）を使う。
    /// Web 版（WebGL）では PC のフォントが使えないため同梱した。同梱フォントが無い場合だけ OS のフォントを使う。
    /// 画面に出す文字がすべてこのフォントにあることは FontCoverageTests が確かめる。
    /// 画面の文字は uGUI の Text（<see cref="Default"/>）、空間の文字は TextMeshPro（<see cref="World"/>）。
    /// 空間の文字に TextMeshPro を使うのは、壁などの奥行きを正しく扱う（壁の向こうから透けない）ため。
    /// </summary>
    public static class Fonts
    {
        /// <summary>同梱フォントの Resources 内の場所。</summary>
        public const string BundledFontPath = "Fonts/NotoSansJP-Regular";
        private static readonly string[] Candidates = { "Yu Gothic UI", "Yu Gothic", "Meiryo UI", "Meiryo", "MS Gothic" };
        private static Font bundled;
        private static bool bundledLoaded;

        /// <summary>同梱の日本語フォント（読めなければ null）。</summary>
        public static Font Bundled
        {
            get
            {
                if (bundledLoaded) return bundled;
                bundledLoaded = true;
                bundled = Resources.Load<Font>(BundledFontPath);
                if (bundled == null) Debug.LogWarning("[ILW] 同梱の日本語フォント " + BundledFontPath + " が読めない。OS のフォントを使う（Web 版では日本語が出ない）。");
                return bundled;
            }
        }
        // 主フォントに無い記号を探しに行く先
        private static readonly string[] SymbolFallbacks = { "Segoe UI Symbol", "Cambria Math", "Segoe UI" };
        private static Font font;
        private static TMP_FontAsset world;

        /// <summary>画面（uGUI）の文字。</summary>
        public static Font Default
        {
            get
            {
                if (font != null) return font;
                font = Bundled;
                if (font == null) font = Font.CreateDynamicFontFromOSFont(Candidates, 32);
                if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                return font;
            }
        }

        /// <summary>空間（TextMeshPro）の文字。同梱フォントから実行時に作る（無ければ OS のフォントから）。</summary>
        public static TMP_FontAsset World
        {
            get
            {
                if (world != null) return world;
                if (Bundled != null) world = TMP_FontAsset.CreateFontAsset(Bundled);
                if (world == null)
                    foreach (var family in Candidates)
                    {
                        world = TMP_FontAsset.CreateFontAsset(family, "Regular");
                        if (world != null) break;
                    }
                if (world == null)
                {
                    Debug.LogWarning("[ILW] 日本語の OS フォントが見つからない。空間の文字は TextMeshPro の既定フォントで表示する（日本語が出ない可能性がある）。");
                    world = TMP_Settings.defaultFontAsset;
                    return world;
                }
                world.name = "ILW_World";
                // 実行時に作ったフォントは代わりのフォントの一覧が空（null）なので作る
                if (world.fallbackFontAssetTable == null) world.fallbackFontAssetTable = new System.Collections.Generic.List<TMP_FontAsset>();
                // 主フォントに無い記号の予備（PC 版だけ。Web 版では OS のフォントが無いので探さない）
                if (Application.platform != RuntimePlatform.WebGLPlayer)
                foreach (var family in SymbolFallbacks)
                {
                    var f = TMP_FontAsset.CreateFontAsset(family, "Regular");
                    if (f != null) world.fallbackFontAssetTable.Add(f);
                }
                return world;
            }
        }

        /// <summary>
        /// 空間に浮かぶ文字（看板・ブースの名前・頂点の名前）。characterSize × 0.64 m がおよその行の高さ。
        /// 表（読める側）は -z 側から見た面。
        /// </summary>
        public static TextMeshPro CreateWorldText(string name, string text, Transform parent, Vector3 localPosition,
            float characterSize, Color color, TextAlignmentOptions alignment = TextAlignmentOptions.Center)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            var tm = go.AddComponent<TextMeshPro>();
            tm.font = World;
            tm.text = text;
            tm.fontSize = characterSize * 64f;
            tm.alignment = alignment;
            tm.textWrappingMode = TextWrappingModes.NoWrap;
            tm.color = color;
            tm.rectTransform.sizeDelta = new Vector2(20f, 5f);
            return tm;
        }
    }
}
