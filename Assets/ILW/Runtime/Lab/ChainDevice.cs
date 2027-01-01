using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Algo.Core;
using ILW.Visualization.LowPoly;
using ILW.Visualization.Text;
using TMPro;
using UnityEngine;

namespace ILW.Lab.Runtime
{
    /// <summary>
    /// 「連結装置」：ノード（値の箱）と、次のノードへの矢印で、連結リストを表す 3D 装置。
    /// 行ごとに 1 本のつながり（連結リストの head、ハッシュのチェイン法なら bucket[k]）を、先頭から順に左から右へ並べる。
    /// どこにもつながっていないノード（malloc した直後など）は、下の「つながっていない」の行に出す。
    /// 表示するのは記録（Trace）の状態とイベントだけで、自分では計算しない。ノードが記憶のどこにあるかは表さない（つながりの順だけ）。
    /// </summary>
    public sealed class ChainDevice : MonoBehaviour
    {
        public const float BaseY = ArrayDevice.BaseY;
        public const float Width = ArrayDevice.Width;
        public const string UnlinkedLabel = "つながっていない";

        /// <summary>行の名前と先頭のノード（−1 は NULL）。状態から作る（教材ごとに違う：head・bucket[k]）。</summary>
        public Func<ArrayState, IReadOnlyList<(string label, int start)>> Rows { get; set; } = s => new[] { ("head", s.Pointers.TryGetValue("head", out var h) ? h : -1) };

        /// <summary>ノードの上に名前を出すポインタ（p・q・prev など）。</summary>
        public IReadOnlyList<string> PointerNames { get; set; } = new string[0];

        /// <summary>
        /// 関数の外の変数（head・bucket[k] の先頭）。それ以外のポインタは関数の中の変数なので、
        /// 今の操作の中で値を入れた後だけ出す（関数から戻った後の p・q・prev は無いので出さない）。
        /// </summary>
        public ICollection<string> Globals { get; set; } = new HashSet<string> { "head" };

        /// <summary>ポインタ name を今出すか（関数の外の変数か、今の操作の中で値を入れ、まだ戻っていないか）。</summary>
        public bool InScope(Trace trace, int k, string name) => InScopeOf(trace, k, name, Globals);

        /// <summary>ポインタ name を今出すか（globals にあるか、今の操作の中で値を入れ、まだ戻っていないか）。木の装置でも使う。</summary>
        public static bool InScopeOf(Trace trace, int k, string name, ICollection<string> globals)
        {
            if (globals.Contains(name)) return true;
            int lastPass = 0, lastPoint = 0, lastReturn = 0;
            for (var j = 1; j <= k; j++)
            {
                var e = trace.EventAt(j);
                if (e.Kind == EventKind.Pass) lastPass = j;
                else if (e.Kind == EventKind.Return) lastReturn = j;
                else if (e.Kind == EventKind.Point && e.Name == name) lastPoint = j;
            }
            // 今の操作の中で値を入れ、まだ関数から戻っていない（return の後は無い）
            return lastPoint > lastPass && lastReturn < lastPass;
        }

        private Transform frame;
        private Mesh box, tip;
        private readonly List<string> rowTexts = new List<string>();
        private readonly Dictionary<int, BarRole> roles = new Dictionary<int, BarRole>();
        private readonly Dictionary<string, int> pointerShown = new Dictionary<string, int>();

        /// <summary>行ごとの表示（テスト用）：「head：3 → 5 → NULL」。</summary>
        public IReadOnlyList<string> RowTexts => rowTexts;
        /// <summary>ノードの役割（表示しているノードだけ）。</summary>
        public BarRole RoleOf(int node) => roles.TryGetValue(node, out var r) ? r : BarRole.Normal;
        /// <summary>ポインタの名前を出しているノード（NULL や表示していないなら −1）。</summary>
        public int PointerShown(string name) => pointerShown.TryGetValue(name, out var n) ? n : -1;
        /// <summary>NULL のポインタと、free したノードを指したままのポインタの文（例「NULL：prev　free した所を指す：p」）。</summary>
        public string NullText { get; private set; } = "";

        public static ChainDevice Create(Transform stage)
        {
            var go = new GameObject("ChainDevice");
            go.transform.SetParent(stage, false);
            go.transform.localPosition = new Vector3(0f, 0f, 0.5f);
            var d = go.AddComponent<ChainDevice>();
            var b = new MeshBuilder();
            b.Box(new Vector3(0f, 0f, 0f), Vector3.one);
            d.box = OwnedMeshes.Own(go, b.Build("NodeBox"));
            var t = new MeshBuilder();
            t.Prism(Vector3.zero, 0.07f, 0f, 0.14f, 4, Mathf.PI / 4f); // 矢印の先（四角すい。横に倒して使う）
            d.tip = OwnedMeshes.Own(go, t.Build("ArrowTip"));
            return d;
        }

