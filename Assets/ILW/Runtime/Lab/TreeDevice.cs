using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Algo.Core;
using ILW.Visualization.LowPoly;
using ILW.Visualization.Text;
using UnityEngine;

namespace ILW.Lab.Runtime
{
    /// <summary>
    /// 「木の装置」：ノード（値の玉）と、親から子への枝で、木を表す 3D 装置（木構造研究室）。
    /// ノードで作る木（left・right）は、通りがけ順の順番を横の位置に、根からの深さを縦の位置にする（左の部分木は必ず左に出る）。
    /// 配列で作る木（ヒープ）は、位置 i を段ごとに左から並べ、下に配列の行（位置と値）を並べて対応を示す。
    /// 再帰で呼んでいる関数（呼び出しの積み重ね）は右の列に、キューと訪れた順は下の行に出す。
    /// 表示するのは記録（Trace）の状態とイベントだけで、自分では計算しない。
    /// </summary>
    public sealed class TreeDevice : MonoBehaviour
    {
        public const float BaseY = ArrayDevice.BaseY;
        public const float Width = ArrayDevice.Width;
        public const string UnlinkedLabel = "つながっていない";
        public const string FramesTitle = "呼び出しの積み重ね（上が今）";
        /// <summary>呼び出しの積み重ねを、この段数まで出す（深いときは下の段を省いて数を書く）。</summary>
        public const int MaxFrameLines = 13;

        /// <summary>根を持つポインタ（ノードで作る木）。配列で作る木では null。</summary>
        public string RootPointer { get; set; } = "root";
        /// <summary>配列で作る木の要素の数（ヒープの n）。ノードで作る木では null。</summary>
        public string SizePointer { get; set; }
        /// <summary>配列の名前（ヒープの heap）。</summary>
        public string ArrayName { get; set; } = "heap";
        /// <summary>ノードの上に名前を出すポインタ（ヒープでは位置の名前 i・parent・child）。</summary>
        public IReadOnlyList<string> PointerNames { get; set; } = new string[0];
        /// <summary>関数の外の変数（root）。それ以外は、今の操作の中で値を入れて、まだ戻っていない間だけ出す。</summary>
        public ICollection<string> Globals { get; set; } = new HashSet<string> { "root" };
        /// <summary>下に出す並び（名前と表示の名前）。</summary>
        public IReadOnlyList<(string list, string label)> Lists { get; set; } = new (string, string)[0];

        private Transform frame;
        private Mesh ball, box;
        private readonly Dictionary<int, Vector3> positions = new Dictionary<int, Vector3>();
        private readonly Dictionary<int, BarRole> roles = new Dictionary<int, BarRole>();
        private readonly Dictionary<string, int> pointerShown = new Dictionary<string, int>();
        private readonly List<string> frameTexts = new List<string>();
        private readonly List<string> listTexts = new List<string>();
        private readonly List<int> unlinked = new List<int>();

        /// <summary>木の中に出しているノード（テスト用）。</summary>
        public IReadOnlyCollection<int> ShownNodes => positions.Keys.Except(unlinked).ToList();
        /// <summary>木につながっていないノード（malloc の直後など）。</summary>
        public IReadOnlyList<int> UnlinkedNodes => unlinked;
        public Vector3 PositionOf(int node) => positions[node];
        public BarRole RoleOf(int node) => roles.TryGetValue(node, out var r) ? r : BarRole.Normal;
        /// <summary>ポインタの名前を出しているノード（出していなければ −1）。</summary>
        public int PointerShown(string name) => pointerShown.TryGetValue(name, out var n) ? n : -1;
        /// <summary>呼び出しの積み重ねの行（最初が今の関数）。</summary>
        public IReadOnlyList<string> FrameTexts => frameTexts;
        /// <summary>下の行（例「訪れた順：5, 3, 1」）。</summary>
        public IReadOnlyList<string> ListTexts => listTexts;
        /// <summary>NULL のポインタと、free した所を指すポインタの文。</summary>
        public string NullText { get; private set; } = "";
        /// <summary>枝（親から子への線）の数。</summary>
        public int EdgeCount { get; private set; }
        /// <summary>ヒープの要素の数の文（「n = 3」）。ノードで作る木では空。</summary>
        public string SizeText { get; private set; } = "";

        public static TreeDevice Create(Transform stage)
        {
            var go = new GameObject("TreeDevice");
            go.transform.SetParent(stage, false);
            go.transform.localPosition = new Vector3(0f, 0f, 0.5f);
            var d = go.AddComponent<TreeDevice>();
            var b = new MeshBuilder();
            b.Sphere(Vector3.zero, 0.5f, 8, 16);
            d.ball = OwnedMeshes.Own(go, b.Build("NodeBall"));
            var x = new MeshBuilder();
            x.Box(Vector3.zero, Vector3.one);
            d.box = OwnedMeshes.Own(go, x.Build("TreeBox"));
            return d;
        }

