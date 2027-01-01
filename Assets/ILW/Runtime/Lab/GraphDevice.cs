using System.Collections.Generic;
using System.Linq;
using ILW.Algo.Core;
using ILW.Visualization.LowPoly;
using ILW.Visualization.Text;
using UnityEngine;

namespace ILW.Lab.Runtime
{
    /// <summary>
    /// 「グラフの装置」：頂点（番号の玉）を円の上に並べ、辺を線（有向なら先に矢じり、重みつきなら重みの数字）で結ぶ 3D 装置（グラフ理論研究室）。
    /// 頂点の横に dist・d・key などの値、太い緑の辺に最短経路の木・最小全域木、下にキュー・スタック・訪れた順を出す。
    /// 再帰で呼んでいる関数（深さ優先探索）は右の列に出す。出すのはエンジンが状態から作った GraphView と、今の処理（イベント）だけで、自分では計算しない。
    /// </summary>
    public sealed class GraphDevice : MonoBehaviour
    {
        public const float BaseY = ArrayDevice.BaseY;
        public const float Width = ArrayDevice.Width;
        public const string FramesTitle = TreeDevice.FramesTitle;

        /// <summary>頂点の上に名前を出すポインタ（u・ru など）。</summary>
        public IReadOnlyList<string> PointerNames { get; set; } = new string[0];
        /// <summary>辺の重みを出すか（重みつきのグラフの教材）。</summary>
        public bool Weighted { get; set; }
        /// <summary>状態の読み方（エンジンの View）。</summary>
        public System.Func<ArrayState, GraphView> ViewOf { get; set; }

        private Transform frame;
        private Mesh ball, box, cone;
        private readonly Dictionary<int, Vector3> positions = new Dictionary<int, Vector3>();
        private readonly Dictionary<int, BarRole> roles = new Dictionary<int, BarRole>();
        private readonly Dictionary<string, int> pointerShown = new Dictionary<string, int>();
        private readonly List<string> listTexts = new List<string>();
        private readonly List<string> frameTexts = new List<string>();
        private readonly List<string> valueTexts = new List<string>();
        private readonly HashSet<(int, int)> focusEdges = new HashSet<(int, int)>();

        public IReadOnlyCollection<int> ShownVertices => positions.Keys.ToList();
        public Vector3 PositionOf(int v) => positions[v];
        public BarRole RoleOf(int v) => roles.TryGetValue(v, out var r) ? r : BarRole.Normal;
        public int PointerShown(string name) => pointerShown.TryGetValue(name, out var n) ? n : -1;
        /// <summary>下の行（「キュー（左が先頭）：0, 2」など）。</summary>
        public IReadOnlyList<string> ListTexts => listTexts;
        public IReadOnlyList<string> FrameTexts => frameTexts;
        /// <summary>頂点の横の値の文（「d = 3」など。頂点の番号の順）。</summary>
        public IReadOnlyList<string> ValueTexts => valueTexts;
        public int EdgeCount { get; private set; }
        public int ArrowCount { get; private set; }
        public int TreeEdgeCount { get; private set; }
        /// <summary>今の処理で光らせた辺（両端の頂点。向きは記録のまま）。</summary>
        public IReadOnlyCollection<(int u, int v)> FocusEdges => focusEdges.ToList();

        public static GraphDevice Create(Transform stage)
        {
            var go = new GameObject("GraphDevice");
            go.transform.SetParent(stage, false);
            go.transform.localPosition = new Vector3(0f, 0f, 0.5f);
            var d = go.AddComponent<GraphDevice>();
            var b = new MeshBuilder();
            b.Sphere(Vector3.zero, 0.5f, 8, 16);
            d.ball = OwnedMeshes.Own(go, b.Build("VertexBall"));
            var x = new MeshBuilder();
            x.Box(Vector3.zero, Vector3.one);
            d.box = OwnedMeshes.Own(go, x.Build("GraphBox"));
            var c = new MeshBuilder();
            c.Prism(Vector3.zero, 0.5f, 0f, 1f, 10);
            d.cone = OwnedMeshes.Own(go, c.Build("Arrow"));
            return d;
        }

        private static readonly Color EdgeColor = new Color(0.62f, 0.68f, 0.78f);

