using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ILW.LearningUI.Guided
{
    public readonly struct GuidedFormulaTerm
    {
        public GuidedFormulaTerm(string key, string label, bool active)
        {
            Key = key;
            Label = label;
            Active = active;
        }
        public string Key { get; }
        public string Label { get; }
        public bool Active { get; }
    }

    public readonly struct GuidedAnswerResult
    {
        public GuidedAnswerResult(bool correct, string mistakeId = null)
        {
            Correct = correct;
            MistakeId = correct ? null : mistakeId;
        }
        public bool Correct { get; }
        public string MistakeId { get; }
    }

    /// <summary>複数教材で共用できる数式チップ・選択式・ステッパー・複数選択UI部品。</summary>
    public static class GuidedAnswerWidgets
    {
        private static readonly Color ChipIdleSim = new Color(0.15f, 0.21f, 0.30f, 1f);
        private static readonly Color ChipActiveSim = new Color(0.21f, 0.43f, 0.72f, 1f);
        private static readonly Color ChipIdleBoard = new Color(0.08f, 0.27f, 0.22f, 1f);
        private static readonly Color ChipActiveBoard = new Color(0.17f, 0.46f, 0.37f, 1f);
        private static readonly Color ChalkCream = new Color(0.96f, 0.94f, 0.86f, 1f);

        /// <summary>数式や論理式の各項をチップ列として描画し、focus["formula.&lt;key&gt;"] へ自動登録する。</summary>
        public static RectTransform FormulaChipBar(Transform parent, string name,
            IReadOnlyList<GuidedFormulaTerm> terms, IDictionary<string, RectTransform> focus, bool blackboardStyle)
        {
            var row = UiKit.Row(parent, name, UiKit.Pick(36f, 28f));
            if (terms == null) return row;
            var idle = blackboardStyle ? ChipIdleBoard : ChipIdleSim;
            var active = blackboardStyle ? ChipActiveBoard : ChipActiveSim;
            var textColor = blackboardStyle ? ChalkCream : UiKit.TextColor;
            int font = UiKit.Pick(17, 14);
            for (int i = 0; i < terms.Count; i++)
            {
                var term = terms[i];
                var chip = UiKit.CreatePanel("FormulaChip_" + term.Key, row, Vector2.zero, Vector2.one,
                    Vector2.zero, Vector2.zero, term.Active ? active : idle);
                var label = UiKit.CreateText("ChipText", chip.transform, term.Label, font, textColor,
                    TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, new Vector2(4, 0), new Vector2(-4, 0));
                label.supportRichText = false;
                label.verticalOverflow = VerticalWrapMode.Overflow;
                if (focus != null && !string.IsNullOrEmpty(term.Key))
                    focus["formula." + term.Key] = chip.rectTransform;
            }
            return row;
        }

        /// <summary>複数行に折り返せる選択ボタングリッド。</summary>
        public static void ChoiceGrid(Transform parent, string name,
            IReadOnlyList<(string id, string label, bool selected, Action onClick)> items, int perRow = 3)
        {
            if (items == null || items.Count == 0) return;
            int step = Mathf.Max(1, perRow);
            int font = UiKit.Pick(17, 14);
            float h = UiKit.Pick(40f, 34f);
            for (int i = 0; i < items.Count; i += step)
            {
                var row = UiKit.Row(parent, name + "_Row" + (i / step), h);
                int end = Mathf.Min(i + step, items.Count);
                for (int j = i; j < end; j++)
                {
                    var item = items[j];
                    var btn = UiKit.Button(row, name + "_" + item.id, item.label, item.onClick, font);
                    UiKit.SetSelected(btn, item.selected);
                }
            }
        }

        /// <summary>±大/±1 ステッパー行。自由実験や数値調整で共通利用できる。</summary>
        public static void StepperRow(Transform parent, string name, string labelText, string valueText,
            Action onMinusBig, Action onMinus, Action onPlus, Action onPlusBig, string bigStepLabel = "5")
        {
            var row = UiKit.Row(parent, name, UiKit.Pick(38f, 32f));
            int font = UiKit.Pick(16, 13);
            var lbl = UiKit.Label(row, name + "_Label", labelText + "：" + valueText, font, UiKit.TextColor);
            lbl.supportRichText = false;
            if (onMinusBig != null) UiKit.Button(row, name + "_MinusBig", "-" + bigStepLabel, onMinusBig, font);
            if (onMinus != null) UiKit.Button(row, name + "_Minus1", "-1", onMinus, font);
            if (onPlus != null) UiKit.Button(row, name + "_Plus1", "+1", onPlus, font);
            if (onPlusBig != null) UiKit.Button(row, name + "_PlusBig", "+" + bigStepLabel, onPlusBig, font);
        }
    }
}