        public void Show(Trace trace, int k)
        {
            var state = trace.StateAt(k);
            var e = trace.EventAt(k);
            if (frame != null) Destroy(frame.gameObject);
            frame = new GameObject("Frame").transform;
            frame.SetParent(transform, false);
            rowTexts.Clear();
            roles.Clear();
            pointerShown.Clear();

            // 行（つながり）をたどる。輪になっていたら記録の誤りなので止める
            var rows = new List<(string label, List<int> nodes, bool linked)>();
            var seen = new HashSet<int>();
            foreach (var (label, start) in Rows(state))
            {
                var nodes = new List<int>();
                for (var p = start; p >= 0; p = state.Next[p])
                {
                    if (!seen.Add(p)) throw new InvalidOperationException("つながりが輪になっているか、2 つの行から同じノードに来ている（記録の誤り）。");
                    nodes.Add(p);
                }
                rows.Add((label, nodes, true));
            }
            var unlinked = Enumerable.Range(0, state.Count).Where(i => !state.IsEmpty(i) && !seen.Contains(i)).ToList();
            if (unlinked.Count > 0) rows.Add((UnlinkedLabel, unlinked, false));

            // 役割：比べたノード（黄）・書き込み／つなぎ替えたノード（橙）・ポインタの指すノード（紫）
            for (var i = 0; i < state.Count; i++)
            {
                if (state.IsEmpty(i)) continue;
                var role = PointerNames.Any(n => state.Pointers.TryGetValue(n, out var v) && v == i && InScope(trace, k, n) && !Dangling(trace, k, n, v))
                    ? BarRole.Pointed : BarRole.Normal;
                if (e != null && e.A == i)
                {
                    if (e.Kind == EventKind.Compare) role = BarRole.Compared;
                    else if (e.Kind == EventKind.Write || e.Kind == EventKind.Link) role = BarRole.Swapped;
                }
                roles[i] = role;
            }

            // 並べ方：行は上から下、ノードは左から右（最後に NULL の分を 1 つ空ける）
            var maxLen = Math.Max(1, rows.Count == 0 ? 1 : rows.Max(r => r.nodes.Count + 1));
            var labelW = 1.35f;
            var spacing = Mathf.Min(0.85f, (Width - labelW) / maxLen);
            var rowGap = Mathf.Min(0.8f, 2.7f / Mathf.Max(1, rows.Count));
            var x0 = -Width / 2f + labelW + spacing / 2f;
            var nodeW = spacing * 0.55f;
            var pos = new Dictionary<int, Vector3>();
            for (var r = 0; r < rows.Count; r++)
            {
                var y = BaseY + 2.6f - r * rowGap;
                var (label, nodes, linked) = rows[r];
                Fonts.CreateWorldText("Row" + r, label, frame, new Vector3(-Width / 2f + labelW * 0.45f, y, -0.2f), 0.03f,
                    linked ? new Color(0.75f, 0.80f, 0.88f) : new Color(0.95f, 0.75f, 0.55f));
                for (var c = 0; c < nodes.Count; c++)
                {
                    var n = nodes[c];
                    var p = new Vector3(x0 + c * spacing, y, 0f);
                    pos[n] = p;
                    Node(n, state[n], p, nodeW, RoleOf(n));
                    if (linked)
                    {
                        // 次のノード（または NULL の文字）への矢印。NULL の文字には少し手前で止める
                        var end = x0 + (c + 1) * spacing - nodeW / 2f - (c == nodes.Count - 1 ? 0.08f : 0f);
                        Arrow(p + new Vector3(nodeW / 2f, 0f, 0f), new Vector3(end, y, 0f));
                    }
                    else
                    {
                        // つながっていないノードは、next の行き先を文字で出す
                        var nx = state.Next[n];
                        Fonts.CreateWorldText("Next" + n, "next → " + (nx < 0 ? "NULL" : state[nx].ToString()), frame,
                            p + new Vector3(0f, -0.3f, -0.2f), 0.022f, new Color(0.95f, 0.75f, 0.55f));
                    }
                }
                if (linked)
                    Fonts.CreateWorldText("Null" + r, "NULL", frame, new Vector3(x0 + nodes.Count * spacing + (nodes.Count == 0 ? 0f : 0.08f), y, -0.2f), 0.026f,
                        new Color(0.6f, 0.65f, 0.72f));
                rowTexts.Add(label + "：" + string.Concat(nodes.Select(n => state[n] + (linked ? " → " : " "))) + (linked ? "NULL" : "").TrimEnd());
            }

            // ポインタ：ノードの上に名前。NULL のものはまとめて文字で出す
            var stack = new Dictionary<int, int>();
            var nulls = new List<string>();
            var freed = new List<string>(); // free したノードを指したままのポインタ（その先はもう使えない）
            foreach (var name in PointerNames)
            {
                if (!state.Pointers.TryGetValue(name, out var at) || !InScope(trace, k, name)) continue;
                if (at < 0) { nulls.Add(name); continue; }
                if (Dangling(trace, k, name, at)) { freed.Add(name); continue; }
                if (!pos.TryGetValue(at, out var p)) continue;
                var row = stack.TryGetValue(at, out var s) ? s : 0;
                stack[at] = row + 1;
                Fonts.CreateWorldText("Pointer_" + name, name, frame, p + new Vector3(0f, 0.3f + row * 0.2f, -0.2f), 0.026f, ArrayDevice.PointedColor);
                pointerShown[name] = at;
            }
            NullText = string.Join("　", new[]
            {
                nulls.Count > 0 ? "NULL：" + string.Join("、", nulls) : "",
                freed.Count > 0 ? "free した所を指す：" + string.Join("、", freed) : "",
            }.Where(x => x.Length > 0));
            if (NullText.Length > 0)
                Fonts.CreateWorldText("Nulls", NullText, frame, new Vector3(0.5f, BaseY - 0.2f, -0.2f), 0.026f, ArrayDevice.PointedColor);
        }