        public void Show(Trace trace, int k)
        {
            var state = trace.StateAt(k);
            var e = trace.EventAt(k);
            var view = ViewOf(state);
            if (frame != null) Destroy(frame.gameObject);
            frame = new GameObject("Frame").transform;
            frame.SetParent(transform, false);
            positions.Clear();
            roles.Clear();
            pointerShown.Clear();
            listTexts.Clear();
            frameTexts.Clear();
            valueTexts.Clear();
            focusEdges.Clear();
            EdgeCount = ArrowCount = TreeEdgeCount = 0;

            var hasFrames = trace.Events.Any(x => x.Kind == EventKind.Call);
            // 下の行：印の意味・キューなどの並び・辺の一覧。グラフはその上（上の値の文字が枠に掛からないよう、少し下げる）
            var rows = view.Lists.Count + view.Rows.Count + (view.MarkedLabel != null ? 1 : 0);
            var radius = Mathf.Min(0.85f, 1.05f - 0.07f * rows);
            var center = new Vector3(hasFrames ? -0.75f : 0f, BaseY + 0.6f + 0.22f * rows + radius, 0f);
            var n = view.N;
            for (var v = 0; v < n; v++)
            {
                // 頂点 0 を上にして、時計回りに並べる
                var a = Mathf.PI / 2f - 2f * Mathf.PI * v / Mathf.Max(1, n);
                positions[v] = center + new Vector3(Mathf.Cos(a) * radius * 1.35f, Mathf.Sin(a) * radius, 0f);
            }
            var size = n <= 5 ? 0.36f : 0.3f;

            // 今の処理で光らせる頂点と辺
            var compared = new HashSet<int>();
            var written = new HashSet<int>();
            var swappedEdges = new HashSet<(int, int)>();
            if (e != null)
            {
                if (e.Kind == EventKind.Compare)
                {
                    if (e.LineId == "scmp")
                    {
                        foreach (var i in new[] { e.A, e.B }.Where(i => i >= 0)) focusEdges.Add(EdgeAt(state, i));
                    }
                    else
                    {
                        if (e.A >= 0 && e.A < n) compared.Add(e.A);
                        if (e.B >= 0 && e.B < n) compared.Add(e.B);
                        if (e.LineId != "less" && e.A >= 0 && e.B >= 0) focusEdges.Add((e.A, e.B));
                    }
                }
                else if (e.Kind == EventKind.Assign && e.A >= 0)
                {
                    if (e.Name == "w" || (e.Name == "adj" && !HasDeg(state))) swappedEdges.Add((e.A / 8, e.A % 8));
                    else if (e.Name == "adj") swappedEdges.Add((e.A / 8, e.Result));
                    else if (e.Name == "e" || e.Name == "wt" || e.Name == "deg") { }
                    else if (e.A < n) written.Add(e.A);
                }
                else if (e.Kind == EventKind.SwapItems)
                {
                    swappedEdges.Add(EdgeAt(state, e.A));
                    swappedEdges.Add(EdgeAt(state, e.B));
                }
                else if (e.Kind == EventKind.Push && e.Name != "tree" && e.A >= 0 && e.A < n) written.Add(e.A);
                else if (e.Kind == EventKind.Push && e.Name == "tree") swappedEdges.Add(EdgeAt(state, e.A));
            }

            // 役割：比べた（黄）・書いた（橙）・今の頂点やポインタ（紫）・印（緑）
            for (var v = 0; v < n; v++)
            {
                var role = v < view.Marked.Count && view.Marked[v] ? BarRole.Fixed : BarRole.Normal;
                if (v == view.Current) role = BarRole.Pointed;
                if (written.Contains(v)) role = BarRole.Swapped;
                if (compared.Contains(v)) role = BarRole.Compared;
                roles[v] = role;
            }

            // 辺（木の辺は太い緑、今の処理の辺は黄・橙）
            var tree = new HashSet<(int, int)>(view.TreeEdges);
            foreach (var (u, v, w) in view.Edges)
            {
                var inTree = tree.Contains((u, v)) || (!view.Directed && tree.Contains((v, u)));
                var focus = focusEdges.Contains((u, v)) || (!view.Directed && focusEdges.Contains((v, u)));
                var sw = swappedEdges.Contains((u, v)) || (!view.Directed && swappedEdges.Contains((v, u)));
                var color = focus ? ArrayDevice.ComparedColor : sw ? ArrayDevice.SwappedColor : inTree ? ArrayDevice.FixedColor : EdgeColor;
                var thick = inTree || focus || sw ? 0.06f : 0.03f;
                // 有向で反対向きの辺もあるときは、少しずらして 2 本に見せる
                var bend = view.Directed && view.Edges.Any(x => x.u == v && x.v == u) ? 0.07f : 0f;
                Edge(positions[u], positions[v], size / 2f, color, thick, view.Directed, bend);
                if (inTree) TreeEdgeCount++;
                if (Weighted) WeightLabel(positions[u], positions[v], w, bend, color);
            }
            EdgeCount = view.Edges.Count;

            // 頂点と、横の値
            for (var v = 0; v < n; v++)
            {
                Vertex(v, positions[v], size, RoleOf(v));
                if (view.ValueName != null && v < view.Values.Count && view.Values[v].Length > 0)
                {
                    var text = view.ValueName + " = " + view.Values[v];
                    valueTexts.Add(text);
                    var outward = (positions[v] - center).normalized;
                    // 外向きに置く。真上・真下の頂点は横に置く（上の枠や下の行に掛からないように）
                    var side = Mathf.Abs(outward.x) < 0.3f ? 1f : Mathf.Sign(outward.x);
                    var offset = Mathf.Abs(outward.x) < 0.3f ? new Vector3(0.58f, 0f, 0f) : new Vector3(side * 0.55f, outward.y * 0.25f - 0.02f, 0f);
                    Fonts.CreateWorldText("Value" + v, text, frame, positions[v] + offset + new Vector3(0f, 0f, -0.2f), 0.021f, new Color(1f, 0.92f, 0.70f));
                }
            }

            // ポインタの名前（関数の中で値を入れた間だけ）と、今比べている v
            var stackCount = new Dictionary<int, int>();
            void Label(string name, int at)
            {
                var row = stackCount.TryGetValue(at, out var s) ? s : 0;
                stackCount[at] = row + 1;
                Fonts.CreateWorldText("Pointer_" + name, name, frame, positions[at] + new Vector3(-size / 2f - 0.12f - row * 0.16f, size / 2f + 0.06f, -0.2f), 0.024f, ArrayDevice.PointedColor);
                pointerShown[name] = at;
            }
            var globals = new HashSet<string>();
            foreach (var name in PointerNames)
            {
                if (!state.Pointers.TryGetValue(name, out var at) || at < 0 || !positions.ContainsKey(at)) continue;
                if (!ChainDevice.InScopeOf(trace, k, name, globals)) continue;
                Label(name, at);
            }
            if (e != null && e.Kind == EventKind.Compare && e.LineId != "less" && e.LineId != "scmp" && e.LineId != "diff" && e.B >= 0 && e.B < n && !pointerShown.ContainsKey("v"))
                Label("v", e.B);
            if (state.Frames.Count > 0 && !pointerShown.ContainsKey("u"))
            {
                var top = state.Frames[state.Frames.Count - 1].Node;
                if (top >= 0 && top < n) Label("u", top);
            }

            // 印の意味
            if (view.MarkedLabel != null)
                Fonts.CreateWorldText("MarkedLabel", "緑：" + view.MarkedLabel, frame, new Vector3(-0.4f, BaseY + 0.15f + 0.22f * (rows - 1), -0.2f), 0.021f, ArrayDevice.FixedColor);

            // 呼び出しの積み重ね（右の列）
            if (hasFrames)
            {
                var x0 = Width / 2f - 0.78f;
                Fonts.CreateWorldText("FramesTitle", FramesTitle, frame, new Vector3(x0, BaseY + 2.85f, -0.2f), 0.02f, new Color(0.75f, 0.80f, 0.88f));
                var frames = state.Frames.Reverse().ToList();
                for (var f = 0; f < frames.Count; f++)
                    frameTexts.Add((f == 0 ? "▶ " : "") + frames[f].Function + "(" + frames[f].Node + ")");
                if (frames.Count == 0) frameTexts.Add("（関数の中ではない）");
                for (var f = 0; f < frameTexts.Count; f++)
                    Fonts.CreateWorldText("Frame" + f, frameTexts[f], frame, new Vector3(x0, BaseY + 2.6f - f * 0.2f, -0.2f), 0.024f,
                        f == 0 && state.Frames.Count > 0 ? ArrayDevice.PointedColor : new Color(0.85f, 0.88f, 0.95f));
            }

            // 下の行：キュー・スタック・訪れた順、辺の一覧
            var y = BaseY + 0.15f + 0.22f * (rows - 1) - (view.MarkedLabel != null ? 0.22f : 0f);
            foreach (var (label, items) in view.Lists)
            {
                var text = label + "：" + (items.Count == 0 ? "（空）" : string.Join(", ", items));
                listTexts.Add(text);
                Fonts.CreateWorldText("List" + listTexts.Count, text, frame, new Vector3(-0.4f, y, -0.2f), 0.023f,
                    label.StartsWith("訪れた") ? ArrayDevice.FixedColor : new Color(0.95f, 0.75f, 0.55f));
                y -= 0.22f;
            }
            foreach (var r in view.Rows)
            {
                listTexts.Add(r);
                Fonts.CreateWorldText("Row" + listTexts.Count, r, frame, new Vector3(0f, y, -0.2f), 0.019f, new Color(0.85f, 0.88f, 0.95f));
                y -= 0.22f;
            }
        }

