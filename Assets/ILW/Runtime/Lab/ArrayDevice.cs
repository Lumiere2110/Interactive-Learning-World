using System.Collections.Generic;
using System.Linq;
using ILW.Algo.Core;
using ILW.Visualization.LowPoly;
using ILW.Visualization.Text;
using TMPro;
using UnityEngine;

namespace ILW.Lab.Runtime
{
    /// <summary>棒の役割（色だけでなく、形と位置でも区別する）。</summary>
    public enum BarRole
    {
        /// <summary>まだ確定していない。</summary>
        Normal,
        /// <summary>今比べている 2 つ（黄色・少し持ち上がり・上に▼の印）。</summary>
        Compared,
        /// <summary>今入れ替えた 2 つ（橙色・弧を描いて移動）。</summary>
        Swapped,
        /// <summary>確定した（緑・台座が緑）。</summary>
        Fixed,
        /// <summary>名前の付いた位置（例：最小の候補）。紫・下に▲と名前。</summary>
        Pointed,
    }

    /// <summary>
    /// 「整列装置」：配列の値を棒の高さと数字で表す 3D 装置（設計書 §8）。
    /// 表示するのは記録（Trace）の状態とイベントだけで、自分では計算しない（設計書 §5）。
    /// 1 つ進んだときだけ動き（入れ替えの弧）を付け、動きが終わると記録した状態とちょうど同じ並びになる。
    /// 座標は 3D 表示の場所（stage）のローカル：x が左右、y が上下、奥（+z）に背景の板。
    /// </summary>
    public sealed class ArrayDevice : MonoBehaviour
    {
        public const float BaseY = -1.2f; // 端末（教卓）より上に出す
        public const float MaxBarHeight = 2.7f;
        public const float Width = 5.2f;

        public static readonly Color NormalColor = new Color(0.45f, 0.62f, 0.86f);
        public static readonly Color ComparedColor = new Color(0.98f, 0.82f, 0.30f);
        public static readonly Color SwappedColor = new Color(0.98f, 0.55f, 0.25f);
        public static readonly Color FixedColor = new Color(0.35f, 0.80f, 0.50f);
        public static readonly Color PointedColor = new Color(0.72f, 0.52f, 0.95f);

        /// <summary>名前の付いた位置の、画面に出す名前（教材データの pointer_名前）。</summary>
        public System.Func<string, string> PointerLabel { get; set; } = name => name;
        /// <summary>範囲（探す範囲など）の名前の文（lo, hi → 文）。教材データの range_label から。</summary>
        public System.Func<int, int, string> RangeLabel { get; set; } = (lo, hi) => "範囲 a[" + lo + "]〜a[" + hi + "]";
        /// <summary>範囲を持たないアルゴリズムで「まだ確定していない範囲」を出すか（並べ替えだけ）。</summary>
        public bool ShowUnfixed { get; set; } = true;
        /// <summary>棒の上に名前を出す位置（データ構造では、数を表す変数 count などは出さない）。</summary>
        public System.Func<string, bool> VisiblePointer { get; set; } = name => true;
        /// <summary>空のマス（データ構造で、まだ使っていない・取り出した後のマス）を出しているか（テスト用）。</summary>
        public bool EmptyShown(int slot) => !slots[slot].Body.gameObject.activeSelf;
        private readonly Dictionary<string, (Transform mark, TextMeshPro label)> pointerViews = new Dictionary<string, (Transform, TextMeshPro)>();

        /// <summary>名前の付いた位置の表示（テスト用）：位置と、出している名前。表示していなければ (-1, "")。</summary>
        public (int slot, string label) PointerShown(string name)
        {
            if (!pointerViews.TryGetValue(name, out var v) || !v.label.gameObject.activeSelf) return (-1, "");
            for (var i = 0; i < slots.Count; i++)
                if (Mathf.Abs(SlotX(i) - v.label.transform.localPosition.x) < 1e-3f) return (i, v.label.text);
            return (-1, v.label.text);
        }

