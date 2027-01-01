using System.Collections.Generic;
using System.Linq;
using ILW.Lessons.Eng.Circuit;
using ILW.Models.Eng.Circuits;
using ILW.Visualization.LowPoly;
using ILW.Visualization.Text;
using TMPro;
using UnityEngine;

namespace ILW.LessonViews.Eng.Circuit
{
    /// <summary>回路の見せ方。</summary>
    public sealed class CircuitDisplayOptions
    {
        /// <summary>電位を高さで表すか（false なら平らな回路図）。</summary>
        public bool Heights = true;
        /// <summary>電流（流れる光の粒と電流の値）を見せるか。練習問題では答えになるので出さない。</summary>
        public bool ShowCurrents = true;
        /// <summary>電流の値だけは見せる（粒は出さない）。電流則の問題で、隠した素子以外の電流を見せるため。</summary>
        public bool ShowCurrentLabels = true;
        /// <summary>節点の電位を見せるか。練習問題では電位の差が電圧の答えになるので出さない。</summary>
        public bool ShowPotentials = true;
        /// <summary>値を隠す素子（練習問題で聞いている素子）。</summary>
        public string Hidden;
        /// <summary>強調する素子（選んだ素子）。</summary>
        public string Selected;
    }

    /// <summary>
    /// 机の上の回路（S-L3）。素子・導線・電源はすべてコードで作る。
    /// 節点の高さ ＝ 電位（基準の G が机の面）、抵抗は坂、電源は段差になる。電流は導線を流れる光の粒（速さ ∝ 電流、向き ＝ 電流の向き）。
    /// 計算はしない（電位・電流・導線の電流は教材の計算結果をそのまま使う）。
    /// </summary>
    public sealed class CircuitDisplay : MonoBehaviour
    {
        public const float MaxHeight = 1.3f;
        public const float DotSpacing = 0.28f;
        public const float MaxDotSpeed = 0.9f;
        private const float WireThickness = 0.035f;

        private static readonly Color WireColor = new Color(0.85f, 0.62f, 0.35f);
        private static readonly Color OffColor = new Color(0.35f, 0.37f, 0.40f);
        private static readonly Color ResistorColor = new Color(0.86f, 0.78f, 0.60f);
        private static readonly Color PlusColor = new Color(0.90f, 0.30f, 0.25f);
        private static readonly Color MinusColor = new Color(0.25f, 0.45f, 0.85f);
        private static readonly Color DotColor = new Color(1f, 0.92f, 0.45f);
        private static readonly Color SelectedColor = new Color(0.40f, 0.85f, 1f);

        private static Mesh cube, dotMesh;

        private sealed class Flow
        {
            public Vector3 A, B;
            public float Speed;      // m/s（向きを含む：負なら B→A）
            public readonly List<Transform> Dots = new List<Transform>();
            public float Phase;
        }

        private readonly List<Flow> flows = new List<Flow>();
        private readonly List<TextMeshPro> labels = new List<TextMeshPro>();
        private readonly List<Vector3> labelHomes = new List<Vector3>();
        private const float LabelNearness = 0.5f;
        private readonly Dictionary<string, string> elementLabels = new Dictionary<string, string>();
        private readonly Dictionary<int, float> nodeHeights = new Dictionary<int, float>();
        private readonly Dictionary<string, string> nodeLabels = new Dictionary<string, string>();
        private Transform content;
        private float shake = -1f;
        private float glow = -1f;
        private readonly List<Renderer> bodies = new List<Renderer>();

        /// <summary>素子の横に出している文字（テスト用）。</summary>
        public IReadOnlyDictionary<string, string> ElementLabels => elementLabels;
        /// <summary>節点の横に出している文字（テスト用）。</summary>
        public IReadOnlyDictionary<string, string> NodeLabels => nodeLabels;
        /// <summary>動いている光の粒の数（テスト用）。</summary>
        public int DotCount => flows.Sum(f => f.Dots.Count);
        /// <summary>粒が流れている導線・素子の数（テスト用）。</summary>
        public int FlowCount => flows.Count;
        public float NodeHeight(int node) => nodeHeights.TryGetValue(node, out var h) ? h : 0f;
        public bool IsShaking => shake >= 0f;
        public bool IsGlowing => glow >= 0f;

        public static CircuitDisplay Create(Transform stage)
        {
            var go = new GameObject("CircuitDisplay");
            go.transform.SetParent(stage, false);
            // 背景の板の手前の、少し低い所に机を置く（カメラは上から見下ろす）
            go.transform.localPosition = new Vector3(0f, -0.9f, -0.6f);
            return go.AddComponent<CircuitDisplay>();
        }