        private static bool HasDeg(ArrayState state) => state.List("deg").Count > 0;

        /// <summary>辺の一覧（クラスカル法の e）の i 番目の辺の両端。</summary>
        private static (int, int) EdgeAt(ArrayState state, int i)
        {
            var e = state.List("e");
            return 3 * i + 1 < e.Count ? (e[3 * i], e[3 * i + 1]) : (-1, -1);
        }

        private static Color ColorOf(BarRole role) =>
            role == BarRole.Compared ? ArrayDevice.ComparedColor : role == BarRole.Swapped ? ArrayDevice.SwappedColor
            : role == BarRole.Pointed ? ArrayDevice.PointedColor : role == BarRole.Fixed ? ArrayDevice.FixedColor : ArrayDevice.NormalColor;

        private void Vertex(int v, Vector3 p, float size, BarRole role)
        {
            var go = Palette.CreateMeshObject("Vertex" + v, ball, ColorOf(role), frame, role == BarRole.Compared || role == BarRole.Swapped ? 0.35f : 0f);
            go.transform.localPosition = p + (role == BarRole.Compared ? new Vector3(0f, 0f, -0.08f) : Vector3.zero);
            go.transform.localScale = Vector3.one * size;
            Fonts.CreateWorldText("Number" + v, v.ToString(), frame, go.transform.localPosition + new Vector3(0f, 0f, -size / 2f - 0.03f), 0.034f, Color.white);
        }