        private sealed class Bar
        {
            public Transform Root, Body, Marker;
            public MeshRenderer BodyRenderer, BaseRenderer;
            public TextMeshPro Label;
            public int Value;
            public float Lift; // 目標の持ち上げ（比べている棒は 0.12 m）
        }

        private readonly List<Bar> slots = new List<Bar>();
        private readonly List<TextMeshPro> indexLabels = new List<TextMeshPro>();
        private Transform rangeBand;
        private TextMeshPro rangeLabel;
        private Mesh cube, pointer, basePlate;
        private BarRole[] roles = new BarRole[0];

        // 入れ替えの動き
        private Bar moveA, moveB;
        private float moveT, moveSeconds;
        private float fromXa, fromXb;

        /// <summary>入れ替えの動きの長さ（秒）。再生の速さに合わせて外から決める。</summary>
        public float SwapSeconds { get; set; } = 0.45f;
        public bool IsAnimating => moveA != null;
        public int Count => slots.Count;

        public static ArrayDevice Create(Transform stage)
        {
            var go = new GameObject("ArrayDevice");
            go.transform.SetParent(stage, false);
            go.transform.localPosition = new Vector3(0f, 0f, 0.5f);
            var d = go.AddComponent<ArrayDevice>();
            var c = new MeshBuilder();
            c.Box(new Vector3(0f, 0.5f, 0f), Vector3.one);
            d.cube = OwnedMeshes.Own(go, c.Build("BarCube"));
            var p = new MeshBuilder();
            p.Prism(Vector3.zero, 0f, 0.12f, 0.18f, 4, Mathf.PI / 4f); // 下を向いた四角すい（▼）
            d.pointer = OwnedMeshes.Own(go, p.Build("BarPointer"));
            var plate = new MeshBuilder();
            plate.Box(new Vector3(0f, -0.05f, 0f), new Vector3(0.3f, 0.1f, 0.3f));
            d.basePlate = OwnedMeshes.Own(go, plate.Build("BarBase")); // 台座はどの棒も同じ形なので 1 つを共有する
            return d;
        }

        public float Spacing => Mathf.Min(0.95f, Width / Mathf.Max(1, slots.Count));

        /// <summary>棒の高さの基準（この記録の最初のデータの最大値。高さは値にちょうど比例する）。</summary>
        public int ScaleMax { get; private set; } = ArrayInputs.MaxValue;
        public float SlotX(int i) => (i - (slots.Count - 1) / 2f) * Spacing;
        /// <summary>値の棒の高さ：値 ÷ 基準の値 × 最大の高さ（値に比例。0 以下の値は高さ 0）。</summary>
        public float HeightFor(int value) => Mathf.Max(0, value) / (float)ScaleMax * MaxBarHeight;

        // ---------------------------------------------------------------- テストと説明のための読み出し

        public float BarHeightAt(int slot) => slots[slot].Body.localScale.y;
        public string LabelAt(int slot) => slots[slot].Label.text;
        public int ValueAt(int slot) => slots[slot].Value;
        public Vector3 BarLocalPosition(int slot) => slots[slot].Root.localPosition;
        public BarRole RoleAt(int slot) => roles[slot];
        public bool MarkerShown(int slot) => slots[slot].Marker.gameObject.activeSelf;
        public string RangeText => rangeLabel != null && rangeLabel.gameObject.activeSelf ? rangeLabel.text : "";

        // ---------------------------------------------------------------- 表示

