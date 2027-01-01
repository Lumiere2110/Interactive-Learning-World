using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ILW.LearningUI.Guided
{
    /// <summary>意味IDで解決したuGUI対象に、元の色や入力を変更しない4辺の目印をつける。</summary>
    public sealed class LearningFocusOverlay
    {
        private readonly List<GameObject> marks = new List<GameObject>();
        public bool Show(IReadOnlyList<string> ids, IReadOnlyDictionary<string, RectTransform> targets, out string missing)
        {
            Clear();
            missing = null;
            foreach (var id in ids)
            {
                if (!targets.TryGetValue(id, out var target) || target == null || !target.gameObject.activeInHierarchy)
                { missing = id; Clear(); return false; }
                var rect = UiKit.CreateRect("GuideFocus_" + id, target, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                rect.SetAsLastSibling();
                // LayoutGroup のある対象でも目印はレイアウトに影響しない。
                rect.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
                marks.Add(rect.gameObject);
                // 半透明ハイライト面＋4辺枠で、数式項とシミュレーター上の対応箇所を一目で結びつける。
                // 図全体の強調に面を重ねると、中の色と文字がくすむので枠だけにする。
                if (id != "model")
                {
                    var wash = UiKit.CreatePanel("Wash", rect, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                        new Color(UiKit.WarningColor.r, UiKit.WarningColor.g, UiKit.WarningColor.b, 0.14f));
                    wash.raycastTarget = false;
                }
                Edge(rect, "Top", new Vector2(0, 1), Vector2.one, new Vector2(0, -4), Vector2.zero);
                Edge(rect, "Bottom", Vector2.zero, new Vector2(1, 0), Vector2.zero, new Vector2(0, 4));
                Edge(rect, "Left", Vector2.zero, new Vector2(0, 1), Vector2.zero, new Vector2(4, 0));
                Edge(rect, "Right", new Vector2(1, 0), Vector2.one, new Vector2(-4, 0), Vector2.zero);
            }
            return true;
        }
        private static void Edge(Transform root, string name, Vector2 min, Vector2 max, Vector2 offsetMin, Vector2 offsetMax)
        {
            var image = UiKit.CreatePanel(name, root, min, max, offsetMin, offsetMax, UiKit.WarningColor);
            image.raycastTarget = false;
        }
        /// <summary>目印を付けた図が描き直され、目印ごと消えたか。</summary>
        public bool Lost
        {
            get
            {
                foreach (var mark in marks) if (mark == null || !mark.activeInHierarchy) return true;
                return false;
            }
        }

        public void Clear()
        {
            foreach (var mark in marks)
                if (mark != null) { mark.SetActive(false); Object.Destroy(mark); }
            marks.Clear();
        }
    }
}
