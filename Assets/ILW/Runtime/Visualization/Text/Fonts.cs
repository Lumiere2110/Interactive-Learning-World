using UnityEngine;

namespace ILW.Visualization.Text
{
    /// <summary>
    /// 日本語と数学記号（∀ ∈ ⊆ ⇒ など）を表示できる OS のフォントを使う。
    /// フォントファイルを同梱しない（ライセンスの確認が要るため）。Windows を初期対象とする（設計書 D6）。
    /// </summary>
    public static class Fonts
    {
        private static readonly string[] Candidates = { "Yu Gothic UI", "Yu Gothic", "Meiryo UI", "Meiryo", "MS Gothic" };
        private static Font font;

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

        /// <summary>空間に浮かぶ文字（看板・ブースの名前）。</summary>
        public static TextMesh CreateWorldText(string name, string text, Transform parent, Vector3 localPosition,
            float characterSize, Color color, TextAnchor anchor = TextAnchor.MiddleCenter)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            var tm = go.AddComponent<TextMesh>();
            tm.font = Default;
            tm.text = text;
            tm.fontSize = 64;
            tm.characterSize = characterSize;
            tm.anchor = anchor;
            tm.alignment = TextAlignment.Center;
            tm.color = color;
            go.GetComponent<MeshRenderer>().sharedMaterial = Default.material;
            return tm;
        }
    }
}