        /// <summary>
        /// 位置 k の状態を出す。animate が true で、位置 k に来た処理が入れ替えなら、入れ替えの弧を描いて動かす
        /// （動き終わると状態どおり）。それ以外はすぐに状態どおりにする。
        /// </summary>
        public void Show(Trace trace, int k, bool animate)
        {
            var state = trace.StateAt(k);
            // 高さの基準：最初のデータと、記録の中で書き込む値の最大（データ構造は空から始まり、書き込みで値が入る）
            var written = trace.Events.Where(x => x.Kind == EventKind.Write).Select(x => x.Result);
            ScaleMax = System.Math.Max(1, trace.Initial.Values.Concat(written).DefaultIfEmpty(1).Max());
            EnsureSlots(state.Count);
            FinishMove();
            var e = trace.EventAt(k);

            if (animate && e != null && e.Kind == EventKind.Swap && SwapSeconds > 0f)
            {
                // 動きの前は「入れ替える前」の並び（1 つ前の状態）から始める
                ApplyValues(trace.StateAt(k - 1));
                moveA = slots[e.A];
                moveB = slots[e.B];
                fromXa = SlotX(e.A);
                fromXb = SlotX(e.B);
                moveT = 0f;
                moveSeconds = SwapSeconds;
                // 棒の持ち主を先に入れ替えておく（動き終わったとき、位置 A の棒は元の B の棒）
                slots[e.A] = moveB;
                slots[e.B] = moveA;
            }
            else
            {
                ApplyValues(state);
            }
            ApplyRoles(state, e);
            ApplyPointers(state);
            ApplyRange(state);
        }

        private void EnsureSlots(int n)
        {
            if (slots.Count == n) return;
            foreach (var b in slots) Destroy(b.Root.gameObject);
            foreach (var l in indexLabels) Destroy(l.gameObject);
            slots.Clear();
            indexLabels.Clear();
            for (var i = 0; i < n; i++) slots.Add(MakeBar(i));
            roles = new BarRole[n];
            for (var i = 0; i < n; i++)
            {
                var label = Fonts.CreateWorldText("Index" + i, i.ToString(), transform, new Vector3(0f, BaseY - 0.22f, -0.2f), 0.035f, new Color(0.75f, 0.80f, 0.88f));
                indexLabels.Add(label);
            }
            if (rangeBand == null)
            {
                var band = new MeshBuilder();
                band.Box(new Vector3(0f, 0f, 0f), new Vector3(1f, 0.04f, 0.5f));
                rangeBand = Palette.CreateMeshObject("RangeBand", OwnedMeshes.Own(gameObject, band.Build("RangeBand")), new Color(0.25f, 0.55f, 0.95f), transform, 0.8f).transform;
                rangeLabel = Fonts.CreateWorldText("RangeLabel", "", transform, Vector3.zero, 0.032f, new Color(0.55f, 0.78f, 1f));
            }
            LayoutSlots();
        }

        private Bar MakeBar(int i)
        {
            var root = new GameObject("Bar" + i).transform;
            root.SetParent(transform, false);
            var baseGo = Palette.CreateMeshObject("Base", basePlate, Palette.Trim, root);
            var body = new GameObject("Body").transform;
            body.SetParent(root, false);
            body.gameObject.AddComponent<MeshFilter>().sharedMesh = cube;
            var r = body.gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial = Palette.Get(NormalColor);
            var marker = new GameObject("Marker").transform;
            marker.SetParent(root, false);
            marker.gameObject.AddComponent<MeshFilter>().sharedMesh = pointer;
            marker.gameObject.AddComponent<MeshRenderer>().sharedMaterial = Palette.Get(ComparedColor, 1.2f);
            marker.gameObject.SetActive(false);
            var label = Fonts.CreateWorldText("Value", "", root, Vector3.zero, 0.045f, Color.white);
            return new Bar { Root = root, Body = body, BodyRenderer = r, BaseRenderer = baseGo.GetComponent<MeshRenderer>(), Label = label, Marker = marker };
        }

        private void LayoutSlots()
        {
            var w = Spacing * 0.62f;
            for (var i = 0; i < slots.Count; i++)
            {
                slots[i].Root.localPosition = new Vector3(SlotX(i), BaseY, 0f);
                slots[i].Body.localScale = new Vector3(w, slots[i].Body.localScale.y, 0.28f);
                slots[i].Root.GetChild(0).localScale = new Vector3(w / 0.3f * 1.2f, 1f, 1f);
                indexLabels[i].transform.localPosition = new Vector3(SlotX(i), BaseY - 0.22f, -0.2f);
            }
        }