        private void Edge(Vector3 from, Vector3 to, float radius, Color color, float thick, bool arrow, float bend)
        {
            var d = to - from;
            var len = d.magnitude;
            if (len <= radius * 2f) return;
            var dir = d / len;
            var side = new Vector3(-dir.y, dir.x, 0f) * bend;
            var a = from + dir * radius + side;
            var b = to - dir * (radius + (arrow ? 0.12f : 0f)) + side;
            var go = Palette.CreateMeshObject("Edge", box, color, frame);
            go.transform.localPosition = (a + b) / 2f + new Vector3(0f, 0f, 0.05f);
            go.transform.localScale = new Vector3((b - a).magnitude, thick, thick);
            go.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
            if (!arrow) return;
            // 矢じり（円すいの先を、辺の向きに向ける）
            var head = Palette.CreateMeshObject("Arrow", cone, color, frame);
            head.transform.localPosition = b + new Vector3(0f, 0f, 0.05f);
            head.transform.localScale = new Vector3(0.12f, 0.14f, 0.12f);
            head.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f);
            ArrowCount++;
        }

        private void WeightLabel(Vector3 from, Vector3 to, int w, float bend, Color color)
        {
            var d = (to - from).normalized;
            var normal = new Vector3(-d.y, d.x, 0f);
            var p = (from + to) / 2f + normal * (0.1f + bend);
            Fonts.CreateWorldText("Weight", w.ToString(), frame, p + new Vector3(0f, 0f, -0.2f), 0.024f, color == EdgeColor ? new Color(0.95f, 0.95f, 1f) : color);
        }
    }
}
