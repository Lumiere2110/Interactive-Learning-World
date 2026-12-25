using System.Collections.Generic;
using System.Linq;
using ILW.Learning.Core;
using ILW.LearningUI;
using UnityEngine;
using UnityEngine.UI;

namespace ILW.ExperimentUI
{
    /// <summary>「1 理論」の文の欄。長い文も最後まで読めるように縦に流せる（スマホは欄の外側が流れるので、そのまま置く）。</summary>
    public static class TheoryBox
    {
        private static readonly Color FormulaColor = new Color(0.61f, 0.78f, 1f);
        /// <summary>分数などの形で見せる式がある教材か。</summary>
        public static bool HasLayout(LessonDefinition def) => def.Formulas.Any(f => f.Layout != null);

        public static Text Create(Transform column) => Create(column, new LessonFormula[0]);

        /// <summary>式の一覧（分数などの形で見せる）を先に置き、その下に文を置く。</summary>
        public static Text Create(Transform column, IReadOnlyList<LessonFormula> formulas)
        {
            var box = UiKit.SmallScreen ? UiKit.PlainColumn(column, "TheoryBox") : UiKit.ScrollColumn(column, "TheoryBox");
            for (var i = 0; i < formulas.Count; i++)
            {
                var f = formulas[i];
                UiKit.Label(box, "FormulaName_" + i, "<b>" + f.Name + "</b>", 17, UiKit.TextColor);
                if (f.Layout != null) FormulaView.Create(box, "Formula_" + i, f.Layout, 21, FormulaColor);
                else UiKit.SetWrapped(UiKit.Label(box, "Formula_" + i, "", 17, FormulaColor), f.Expression);
                UiKit.SetWrapped(UiKit.Label(box, "FormulaMeaning_" + i, "", 16, UiKit.SubTextColor), f.Meaning);
            }
            var text = UiKit.Label(box, "Theory", "", 17, UiKit.TextColor);
            text.lineSpacing = 1.1f;
            return text;
        }
    }
}