        private void ApplyValues(ArrayState state)
        {
            for (var i = 0; i < slots.Count; i++)
            {
                var b = slots[i];
                b.Value = state[i];
                // 空のマスは棒を出さない（台座だけ。値は中身に数えない）
                var empty = state.IsEmpty(i);
                b.Body.gameObject.SetActive(!empty);
                var h = empty ? 0f : HeightFor(state[i]);
                b.Body.localScale = new Vector3(b.Body.localScale.x, h, b.Body.localScale.z);
                b.Label.text = empty ? "" : state[i].ToString();
                b.Label.transform.localPosition = new Vector3(0f, h + 0.18f, -0.16f);
                b.Marker.localPosition = new Vector3(0f, h + 0.95f, 0f); // 名前の付いた位置の文字（h + 0.62）と重ならない高さ
                b.Root.localPosition = new Vector3(SlotX(i), b.Root.localPosition.y, 0f); // 上下は Animate がなめらかに
            }
        }

        private void ApplyRoles(ArrayState state, AlgoEvent e)
        {
            for (var i = 0; i < slots.Count; i++)
            {
                var role = state.IsFixed(i) ? BarRole.Fixed : state.Pointers.Any(p => p.Value == i && VisiblePointer(p.Key)) ? BarRole.Pointed : BarRole.Normal;
                if (e != null && (i == e.A || i == e.B) && !state.IsFixed(i))
                {
                    if (e.Kind == EventKind.Compare) role = BarRole.Compared;
                    else if (e.Kind == EventKind.Swap || (e.Kind == EventKind.Write && i == e.A)) role = BarRole.Swapped;
                }
                roles[i] = role;
                var b = slots[i];
                b.BodyRenderer.sharedMaterial = Palette.Get(role == BarRole.Compared ? ComparedColor : role == BarRole.Swapped ? SwappedColor
                    : role == BarRole.Fixed ? FixedColor : role == BarRole.Pointed ? PointedColor : NormalColor, role == BarRole.Compared || role == BarRole.Swapped ? 0.35f : 0f);
                b.BaseRenderer.sharedMaterial = Palette.Get(role == BarRole.Fixed ? FixedColor : Palette.Trim, role == BarRole.Fixed ? 0.6f : 0f);
                b.Marker.gameObject.SetActive(role == BarRole.Compared);
                // 比べている棒は少し持ち上げる（色が見分けにくくても分かる）。上下はなめらかに動かす（Animate）
                b.Lift = role == BarRole.Compared ? 0.12f : 0f;
                if (moveA == null || (b != moveA && b != moveB))
                    b.Root.localPosition = new Vector3(SlotX(i), b.Root.localPosition.y, 0f);
            }
        }

        /// <summary>名前の付いた位置：棒の下に▲の形と名前（色だけでなく形と文字でも分かる）。</summary>
        private void ApplyPointers(ArrayState state)
        {
            foreach (var v in pointerViews.Values) { v.mark.gameObject.SetActive(false); v.label.gameObject.SetActive(false); }
            var row = 0;
            foreach (var kv in state.Pointers.OrderBy(p => p.Key))
            {
                if (kv.Value < 0 || kv.Value >= slots.Count || !VisiblePointer(kv.Key)) continue;
                if (!pointerViews.TryGetValue(kv.Key, out var view))
                {
                    var mark = new GameObject("Pointer_" + kv.Key).transform;
                    mark.SetParent(transform, false);
                    mark.gameObject.AddComponent<MeshFilter>().sharedMesh = pointer;
                    mark.gameObject.AddComponent<MeshRenderer>().sharedMaterial = Palette.Get(PointedColor, 1.2f);
                    mark.gameObject.SetActive(false); // 形の印は使わない（名前だけを棒の上に出す）
                    var label = Fonts.CreateWorldText("PointerLabel_" + kv.Key, "", transform, Vector3.zero, 0.03f, PointedColor);
                    view = (mark, label);
                    pointerViews[kv.Key] = view;
                }
                // 名前は棒の上（値の数字のすぐ上）に出す。棒の下は手前の端末に隠れるため
                var x = SlotX(kv.Value);
                var h = state.IsEmpty(kv.Value) ? 0f : HeightFor(state[kv.Value]);
                view.label.text = PointerLabel(kv.Key);
                view.label.transform.localPosition = new Vector3(x, BaseY + h + 0.62f + row * 0.25f, -0.2f);
                view.label.gameObject.SetActive(true);
                row++;
            }
        }

