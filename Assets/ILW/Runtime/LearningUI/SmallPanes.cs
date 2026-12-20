using UnityEngine;
using UnityEngine.UI;

namespace ILW.LearningUI
{
    /// <summary>
    /// スマホで、同じ場所に重ねた欄を上のボタンで 1 つずつ出す（docs/MOBILE_DESIGN.md M4：コード実験室）。
    /// 欄を置く場所は使う側が決める。PC では使わない。
    /// </summary>
    public sealed class SmallPanes
    {
        public const float ButtonHeight = 44f;
        private readonly RectTransform[] panes;
        private readonly Button[] buttons;

        public int Shown { get; private set; }
        public int Count => panes.Length;
        public Button PaneButton(int i) => buttons[i];
        public RectTransform Pane(int i) => panes[i];

        /// <param name="top">ボタンの行の上の端（画面の上から）。</param>
        public SmallPanes(Transform parent, float top, string[] names, string[] labels, RectTransform[] paneRects)
        {
            panes = paneRects;
            buttons = new Button[paneRects.Length];
            var row = UiKit.CreateRect("PaneSwitch", parent, new Vector2(0, 1), new Vector2(1, 1), new Vector2(8, -top - ButtonHeight), new Vector2(-8, -top));
            var h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 6;
            h.childControlWidth = true;
            h.childControlHeight = true;
            h.childForceExpandWidth = true;
            h.childForceExpandHeight = true;
            for (var i = 0; i < paneRects.Length; i++)
            {
                var index = i;
                buttons[i] = UiKit.Button(row, "Pane_" + names[i], labels[i], () => Show(index), 20);
            }
            Show(0);
        }

        public void Show(int index)
        {
            Shown = index;
            for (var i = 0; i < panes.Length; i++)
            {
                panes[i].gameObject.SetActive(i == index);
                UiKit.SetSelected(buttons[i], i == index);
            }
        }
    }
}
