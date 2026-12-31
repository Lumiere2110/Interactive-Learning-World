using System.Collections.Generic;
using System.Linq;
using ILW.Algo.Core;
using ILW.Visualization.LowPoly;
using ILW.Visualization.Text;
using UnityEngine;

namespace ILW.Lab.Runtime
{
    /// <summary>
    /// 「呼び出しの木の装置」（基礎研究室の再帰）：関数を呼ぶたびに箱「fib(3)」を出し、呼んだ側から線でつなぐ。
    /// 戻った呼び出しは緑にして返した値「= 2」を出す。右の列は呼び出しの積み重ね（上が今）、下の行は calls と、引数ごとの呼んだ回数。
    /// 出すのはエンジンの記録（Call・Leave）から作った呼び出しの木だけで、自分では計算しない。箱の位置は全部の呼び出しの木で決めるので、途中で動かない。
    /// </summary>
    public sealed class CallTreeDevice : MonoBehaviour
    {
        public const float BaseY = ArrayDevice.BaseY;
        public const float Width = ArrayDevice.Width;

        private Transform frame;
        private Mesh box;
        private readonly Dictionary<int, Vector3> positions = new Dictionary<int, Vector3>();
        private readonly Dictionary<int, BarRole> roles = new Dictionary<int, BarRole>();
        private readonly List<string> labels = new List<string>();
        private readonly List<string> frameTexts = new List<string>();

        /// <summary>出した箱（呼び出しの番号 → 位置）。</summary>
        public IReadOnlyCollection<int> ShownCalls => positions.Keys.ToList();
        public Vector3 PositionOf(int id) => positions[id];
        /// <summary>箱の色の役割：今の呼び出しは黄色（Compared）、まだ戻っていない呼び出しは紫（Pointed）、戻った呼び出しは緑（Fixed）。</summary>
        public BarRole RoleOf(int id) => roles.TryGetValue(id, out var r) ? r : BarRole.Normal;
        /// <summary>箱の文字（「fib(3) = 2」など。呼び出しの順）。</summary>
        public IReadOnlyList<string> Labels => labels;
        public IReadOnlyList<string> FrameTexts => frameTexts;
        /// <summary>下の行（引数ごとの呼んだ回数）。</summary>
        public string CountsText { get; private set; } = "";

        public static CallTreeDevice Create(Transform stage)
        {
            var go = new GameObject("CallTreeDevice");
            go.transform.SetParent(stage, false);
            go.transform.localPosition = new Vector3(0f, 0f, 0.5f);
            var d = go.AddComponent<CallTreeDevice>();
            var x = new MeshBuilder();
            x.Box(Vector3.zero, Vector3.one);
            d.box = OwnedMeshes.Own(go, x.Build("CallBox"));
            return d;
        }

        private static readonly Color LineColor = new Color(0.62f, 0.68f, 0.78f);