        private void Awake()
        {
            if (cube == null)
            {
                var b = new MeshBuilder();
                b.Box(Vector3.zero, Vector3.one);
                cube = b.Build("CircuitCube");
                b = new MeshBuilder();
                b.Sphere(Vector3.zero, 0.04f, 3, 6);
                dotMesh = b.Build("CircuitDot");
            }
        }

        public void Show(CircuitResult r, CircuitDisplayOptions o)
        {
            if (content != null) Destroy(content.gameObject);
            flows.Clear();
            labels.Clear();
            labelHomes.Clear();
            bodies.Clear();
            elementLabels.Clear();
            nodeHeights.Clear();
            nodeLabels.Clear();
            content = new GameObject("Content").transform;
            content.SetParent(transform, false);

            // 机
            Box(content, new Vector3(0f, -0.04f, 0f), Quaternion.identity, new Vector3(5.0f, 0.06f, 2.8f), new Color(0.10f, 0.14f, 0.20f), 0f);

            var s = r.Solution;
            var c = r.Circuit;
            var p = r.Preset;
            var maxV = s.Solved ? s.Potentials.Select(x => Mathf.Abs((float)x.ToDouble())).DefaultIfEmpty(0f).Max() : 0f;
            for (var n = 0; n < p.Nodes.Count; n++)
                nodeHeights[n] = o.Heights && s.Solved && maxV > 0f ? (float)s.Potentials[n].ToDouble() / maxV * MaxHeight : 0f;
            Vector3 At(Vector2 xy, int node) => new Vector3(xy.x, 0.06f + nodeHeights[node], xy.y);

            var maxI = s.Solved ? c.Elements.Select(e => Mathf.Abs((float)s.Current(e).ToDouble())).DefaultIfEmpty(0f).Max() : 0f;
            float Speed(Rational i) => maxI <= 0f || i.IsZero ? 0f : Mathf.Sign((float)i.ToDouble()) * Mathf.Max(0.15f, MaxDotSpeed * Mathf.Abs((float)i.ToDouble()) / maxI);

            // 素子
            foreach (var t in p.Parts)
            {
                var on = r.Contains(t.Name);
                var (fromXY, toXY) = CircuitLayout.Ends(p.Id, t.Name);
                var a = At(fromXY, t.From);
                var b = At(toXY, t.To);
                var color = on ? (t.Kind == ElementKind.Resistor ? ResistorColor : WireColor) : OffColor;
                var selected = o.Selected == t.Name;
                if (t.Kind == ElementKind.Resistor) BuildResistor(a, b, on ? WireColor : OffColor, selected ? SelectedColor : color, selected);
                else BuildBattery(a, b, on ? WireColor : OffColor, selected);
                if (t.Name == p.Switched) BuildSwitch(a, b, r.SwitchClosed);

                // 文字：名前と値（隠す素子は「？」）、電流と電圧
                var value = r.Values[t.Parameter] + (t.Kind == ElementKind.Resistor ? " Ω" : " V");
                var text = t.Name + "  " + value;
                if (o.Hidden == t.Name) text += "\n？"; // 練習問題で聞いている素子の電流・電圧は出さない
                else if (on && s.Solved && o.ShowCurrentLabels)
                {
                    var e = c[t.Name];
                    var current = Fmt(s.Current(e).Abs()) + " A";
                    text += t.Kind == ElementKind.Resistor ? "\n" + current + "・" + Fmt(s.Voltage(e)) + " V" : "\n" + current;
                }
                else if (!on) text += "\n（切れている）";
                elementLabels[t.Name] = text;
                // 文字は素子の少し上、回路の中心から外側へずらして置く（真ん中で重ならないように）
                var center = (a + b) / 2f;
                var outward = new Vector3(center.x, 0f, center.z);
                outward = outward.sqrMagnitude > 0.01f ? outward.normalized * 0.4f : Vector3.zero;
                Label(text, center + Vector3.up * 0.22f + outward, selected ? SelectedColor : Color.white, 0.024f);

                if (on && s.Solved && o.ShowCurrents) AddFlow(a, b, Speed(s.Current(c[t.Name])));
            }

            // 節点の導線（端子の並びの順に、曲がり角を通ってつなぐ）と柱（高さが分かるように）
            foreach (var kv in p.Terminals)
            {
                var node = kv.Key;
                var points = kv.Value.Select(name => At(CircuitLayout.Terminal(p, name, node), node)).ToList();
                var along = r.Wires.TryGetValue(node, out var w) ? w : null;
                for (var k = 0; k + 1 < points.Count; k++)
                {
                    var a = points[k];
                    var b = points[k + 1];
                    var corner2 = CircuitLayout.Corner(new Vector2(a.x, a.z), new Vector2(b.x, b.z));
                    var corner = new Vector3(corner2.x, a.y, corner2.y);
                    Segment(content, a, corner, WireColor, WireThickness);
                    Segment(content, corner, b, WireColor, WireThickness);
                    if (along != null && o.ShowCurrents)
                    {
                        var sp = Speed(along[k]);
                        AddFlow(a, corner, sp);
                        AddFlow(corner, b, sp);
                    }
                }
                if (o.Heights)
                    foreach (var pt in points.Distinct())
                        if (pt.y > 0.1f) Segment(content, new Vector3(pt.x, 0f, pt.z), pt, OffColor, 0.012f);
                // 節点の名前と電位
                var top = points[0] + Vector3.up * 0.18f + Vector3.back * 0.12f;
                var potential = s.Solved && o.ShowPotentials ? " " + Fmt(s.Potentials[node]) + " V" : "";
                nodeLabels[c.NodeLabels[node]] = c.NodeLabels[node] + potential;
                Label(c.NodeLabels[node] + potential, top, new Color(1f, 0.85f, 0.5f), 0.022f);
            }
        }

