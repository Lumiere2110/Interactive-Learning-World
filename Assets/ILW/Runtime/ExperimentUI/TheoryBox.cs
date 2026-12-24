using ILW.LearningUI;
using UnityEngine;
using UnityEngine.UI;

namespace ILW.ExperimentUI
{
    /// <summary>「1 理論」の文の欄。長い文も最後まで読めるように縦に流せる（スマホは欄の外側が流れるので、そのまま置く）。</summary>
    public static class TheoryBox
    {
        public static Text Create(Transform column)
        {
            var box = UiKit.SmallScreen ? UiKit.PlainColumn(column, "TheoryBox") : UiKit.ScrollColumn(column, "TheoryBox");
            var text = UiKit.Label(box, "Theory", "", 17, UiKit.TextColor);
            text.lineSpacing = 1.1f;
            return text;
        }
    }
}