        public void Show(Trace trace, int k)
        {
            var state = trace.StateAt(k);
            var e = trace.EventAt(k);
            if (frame != null) Destroy(frame.gameObject);
            frame = new GameObject("Frame").transform;
            frame.SetParent(transform, false);
            positions.Clear();
            roles.Clear();
            pointerShown.Clear();
            frameTexts.Clear();
            listTexts.Clear();
            unlinked.Clear();
            EdgeCount = 0;
            SizeText = "";

            var heap = SizePointer != null;
            var hasFrames = trace.Events.Any(x => x.Kind == EventKind.Call);
            var right = Width / 2f - (hasFrames ? 1.55f : 0.1f);
            var left = -Width / 2f + 0.1f;
            var bottomBand = heap || Lists.Count > 0;
            var top = BaseY + 2.3f; // 根の上にポインタの名前を 3 段まで出せるだけ空ける
            var bottom = BaseY + (bottomBand ? 0.95f : 0.45f);

            // ノードの位置
            var edges = new List<(int parent, int child)>();
            var nodeSize = 0.42f;
            if (heap)
            {
                var used = Enumerable.Range(0, state.Count).Where(i => !state.IsEmpty(i)).ToList();
                var depthMax = used.Count == 0 ? 0 : Depth(used.Max());
                var rowGap = Mathf.Min(0.6f, (top - bottom) / Mathf.Max(1, depthMax));
                nodeSize = Mathf.Min(0.42f, (right - left) / Mathf.Pow(2, depthMax) * 0.75f, rowGap * 0.75f);
                foreach (var i in used)
                {
                    var d = Depth(i);
                    var j = i - ((1 << d) - 1);
                    var slot = (right - left) / (1 << d);
                    positions[i] = new Vector3(left + (j + 0.5f) * slot, top - d * rowGap, 0f);
                    if (i > 0 && positions.ContainsKey((i - 1) / 2)) edges.Add(((i - 1) / 2, i));
                }
                SizeText = SizePointer + " = " + (state.Pointers.TryGetValue(SizePointer, out var n) ? n : 0);
            }
            else
            {
                var root = state.Pointers.TryGetValue(RootPointer, out var rp) ? rp : -1;
                // 通りがけ順に横の位置を決める（スタックで書き、輪になっていたら記録の誤りとして止める）
                var order = new List<(int node, int depth)>();
                var stack = new Stack<(int node, int depth)>();
                var seen = new HashSet<int>();
                var p = (node: root, depth: 0);
                while (p.node >= 0 || stack.Count > 0)
                {
                    while (p.node >= 0)
                    {
                        if (!seen.Add(p.node)) throw new InvalidOperationException("木のつながりが輪になっている（記録の誤り）。");
                        stack.Push(p);
                        p = (state.Left[p.node], p.depth + 1);
                    }
                    var cur = stack.Pop();
                    order.Add(cur);
                    p = (state.Right[cur.node], cur.depth + 1);
                }
                var depthMax = order.Count == 0 ? 0 : order.Max(o => o.depth);
                var rowGap = Mathf.Min(0.6f, (top - bottom) / Mathf.Max(1, depthMax));
                var spacing = (right - left) / Mathf.Max(1, order.Count);
                nodeSize = Mathf.Min(0.42f, spacing * 0.8f, rowGap * 0.8f);
                for (var c = 0; c < order.Count; c++)
                    positions[order[c].node] = new Vector3(left + (c + 0.5f) * spacing, top - order[c].depth * rowGap, 0f);
                foreach (var (node, _) in order)
                {
                    if (state.Left[node] >= 0) edges.Add((node, state.Left[node]));
                    if (state.Right[node] >= 0) edges.Add((node, state.Right[node]));
                }
                // 木につながっていないノード（作った直後など）は下の行に出す
                for (var i = 0; i < state.Count; i++)
                    if (!state.IsEmpty(i) && !positions.ContainsKey(i)) unlinked.Add(i);
                if (unlinked.Count > 0)
                {
                    var y = BaseY + (bottomBand ? 0.55f : 0.15f);
                    Fonts.CreateWorldText("Unlinked", UnlinkedLabel, frame, new Vector3(left + 0.55f, y, -0.2f), 0.024f, new Color(0.95f, 0.75f, 0.55f));
                    for (var c = 0; c < unlinked.Count; c++) positions[unlinked[c]] = new Vector3(left + 1.4f + c * 0.45f, y, 0f);
                }
            }

            // 役割：比べた（黄）・書き込み／入れ替え／つないだ（橙）・ポインタや今の関数のノード（紫）・訪れた（緑）
            var visited = new HashSet<int>(state.List("order"));
            var top0 = state.Frames.Count > 0 ? state.Frames[state.Frames.Count - 1].Node : -1;
            foreach (var i in positions.Keys)
            {
                var role = visited.Contains(i) ? BarRole.Fixed : BarRole.Normal;
                if (i == top0 || PointerNames.Any(nm => Points(trace, k, state, nm) == i)) role = BarRole.Pointed;
                if (e != null && (e.A == i || (e.B == i && (e.Kind == EventKind.Compare || e.Kind == EventKind.Swap))))
                {
                    if (e.Kind == EventKind.Compare) role = BarRole.Compared;
                    else if (e.Kind == EventKind.Write || e.Kind == EventKind.Swap || e.Kind == EventKind.Link) role = BarRole.Swapped;
                }
                roles[i] = role;
            }

            foreach (var (parent, child) in edges) Edge(positions[parent], positions[child], nodeSize / 2f);
            EdgeCount = edges.Count;
            foreach (var kv in positions) Node(kv.Key, state[kv.Key], kv.Value, nodeSize, RoleOf(kv.Key), heap ? "[" + kv.Key + "]" : null);

            // ポインタ：ノードの上に名前。今の関数の引数のノードには t
            var stackCount = new Dictionary<int, int>();
            void Label(string name, int at)
            {
                var row = stackCount.TryGetValue(at, out var s) ? s : 0;
                stackCount[at] = row + 1;
                Fonts.CreateWorldText("Pointer_" + name, name, frame, positions[at] + new Vector3(0f, nodeSize / 2f + 0.12f + row * 0.17f, -0.2f), 0.024f, ArrayDevice.PointedColor);
            }
            var nulls = new List<string>();
            var freed = new List<string>();
            foreach (var name in PointerNames)
            {
                if (name == "t" && state.Frames.Count > 0) continue; // 関数の中では t は今の関数の引数（下で出す）
                if (!state.Pointers.TryGetValue(name, out var at) || !ChainDevice.InScopeOf(trace, k, name, Globals)) continue;
                if (at < 0) { if (!heap) nulls.Add(name); continue; }
                if (!heap && ChainDevice.Dangling(trace, k, name, at)) { freed.Add(name); continue; }
                if (!positions.ContainsKey(at)) continue;
                Label(name, at);
                pointerShown[name] = at;
            }
            if (state.Frames.Count > 0)
            {
                if (top0 >= 0 && positions.ContainsKey(top0)) { Label("t", top0); pointerShown["t"] = top0; }
                else nulls.Add("t（今の関数の引数）");
            }
            NullText = string.Join("　", new[]
            {
                nulls.Count > 0 ? "NULL：" + string.Join("、", nulls) : "",
                freed.Count > 0 ? "free した所を指す：" + string.Join("、", freed) : "",
            }.Where(x => x.Length > 0));
            if (NullText.Length > 0)
                Fonts.CreateWorldText("Nulls", NullText, frame, new Vector3(hasFrames ? -0.6f : 0.5f, BaseY - 0.25f, -0.2f), 0.024f, ArrayDevice.PointedColor);

            // 呼び出しの積み重ね（右の列。上が今実行している関数）
            if (hasFrames)
            {
                var x0 = Width / 2f - 0.78f;
                Fonts.CreateWorldText("FramesTitle", FramesTitle, frame, new Vector3(x0, BaseY + 2.85f, -0.2f), 0.02f, new Color(0.75f, 0.80f, 0.88f));
                var frames = state.Frames.Reverse().ToList();
                for (var f = 0; f < frames.Count; f++)
                {
                    if (f == MaxFrameLines - 1 && frames.Count > MaxFrameLines)
                    {
                        frameTexts.Add("…（ほか " + (frames.Count - f) + " 段）");
                        break;
                    }
                    var fr = frames[f];
                    frameTexts.Add((f == 0 ? "▶ " : "") + fr.Function + "(" + (fr.Node < 0 ? "NULL" : state[fr.Node].ToString()) + ")");
                }
                if (frames.Count == 0) frameTexts.Add("（関数の中ではない）");
                for (var f = 0; f < frameTexts.Count; f++)
                    Fonts.CreateWorldText("Frame" + f, frameTexts[f], frame, new Vector3(x0, BaseY + 2.6f - f * 0.2f, -0.2f), 0.024f,
                        f == 0 && state.Frames.Count > 0 ? ArrayDevice.PointedColor : new Color(0.85f, 0.88f, 0.95f));
            }

            // 下の行：ヒープの配列、キュー、訪れた順
            if (heap)
            {
                var cells = state.Count;
                var cw = (Width - 1.2f) / cells;
                var y = BaseY + 0.42f;
                Fonts.CreateWorldText("ArrayName", ArrayName, frame, new Vector3(-Width / 2f + 0.4f, y, -0.2f), 0.024f, new Color(0.75f, 0.80f, 0.88f));
                Fonts.CreateWorldText("SizeText", SizeText, frame, new Vector3(-Width / 2f + 0.4f, y - 0.25f, -0.2f), 0.022f, new Color(0.75f, 0.80f, 0.88f));
                for (var i = 0; i < cells; i++)
                {
                    var p = new Vector3(-Width / 2f + 0.9f + (i + 0.5f) * cw, y, 0f);
                    var empty = state.IsEmpty(i);
                    var color = empty ? new Color(0.30f, 0.34f, 0.42f) : ColorOf(RoleOf(i));
                    var cell = Palette.CreateMeshObject("Cell" + i, box, color, frame);
                    cell.transform.localPosition = p;
                    cell.transform.localScale = new Vector3(cw * 0.85f, 0.26f, 0.12f);
                    if (!empty) Fonts.CreateWorldText("CellValue" + i, state[i].ToString(), frame, p + new Vector3(0f, 0f, -0.08f), 0.026f, Color.white);
                    Fonts.CreateWorldText("CellIndex" + i, i.ToString(), frame, p + new Vector3(0f, -0.25f, -0.08f), 0.018f, new Color(0.65f, 0.70f, 0.78f));
                }
            }
            else
            {
                for (var l = 0; l < Lists.Count; l++)
                {
                    var (list, label) = Lists[l];
                    var items = state.List(list);
                    var text = label + "：" + (items.Count == 0 ? "（空）" : string.Join(", ", items.Select(i => state[i])));
                    listTexts.Add(text);
                    Fonts.CreateWorldText("List" + l, text, frame, new Vector3(left + 2.0f, BaseY + 0.2f - l * 0.24f, -0.2f), 0.024f,
                        list == "order" ? ArrayDevice.FixedColor : new Color(0.95f, 0.75f, 0.55f));
                }
            }
        }