        public void Show(Trace trace, int k)
        {
            if (frame != null) Destroy(frame.gameObject);
            frame = new GameObject("Frame").transform;
            frame.SetParent(transform, false);
            positions.Clear();
            roles.Clear();
            labels.Clear();
            frameTexts.Clear();

            // 操作がいくつかあるときは、今の操作（最後に呼んだ呼び出しの木）だけを出す
            var whole = CallTree.Build(trace, trace.Length);
            var built = CallTree.Build(trace, k);
            int RootOf(int id) { while (whole[id].Parent >= 0) id = whole[id].Parent; return id; }
            var root = built.Count > 0 ? RootOf(built.Count - 1) : whole.Count > 0 ? 0 : -1;
            var all = whole;
            var inTree = new HashSet<int>(whole.Where(n => root >= 0 && RootOf(n.Id) == root).Select(n => n.Id));
            var nodes = built.Where(n => inTree.Contains(n.Id)).ToList();
            var active = CallTree.Active(built);
            var state = trace.StateAt(k);

            // 位置：葉を左から順に並べ、親は子の真ん中。深さで下へ（全部の木で決める）
            var leafX = new Dictionary<int, float>();
            var leaves = 0;
            float Place(int id)
            {
                var n = all[id];
                if (n.Children.Count == 0) return leafX[id] = leaves++;
                var xs = n.Children.Select(Place).ToList();
                return leafX[id] = (xs.First() + xs.Last()) / 2f;
            }
            if (root >= 0) Place(root);
            var depth = inTree.Count == 0 ? 1 : inTree.Max(id => all[id].Depth) + 1;
            // 木は装置の幅いっぱい（上 3.15 〜 下 1.2）。下に呼び出しの積み重ねと回数の行
            const float top = BaseY + 2.95f, bottom = BaseY + 1.15f;
            var treeWidth = Width - 0.3f;
            var dy = Mathf.Min(0.42f, (top - bottom) / Mathf.Max(1, depth - 1));
            // 1 本の鎖（階乗）は、斜めに下ろして読みやすくする
            var chain = inTree.All(id => all[id].Children.Count <= 1);
            var dx = chain ? Mathf.Min(0.34f, (treeWidth - 0.9f) / Mathf.Max(1, depth - 1)) : leaves <= 1 ? 0f : Mathf.Min(0.9f, treeWidth / (leaves - 1));
            var boxW = chain ? 0.9f : Mathf.Clamp(dx * 0.9f, 0.18f, 0.9f);
            var boxH = Mathf.Min(0.3f, dy * 0.8f);
            // 狭い箱（葉の多いフィボナッチ数）は、引数と返した値だけを出す（関数の名前は装置の上に出す）
            var compact = boxW < 0.5f;
            var span = chain ? (depth - 1) * dx : (leaves - 1) * dx;
            var left = -span / 2f;
            Vector3 Pos(CallNode n) => new Vector3(left + (chain ? n.Depth * dx : leafX[n.Id] * dx), top - n.Depth * dy, 0f);
            var font = compact ? Mathf.Clamp(boxW * 0.09f, 0.013f, 0.018f) : 0.021f;

            foreach (var n in nodes)
            {
                var p = Pos(n);
                positions[n.Id] = p;
                var role = n.Id == active ? BarRole.Compared : n.Result == null ? BarRole.Pointed : BarRole.Fixed;
                roles[n.Id] = role;
                if (n.Parent >= 0) Line(Pos(all[n.Parent]), p, boxH);
                var go = Palette.CreateMeshObject("Call" + n.Id, box, ColorOf(role), frame, role == BarRole.Compared ? 0.35f : 0f);
                go.transform.localPosition = p + (role == BarRole.Compared ? new Vector3(0f, 0f, -0.06f) : Vector3.zero);
                go.transform.localScale = new Vector3(boxW, boxH, 0.12f);
                var label = n.Function + "(" + n.Arg + ")" + (n.Result != null ? " = " + n.Result : "");
                labels.Add(label);
                var shown = compact ? n.Arg + (n.Result != null ? "\n=" + n.Result : "")
                    : n.Result != null && boxW < 0.75f ? n.Function + "(" + n.Arg + ")\n= " + n.Result : label;
                Fonts.CreateWorldText("Label" + n.Id, shown, frame, go.transform.localPosition + new Vector3(0f, 0f, -0.08f),
                    shown.Contains("\n") && !compact ? font * 0.85f : font, new Color(0.08f, 0.08f, 0.1f));
            }

            // 呼び出しの積み重ね（1 行。左が最初の呼び出し、右が今）
            var open = nodes.Where(n => n.Result == null).OrderByDescending(n => n.Depth).ToList();
            foreach (var n in open) frameTexts.Add((n.Id == active ? "▶ " : "") + n.Function + "(" + n.Arg + ")");
            if (open.Count == 0) frameTexts.Add("（関数の中ではない）");
            var order = frameTexts.AsEnumerable().Reverse().ToList();
            var line = order.Count > 6 ? string.Join(" → ", order.Take(2)) + " → …（" + (order.Count - 5) + " 個）… → " + string.Join(" → ", order.Skip(order.Count - 3)) : string.Join(" → ", order);
            Fonts.CreateWorldText("Frames", TreeDevice.FramesTitle.Replace("上が今", "右が今") + "：" + line, frame, new Vector3(0f, BaseY + 0.78f, -0.2f), 0.02f,
                open.Count > 0 ? ArrayDevice.ComparedColor : new Color(0.85f, 0.88f, 0.95f));

            // 下の行：calls と、引数ごとの呼んだ回数（同じ引数を何度も呼ぶ様子）
            var calls = state.Pointers.TryGetValue("calls", out var c) ? c : 0;
            var byArg = nodes.GroupBy(n => n.Arg).OrderByDescending(g => g.Key).Select(g => g.Key + "→" + g.Count()).ToList();
            var perArg = byArg.Count > 0 ? "n ごとの呼んだ回数：" + string.Join("、", byArg) : "";
            CountsText = "calls = " + calls + (perArg.Length > 0 ? "　" + perArg : "");
            Fonts.CreateWorldText("Calls", "calls = " + calls + (compact && nodes.Count > 0 ? "　（箱の上の数は " + nodes[0].Function + "(n) の n、下は返した値）" : ""), frame, new Vector3(0f, BaseY + 0.48f, -0.2f), 0.022f, new Color(0.92f, 0.94f, 1f));
            if (perArg.Length > 0) Fonts.CreateWorldText("Counts", perArg, frame, new Vector3(0f, BaseY + 0.2f, -0.2f), 0.019f, new Color(0.92f, 0.94f, 1f));
        }

        private static Color ColorOf(BarRole role) =>
            role == BarRole.Compared ? ArrayDevice.ComparedColor : role == BarRole.Pointed ? ArrayDevice.PointedColor
            : role == BarRole.Fixed ? ArrayDevice.FixedColor : ArrayDevice.NormalColor;

        private void Line(Vector3 from, Vector3 to, float boxH)
        {
            var a = from - new Vector3(0f, boxH / 2f, 0f);
            var b = to + new Vector3(0f, boxH / 2f, 0f);
            var d = b - a;
            if (d.magnitude < 0.01f) return;
            var go = Palette.CreateMeshObject("Line", box, LineColor, frame);
            go.transform.localPosition = (a + b) / 2f + new Vector3(0f, 0f, 0.04f);
            go.transform.localScale = new Vector3(d.magnitude, 0.025f, 0.025f);
            go.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
        }
    }
}