        /// <summary>3D の文字は短く：整数でなければ小数の近い値（正確な分数は部品の表と説明に出す）。</summary>
        private static string Fmt(Rational x) => x.IsInteger ? x.ToString() : "≈" + x.ToDecimalString();

        private void AddFlow(Vector3 a, Vector3 b, float speed)
        {
            if (Mathf.Approximately(speed, 0f)) return;
            var len = Vector3.Distance(a, b);
            if (len < 0.05f) return;
            var f = new Flow { A = a, B = b, Speed = speed };
            var count = Mathf.Max(1, Mathf.FloorToInt(len / DotSpacing));
            for (var i = 0; i < count; i++)
            {
                var dot = new GameObject("Dot").transform;
                dot.SetParent(content, false);
                dot.gameObject.AddComponent<MeshFilter>().sharedMesh = dotMesh;
                dot.gameObject.AddComponent<MeshRenderer>().sharedMaterial = Palette.Get(DotColor, 2.2f);
                f.Dots.Add(dot);
            }
            flows.Add(f);
            Place(f);
        }

        private void Place(Flow f)
        {
            var len = Vector3.Distance(f.A, f.B);
            for (var i = 0; i < f.Dots.Count; i++)
            {
                var d = Mathf.Repeat(f.Phase + i * DotSpacing, f.Dots.Count * DotSpacing);
                var t = Mathf.Clamp01(d / len);
                f.Dots[i].localPosition = Vector3.Lerp(f.A, f.B, t) + Vector3.up * 0.04f;
                f.Dots[i].gameObject.SetActive(d <= len);
            }
        }

        private void Update() => Tick(Time.deltaTime);

        public void Tick(float dt)
        {
            foreach (var f in flows)
            {
                f.Phase += f.Speed * dt;
                Place(f);
            }
            var cam = UnityEngine.Camera.main;
            for (var i = 0; i < labels.Count; i++) FaceCamera(i, cam);
            if (shake >= 0f)
            {
                shake += dt;
                var k = 1f - shake / 0.5f;
                transform.localPosition = new Vector3(Mathf.Sin(shake * 55f) * 0.05f * Mathf.Max(0f, k), -0.9f, -0.6f);
                if (shake > 0.5f) { shake = -1f; transform.localPosition = new Vector3(0f, -0.9f, -0.6f); }
            }
            if (glow >= 0f)
            {
                glow += dt;
                var w = Mathf.Sin(Mathf.Clamp01(glow / 0.8f) * Mathf.PI);
                foreach (var r in bodies) if (r != null) r.material.SetColor("_EmissionColor", new Color(0.3f, 1f, 0.5f) * (w * 1.5f));
                if (glow > 0.8f) glow = -1f;
            }
        }

        /// <summary>正解の演出：部品が緑に光る。</summary>
        public void PlayCorrect() { glow = 0f; shake = -1f; }

        /// <summary>不正解の演出：机が小さく揺れる。</summary>
        public void PlayWrong() { shake = 0f; glow = -1f; }

        // ---------------- 形 ----------------

        private void BuildResistor(Vector3 a, Vector3 b, Color leadColor, Color bodyColor, bool selected)
        {
            var dir = (b - a).normalized;
            var mid = (a + b) / 2f;
            const float half = 0.26f;
            Segment(content, a, mid - dir * half, leadColor, WireThickness);
            Segment(content, mid + dir * half, b, leadColor, WireThickness);
            var body = Box(content, mid, Quaternion.LookRotation(dir, Vector3.up), new Vector3(0.18f, 0.16f, half * 2f), bodyColor, selected ? 0.6f : 0.1f);
            bodies.Add(body.GetComponent<Renderer>());
            // 帯（抵抗らしく見せる飾り。値は文字で示す）
            for (var k = -1; k <= 1; k++)
                Box(content, mid + dir * (k * 0.12f), Quaternion.LookRotation(dir, Vector3.up), new Vector3(0.19f, 0.17f, 0.03f), new Color(0.35f, 0.22f, 0.15f), 0f);
        }