        /// <summary>まだ確定していない範囲を床の帯と文字で示す。</summary>
        private void ApplyRange(ArrayState state)
        {
            int first = 0, last = -1;
            string label;
            if (state.Range.HasValue)
            {
                // 記録の範囲（探す範囲など）。hi < lo は空の範囲で、帯を出さない
                first = Mathf.Max(0, state.Range.Value.lo);
                last = Mathf.Min(state.Count - 1, state.Range.Value.hi);
                label = RangeLabel(state.Range.Value.lo, state.Range.Value.hi);
            }
            else
            {
                if (ShowUnfixed) for (var i = 0; i < state.Count; i++) if (!state.IsFixed(i)) last = i;
                label = "未確定の範囲 a[0]〜a[" + last + "]";
            }
            var show = last >= first && state.Count > 0;
            rangeBand.gameObject.SetActive(show);
            rangeLabel.gameObject.SetActive(show);
            if (!show) return;
            var x0 = SlotX(first) - Spacing / 2f;
            var x1 = SlotX(last) + Spacing / 2f;
            rangeBand.localPosition = new Vector3((x0 + x1) / 2f, BaseY - 0.13f, 0f);
            rangeBand.localScale = new Vector3(x1 - x0, 1f, 1f);
            rangeLabel.text = label;
            rangeLabel.transform.localPosition = new Vector3((x0 + x1) / 2f, BaseY - 0.45f, -0.2f);
        }

        private void Update() => Animate(Time.deltaTime);

        /// <summary>入れ替えの動きを進める（テストから時間を進められるよう公開）。</summary>
        public void Animate(float dt)
        {
            // 持ち上げ・下ろし（入れ替えで動いている棒以外）
            foreach (var b in slots)
            {
                if (b == moveA || b == moveB) continue;
                var p = b.Root.localPosition;
                b.Root.localPosition = new Vector3(p.x, Mathf.MoveTowards(p.y, BaseY + b.Lift, dt * 1.2f), 0f);
            }
            if (moveA == null) return;
            moveT = Mathf.Min(1f, moveT + dt / moveSeconds);
            var s = moveT * moveT * (3f - 2f * moveT);
            var lift = Mathf.Sin(moveT * Mathf.PI) * 0.7f;
            // A（左にいた棒）は上を、B は少し手前の下側を通り、ぶつからないようにする
            moveA.Root.localPosition = new Vector3(Mathf.Lerp(fromXa, fromXb, s), BaseY + lift, -Mathf.Sin(moveT * Mathf.PI) * 0.35f);
            moveB.Root.localPosition = new Vector3(Mathf.Lerp(fromXb, fromXa, s), BaseY + lift * 0.3f, Mathf.Sin(moveT * Mathf.PI) * 0.15f);
            if (moveT >= 1f) FinishMove();
        }

        /// <summary>動きを終わらせ、棒を記録どおりの位置に置く。</summary>
        private void FinishMove()
        {
            if (moveA == null) return;
            moveA = moveB = null;
            for (var i = 0; i < slots.Count; i++)
                slots[i].Root.localPosition = new Vector3(SlotX(i), BaseY, 0f);
        }
    }
}