        /// <summary>
        /// ポインタ name が、最後に値を入れた後に free されたノードを指しているか（記録の 1〜k 番目の処理で調べる）。
        /// free した場所に後で別のノードが作られても、古いポインタはそのノードを正しく指しているわけではないので、free した所を指すと扱う。
        /// </summary>
        public static bool Dangling(Trace trace, int k, string name, int at)
        {
            if (trace.StateAt(k).IsEmpty(at)) return true;
            var last = 0; // 最後にこのポインタに値を入れた処理の次（無ければ最初から）
            for (var j = 1; j <= k; j++)
            {
                var e = trace.EventAt(j);
                if (e.Kind == EventKind.Point && e.Name == name) last = j;
            }
            for (var j = last + 1; j <= k; j++)
            {
                var e = trace.EventAt(j);
                if (e.Kind == EventKind.Erase && e.A == at) return true;
            }
            return false;
        }

        private void Node(int n, int value, Vector3 p, float w, BarRole role)
        {
            var color = role == BarRole.Compared ? ArrayDevice.ComparedColor : role == BarRole.Swapped ? ArrayDevice.SwappedColor
                : role == BarRole.Pointed ? ArrayDevice.PointedColor : ArrayDevice.NormalColor;
            var go = Palette.CreateMeshObject("Node" + n, box, color, frame, role == BarRole.Compared || role == BarRole.Swapped ? 0.35f : 0f);
            go.transform.localPosition = p + (role == BarRole.Compared ? new Vector3(0f, 0.08f, 0f) : Vector3.zero); // 比べているノードは少し浮かせる
            go.transform.localScale = new Vector3(w, 0.34f, 0.3f);
            Fonts.CreateWorldText("Value" + n, value.ToString(), frame, go.transform.localPosition + new Vector3(0f, 0f, -0.17f), 0.04f, Color.white);
        }

        private void Arrow(Vector3 from, Vector3 to)
        {
            var len = Mathf.Max(0.02f, to.x - from.x);
            var shaft = Palette.CreateMeshObject("Arrow", box, new Color(0.75f, 0.80f, 0.88f), frame);
            shaft.transform.localPosition = new Vector3(from.x + (len - 0.1f) / 2f, from.y, 0f);
            shaft.transform.localScale = new Vector3(Mathf.Max(0.01f, len - 0.1f), 0.035f, 0.035f);
            var head = Palette.CreateMeshObject("ArrowTip", tip, new Color(0.75f, 0.80f, 0.88f), frame);
            head.transform.localPosition = new Vector3(to.x - 0.12f, from.y, 0f);
            head.transform.localRotation = Quaternion.Euler(0f, 0f, -90f); // 先を右に向ける
        }
    }
}