        private void BuildBattery(Vector3 minus, Vector3 plus, Color leadColor, bool selected)
        {
            var dir = (plus - minus).normalized;
            var mid = (minus + plus) / 2f;
            var rot = Quaternion.LookRotation(dir, Vector3.up);
            Segment(content, minus, mid - dir * 0.06f, leadColor, WireThickness);
            Segment(content, mid + dir * 0.06f, plus, leadColor, WireThickness);
            // ＋極は長く薄い板、−極は短く厚い板（電池の記号を立体にしたもの）
            var p = Box(content, mid + dir * 0.06f, rot, new Vector3(0.5f, 0.16f, 0.03f), PlusColor, selected ? 0.8f : 0.3f);
            var m = Box(content, mid - dir * 0.06f, rot, new Vector3(0.26f, 0.12f, 0.07f), MinusColor, selected ? 0.8f : 0.3f);
            bodies.Add(p.GetComponent<Renderer>());
            bodies.Add(m.GetComponent<Renderer>());
            Label("＋", mid + dir * 0.2f + Vector3.up * 0.12f, PlusColor, 0.03f);
        }

        private void BuildSwitch(Vector3 a, Vector3 b, bool closed)
        {
            var dir = (b - a).normalized;
            var start = a + dir * 0.08f;
            var length = 0.22f;
            Box(content, start, Quaternion.identity, new Vector3(0.05f, 0.05f, 0.05f), Color.white, 0.2f);
            var lever = closed ? dir : (Quaternion.AngleAxis(-35f, Vector3.Cross(dir, Vector3.up)) * dir);
            Segment(content, start, start + lever * length, closed ? Color.white : new Color(1f, 0.5f, 0.3f), 0.03f);
            Label(closed ? "S 閉" : "S 開", start + Vector3.up * 0.25f, closed ? Color.white : new Color(1f, 0.6f, 0.4f), 0.022f);
        }

        private GameObject Box(Transform parent, Vector3 center, Quaternion rot, Vector3 size, Color color, float emission)
        {
            var go = new GameObject("Part");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = center;
            go.transform.localRotation = rot;
            go.transform.localScale = size;
            go.AddComponent<MeshFilter>().sharedMesh = cube;
            go.AddComponent<MeshRenderer>().sharedMaterial = Palette.Get(color, emission);
            return go;
        }

        private void Segment(Transform parent, Vector3 a, Vector3 b, Color color, float thickness)
        {
            var len = Vector3.Distance(a, b);
            if (len < 1e-4f) return;
            Box(parent, (a + b) / 2f, Quaternion.LookRotation((b - a) / len, Mathf.Abs(Vector3.Dot((b - a) / len, Vector3.up)) > 0.99f ? Vector3.forward : Vector3.up),
                new Vector3(thickness, thickness, len), color, 0.15f);
        }

        private void Label(string text, Vector3 at, Color color, float size)
        {
            var t = Fonts.CreateWorldText("Label", text, content, at, size, color);
            // 暗い縁（明るい抵抗の上でも読めるように）。TextMeshPro の outlineWidth は、このシェーダーでは
            // OUTLINE_ON が有効な材質が要り、実行時に作った文字には描かれない。暗い同じ文字を少しずらして後ろに重ねる
            t.renderer.sortingOrder = 1;
            foreach (var shift in EdgeShifts)
            {
                var edge = Fonts.CreateWorldText("LabelEdge", text, t.transform, shift * size, size, EdgeColor);
                edge.renderer.sortingOrder = 0;
            }
            labels.Add(t);
            labelHomes.Add(at);
            FaceCamera(labels.Count - 1, UnityEngine.Camera.main);
        }

        /// <summary>
        /// 文字をカメラへ向け、部品の箱に隠れないように、カメラと元の場所の間まで寄せる。
        /// 寄せた分だけ小さくするので、画面での位置と大きさは変わらない。
        /// </summary>
        private void FaceCamera(int i, UnityEngine.Camera cam)
        {
            if (cam == null) return;
            var t = labels[i].transform;
            t.rotation = cam.transform.rotation;
            t.position = Vector3.Lerp(cam.transform.position, content.TransformPoint(labelHomes[i]), LabelNearness);
            t.localScale = Vector3.one * LabelNearness;
        }

        private static readonly Color EdgeColor = new Color32(10, 20, 40, 255);
        private static readonly Vector3[] EdgeShifts =
        {
            new Vector3(0.35f, 0.35f), new Vector3(0.35f, -0.35f), new Vector3(-0.35f, 0.35f), new Vector3(-0.35f, -0.35f),
        };
    }
}