        /// <summary>位置 i の深さ（ヒープ：根が 0）。</summary>
        private static int Depth(int i)
        {
            var d = 0;
            while ((1 << (d + 1)) - 1 <= i) d++;
            return d;
        }

        /// <summary>ポインタ name が今出ている（関数の中で値を入れた後）なら、その指すノード。出ていなければ −1。</summary>
        private int Points(Trace trace, int k, ArrayState state, string name) =>
            state.Pointers.TryGetValue(name, out var v) && v >= 0 && ChainDevice.InScopeOf(trace, k, name, Globals)
                && (SizePointer != null || !ChainDevice.Dangling(trace, k, name, v)) ? v : -1;

        private static Color ColorOf(BarRole role) =>
            role == BarRole.Compared ? ArrayDevice.ComparedColor : role == BarRole.Swapped ? ArrayDevice.SwappedColor
            : role == BarRole.Pointed ? ArrayDevice.PointedColor : role == BarRole.Fixed ? ArrayDevice.FixedColor : ArrayDevice.NormalColor;

        private void Node(int n, int value, Vector3 p, float size, BarRole role, string index)
        {
            var go = Palette.CreateMeshObject("Node" + n, ball, ColorOf(role), frame, role == BarRole.Compared || role == BarRole.Swapped ? 0.35f : 0f);
            go.transform.localPosition = p + (role == BarRole.Compared ? new Vector3(0f, 0.06f, 0f) : Vector3.zero); // 比べているノードは少し浮かせる
            go.transform.localScale = Vector3.one * size;
            Fonts.CreateWorldText("Value" + n, value.ToString(), frame, go.transform.localPosition + new Vector3(0f, 0f, -size / 2f - 0.03f), Mathf.Max(0.022f, size * 0.09f), Color.white);
            if (index != null)
                Fonts.CreateWorldText("Index" + n, index, frame, p + new Vector3(size / 2f + 0.12f, -size / 3f, -0.2f), 0.018f, new Color(0.65f, 0.70f, 0.78f));
        }

        /// <summary>親から子への枝（玉の縁から縁まで）。</summary>
        private void Edge(Vector3 from, Vector3 to, float radius)
        {
            var d = to - from;
            var len = d.magnitude;
            if (len <= radius * 2f) return;
            var dir = d / len;
            var a = from + dir * radius;
            var b = to - dir * radius;
            var go = Palette.CreateMeshObject("Edge", box, new Color(0.75f, 0.80f, 0.88f), frame);
            go.transform.localPosition = (a + b) / 2f + new Vector3(0f, 0f, 0.05f);
            go.transform.localScale = new Vector3((b - a).magnitude, 0.035f, 0.035f);
            go.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
        }
    }
}
