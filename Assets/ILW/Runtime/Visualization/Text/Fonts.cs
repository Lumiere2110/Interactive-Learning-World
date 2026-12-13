using TMPro;
using UnityEngine;

namespace ILW.Visualization.Text
{
    /// <summary>
    /// 日本語と数学記号（∀ ∈ ⊆ ⇒ など）を表示できる OS のフォントを使う。
    /// フォントファイルを同梱しない（ライセンスの確認が要るため）。Windows を初期対象とする（設計書 D6）。
    /// 画面の文字は uGUI の Text（<see cref="Default"/>）、空間の文字は TextMeshPro（<see cref="World"/>）。
    /// 空間の文字に TextMeshPro を使うのは、壁などの奥行きを正しく扱う（壁の向こうから透けない）ため。
    /// </summary>
    public static class Fonts
    {
        private static readonly string[] Candidates = { "Yu Gothic UI", "Yu Gothic", "Meiryo UI", "Meiryo", "MS Gothic" };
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
                font = Font.CreateDynamicFontFromOSFont(Candidates, 32);
                if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                return font;
            }
        }

        /// <summary>空間（TextMeshPro）の文字。OS のフォントから実行時に作る。</summary>
        public static TMP_FontAsset World
        {
            get
            {
                if (world != null) return world;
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
