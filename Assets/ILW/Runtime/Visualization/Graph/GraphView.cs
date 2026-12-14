using System.Collections.Generic;
using ILW.Visualization.LowPoly;
using ILW.Visualization.Text;
using TMPro;
using UnityEngine;

namespace ILW.Visualization.Graph
{
    /// <summary>
    /// <see cref="GraphModel"/> を 3D で描く：頂点＝球、対＝矢印、(a,a)＝輪、足りない対＝点線。
    /// 頂点は新しい位置へなめらかに移動する（並べ方を変えたとき「島のように集まる」動き）。
    /// 描くだけで、どの辺をどう描くかは受け取ったモデルのとおりにする（判定はしない）。
    ///
    /// 演出（S8）：新しく現れた頂点はふくらんで現れ、新しく現れた辺は根元から先へ伸びる。
    /// 前から描いていた辺は伸ばし直さない（操作のたびに全部が描き直されて見づらくならないように）。
    /// 答え合わせの結果に合わせて、頂点が跳ねる（正解）・図が揺れる（不正解）。どれも見た目だけで、モデルは変えない。
    /// </summary>
    public sealed class GraphView : MonoBehaviour
    {
        public const float NodeRadius = 0.2f;
        private const float ShaftRadius = 0.028f;
        private const float HeadLength = 0.16f;
        private const float HeadRadius = 0.075f;
        private const float PairOffset = 0.09f;
        private const float LoopRadius = 0.17f;
        private const float MoveSpeed = 6f;
        /// <summary>頂点が現れる・辺が伸びるのにかかる秒数。</summary>
        public const float AppearDuration = 0.35f;
        public const float GrowDuration = 0.35f;
        public const float CelebrateDuration = 0.9f;
        public const float ShakeDuration = 0.5f;

        public static readonly Color EdgeColor = new Color(0.86f, 0.92f, 1f);
        public static readonly Color ViolationColor = new Color(1f, 0.25f, 0.22f);
        public static readonly Color AddedColor = new Color(0.30f, 0.90f, 0.45f);
        public static readonly Color NewColor = new Color(1f, 0.85f, 0.2f);
        public static readonly Color PathColor = new Color(0.35f, 1f, 0.55f);
        public static readonly Color CaptionColor = new Color(1f, 0.92f, 0.55f);
        private const float PathThickness = 2.0f;
        private const float LabelOffset = 0.16f;

        private static Mesh shaftMesh, headMesh, sphereMesh, loopMesh;

        private readonly List<NodeVisual> nodes = new List<NodeVisual>();
        private readonly List<EdgeVisual> edges = new List<EdgeVisual>();
        private Material violationMaterial;
        private Material newMaterial;
        private float time;
        private float celebrate = -1f;
        private float shake = -1f;
        private Vector3 basePosition;
        private bool basePositionKnown;

        /// <summary>いま描いているモデル。</summary>
        public GraphModel Model { get; private set; }
        public int NodeCount => nodes.Count;
        /// <summary>描いた辺の GameObject（テストで「描画されたもの」を数えるため）。</summary>
        public IReadOnlyList<GameObject> EdgeObjects
        {
            get
            {
                var list = new List<GameObject>();
                foreach (var e in edges) list.Add(e.Root);
                return list;
            }
        }

        private sealed class NodeVisual
        {
            public Transform Root;
            public Transform Sphere;
            public TextMeshPro Label;
            public TextMeshPro Caption;
            public Vector3 Target;
            public float Appear;      // 0→1：現れる途中
            public float BaseScale = 1f;
        }

        private sealed class EdgeVisual
        {
            public GraphEdge Edge;
            public GameObject Root;
            public readonly List<Transform> Shafts = new List<Transform>();
            public Transform Head;
            public Transform Loop;
            public TextMeshPro Text;    // 辺の中ほどの文（重み）
            public float Grow;        // 0→1：根元から先へ伸びる途中
        }

        /// <summary>辺 i の伸び具合（0〜1。テスト用）。</summary>
        public float EdgeGrowth(int i) => edges[i].Grow;
        /// <summary>頂点 i の現れ具合（0〜1。テスト用）。</summary>
        public float NodeAppear(int i) => nodes[i].Appear;
        public bool IsCelebrating => celebrate >= 0f;
        public bool IsShaking => shake >= 0f;

        public static GraphView Create(Transform parent)
        {
            var go = new GameObject("GraphView");
            go.transform.SetParent(parent, false);
            return go.AddComponent<GraphView>();
        }

        private void Awake()
        {
            EnsureMeshes();
            violationMaterial = new Material(Palette.Get(ViolationColor, 1f)) { name = "GraphViolation" };
            newMaterial = new Material(Palette.Get(NewColor, 1f)) { name = "GraphNew" };
        }

        /// <summary>モデルを描く。頂点の数・名前が同じなら頂点は作り直さず、新しい位置へ動かす。</summary>
        public void Show(GraphModel model)
        {
            Model = model ?? throw new System.ArgumentNullException(nameof(model));
            var rebuilt = SyncNodes(model);
            // 前にも同じ辺（向き・見た目とも）があったなら、伸ばし直さない
            var shown = new HashSet<(int, int, EdgeStyle, bool)>();
            if (!rebuilt) foreach (var e in edges) if (e.Grow >= 1f) shown.Add(Key(e.Edge));
            foreach (var e in edges) Destroy(e.Root);
            edges.Clear();
            foreach (var edge in model.Edges)
            {
                var v = CreateEdge(edge, model);
                v.Grow = shown.Contains(Key(edge)) ? 1f : 0f;
                edges.Add(v);
            }
            UpdateEdges();
        }

        private static (int, int, EdgeStyle, bool) Key(GraphEdge e) => (e.From, e.To, e.Style, e.Directed);

        /// <summary>動きの途中を飛ばして目標の位置に置く（現れる・伸びる演出も終わらせる）。</summary>
        public void SnapToTargets()
        {
            foreach (var n in nodes)
            {
                n.Root.localPosition = n.Target;
                n.Appear = 1f;
            }
            foreach (var e in edges) e.Grow = 1f;
            UpdateEdges();
            ApplyNodeScales();
        }

        /// <summary>正解の演出：頂点が順に跳ねる。</summary>
        public void PlayCorrect()
        {
            celebrate = 0f;
            shake = -1f;
        }

        /// <summary>不正解の演出：図が左右に小さく揺れる。</summary>
        public void PlayWrong()
        {
            shake = 0f;
            celebrate = -1f;
        }

        /// <summary>頂点 i のいまの位置（グラフのローカル座標）。</summary>
        public Vector3 NodePosition(int i) => nodes[i].Root.localPosition;

        /// <summary>頂点を合わせる。作り直したら true。</summary>
        private bool SyncNodes(GraphModel model)
        {
            var same = nodes.Count == model.Nodes.Count;
            for (var i = 0; same && i < nodes.Count; i++) same = nodes[i].Label.text == model.Nodes[i].Label;
            if (!same)
            {
                foreach (var n in nodes) Destroy(n.Root.gameObject);
                nodes.Clear();
                foreach (var node in model.Nodes)
                {
                    var root = new GameObject("Node_" + node.Label).transform;
                    root.SetParent(transform, false);
                    root.localPosition = node.Position;
                    var sphere = new GameObject("Sphere").transform;
                    sphere.SetParent(root, false);
                    sphere.gameObject.AddComponent<MeshFilter>().sharedMesh = sphereMesh;
                    sphere.gameObject.AddComponent<MeshRenderer>();
                    var label = Fonts.CreateWorldText("Label", node.Label, root, new Vector3(0f, 0f, -NodeRadius * 1.3f - 0.03f), 0.05f, Color.white);
                    label.outlineWidth = 0.25f;
                    label.outlineColor = new Color32(10, 20, 40, 255);
                    var caption = Fonts.CreateWorldText("Caption", "", root, new Vector3(0.3f, -0.26f, -0.1f), 0.04f, CaptionColor);
                    caption.outlineWidth = 0.3f;
                    caption.outlineColor = new Color32(10, 20, 40, 255);
                    nodes.Add(new NodeVisual { Root = root, Sphere = sphere, Label = label, Caption = caption, Target = node.Position, Appear = 0f });
                }
            }
            for (var i = 0; i < nodes.Count; i++)
            {
                var node = model.Nodes[i];
                nodes[i].Target = node.Position;
                var highlight = node.Style == NodeStyle.Highlight;
                nodes[i].Sphere.GetComponent<MeshRenderer>().sharedMaterial = Palette.Get(node.Color, highlight ? 1.2f : 0.35f);
                nodes[i].BaseScale = highlight ? 1.25f : 1f;
                nodes[i].Caption.text = node.Caption ?? "";
            }
            ApplyNodeScales();
            return !same;
        }

        private void ApplyNodeScales()
        {
            for (var i = 0; i < nodes.Count; i++)
            {
                var n = nodes[i];
                var a = EaseOutBack(n.Appear);
                n.Sphere.localScale = Vector3.one * (n.BaseScale * a);
                n.Label.transform.localScale = Vector3.one * Mathf.Clamp01(a);
                // 正解の演出：頂点ごとに少しずつ遅れて跳ねる（球だけを動かし、頂点の位置は変えない）
                var hop = 0f;
                if (celebrate >= 0f)
                {
                    var t = celebrate - i * 0.06f;
                    if (t > 0f && t < 0.45f) hop = Mathf.Sin(t / 0.45f * Mathf.PI) * 0.18f;
                }
                n.Sphere.localPosition = new Vector3(0f, hop, 0f);
            }
        }

        /// <summary>少し行き過ぎてから戻る（ふくらんで現れる感じ）。</summary>
        private static float EaseOutBack(float t)
        {
            t = Mathf.Clamp01(t);
            const float c = 1.7f;
            var u = t - 1f;
            return 1f + (c + 1f) * u * u * u + c * u * u;
        }

        private EdgeVisual CreateEdge(GraphEdge edge, GraphModel model)
        {
            var v = new EdgeVisual { Edge = edge, Root = new GameObject("Edge_" + edge.From + "_" + edge.To + "_" + edge.Style) };
            v.Root.transform.SetParent(transform, false);
            var material = MaterialFor(edge.Style);
            if (edge.IsLoop)
            {
                v.Loop = Part(v.Root.transform, "Loop", loopMesh, material);
                return v;
            }
            var pieces = edge.Style == EdgeStyle.Missing ? 6 : 1;
            for (var i = 0; i < pieces; i++) v.Shafts.Add(Part(v.Root.transform, "Shaft", shaftMesh, material));
            if (edge.Directed) v.Head = Part(v.Root.transform, "Head", headMesh, material);
            if (edge.Label != null)
            {
                v.Text = Fonts.CreateWorldText("Weight", edge.Label, v.Root.transform, Vector3.zero, 0.045f, Color.white);
                v.Text.outlineWidth = 0.3f;
                v.Text.outlineColor = new Color32(10, 20, 40, 255);
            }
            return v;
        }

        private Material MaterialFor(EdgeStyle style)
        {
            switch (style)
            {
                case EdgeStyle.Violation: return violationMaterial;
                case EdgeStyle.Missing: return Palette.Get(ViolationColor, 0.6f);
                case EdgeStyle.Added: return Palette.Get(AddedColor, 0.7f);
                case EdgeStyle.NewlyAdded: return newMaterial;
                case EdgeStyle.Checked: return Palette.Get(NewColor, 0.5f);
                case EdgeStyle.Path: return Palette.Get(PathColor, 0.9f);
                default: return Palette.Get(EdgeColor, 0.25f);
            }
        }

        private static Transform Part(Transform parent, string name, Mesh mesh, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            return go.transform;
        }

        private void Update()
        {
            Tick(Time.deltaTime);
        }

        /// <summary>dt 秒ぶん動かす（テストから直接呼べる）。</summary>
        public void Tick(float dt)
        {
            time += dt;
            var k = 1f - Mathf.Exp(-MoveSpeed * dt);
            foreach (var n in nodes)
            {
                n.Root.localPosition = Vector3.Lerp(n.Root.localPosition, n.Target, k);
                n.Appear = Mathf.Min(1f, n.Appear + dt / AppearDuration);
            }
            // 辺は頂点が現れてから伸び始める
            var nodesReady = nodes.TrueForAll(n => n.Appear >= 0.6f);
            if (nodesReady) foreach (var e in edges) e.Grow = Mathf.Min(1f, e.Grow + dt / GrowDuration);
            if (celebrate >= 0f) { celebrate += dt; if (celebrate > CelebrateDuration) celebrate = -1f; }
            UpdateShake(dt);
            UpdateEdges();
            ApplyNodeScales();

            var pulse = 0.5f + 0.5f * Mathf.Sin(time * 6f);
            violationMaterial.SetColor("_EmissionColor", ViolationColor * Mathf.Lerp(0.4f, 2.2f, pulse));
            newMaterial.SetColor("_EmissionColor", NewColor * Mathf.Lerp(0.4f, 2.0f, pulse));

            // 名前は常にカメラの方を向ける
            var cam = UnityEngine.Camera.main;
            if (cam != null)
            {
                foreach (var n in nodes)
                {
                    // 回り込んで見ても球に隠れないよう、名前は球のカメラ側に置く
                    n.Label.transform.SetPositionAndRotation(
                        n.Root.position - cam.transform.forward * (NodeRadius * 1.3f + 0.03f) * transform.lossyScale.x,
                        cam.transform.rotation);
                    n.Caption.transform.rotation = cam.transform.rotation;
                }
                foreach (var e in edges) if (e.Text != null) e.Text.transform.rotation = cam.transform.rotation;
            }
        }

        private void UpdateShake(float dt)
        {
            if (!basePositionKnown) { basePosition = transform.localPosition; basePositionKnown = true; }
            if (shake < 0f) return;
            shake += dt;
            if (shake > ShakeDuration)
            {
                shake = -1f;
                transform.localPosition = basePosition;
                return;
            }
            var damp = 1f - shake / ShakeDuration;
            transform.localPosition = basePosition + Vector3.right * (Mathf.Sin(shake * 55f) * 0.06f * damp);
        }

        private void UpdateEdges()
        {
            if (nodes.Count == 0) return;
            var centroid = Vector3.zero;
            foreach (var n in nodes) centroid += n.Root.localPosition;
            centroid /= nodes.Count;

            foreach (var e in edges)
            {
                var edge = e.Edge;
                var p = nodes[edge.From].Root.localPosition;
                if (edge.IsLoop)
                {
                    // 頂点の外側（グラフの中心と反対側）に輪を付ける
                    var outward = p - centroid;
                    outward.z = 0f;
                    if (outward.sqrMagnitude < 1e-4f) outward = Vector3.up;
                    outward.Normalize();
                    e.Loop.localPosition = p + outward * (NodeRadius + LoopRadius * 0.8f);
                    e.Loop.localRotation = Quaternion.LookRotation(Vector3.forward, outward);
                    e.Loop.localScale = Vector3.one * Mathf.Max(0.001f, e.Grow);
                    continue;
                }

                var q = nodes[edge.To].Root.localPosition;
                var dir = q - p;
                var len = dir.magnitude;
                if (len < 1e-4f) { e.Root.SetActive(false); continue; }
                e.Root.SetActive(true);
                dir /= len;
                // 逆向きの対もあるときは、2本が重ならないよう横にずらす
                var side = Model.HasEdge(edge.To, edge.From) && edge.Directed
                    ? Vector3.Cross(dir, Vector3.forward).normalized * PairOffset
                    : Vector3.zero;
                var start = p + dir * NodeRadius + side;
                var fullEnd = q - dir * (NodeRadius + (edge.Directed ? HeadLength : 0f)) + side;
                var end = Vector3.Lerp(start, fullEnd, SmoothGrow(e.Grow));
                var rot = Quaternion.FromToRotation(Vector3.up, dir);
                var span = Vector3.Distance(start, end);

                if (e.Shafts.Count == 1)
                {
                    Place(e.Shafts[0], start, rot, span);
                    if (edge.Style == EdgeStyle.Path)
                    {
                        var sc = e.Shafts[0].localScale;
                        e.Shafts[0].localScale = new Vector3(PathThickness, sc.y, PathThickness);
                    }
                }
                else
                {
                    // 点線：等間隔に短い線を並べる
                    var piece = span / (e.Shafts.Count * 2f - 1f);
                    for (var i = 0; i < e.Shafts.Count; i++) Place(e.Shafts[i], start + dir * (piece * 2f * i), rot, piece);
                }
                if (e.Head != null)
                {
                    e.Head.localPosition = end;
                    e.Head.localRotation = rot;
                    e.Head.localScale = Vector3.one * Mathf.Clamp01(e.Grow * 3f); // 伸び始めに矢じりが急に出ないように
                }
                if (e.Text != null)
                {
                    // 重みは辺の中ほど、線から少し横にずらして置く（逆向きの辺が並ぶときはそれぞれの側へ）
                    var normal = Vector3.Cross(dir, Vector3.forward).normalized;
                    if (side == Vector3.zero && normal.y < 0f) normal = -normal; // 無向の線は上側に
                    var mid = (p + q) / 2f + side + normal * LabelOffset + Vector3.back * 0.05f;
                    e.Text.transform.localPosition = mid;
                    e.Text.transform.localScale = Vector3.one * Mathf.Clamp01(e.Grow * 1.5f);
                }
            }
        }

        private static float SmoothGrow(float t) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));

        private static void Place(Transform shaft, Vector3 start, Quaternion rot, float length)
        {
            shaft.localPosition = start;
            shaft.localRotation = rot;
            shaft.localScale = new Vector3(1f, Mathf.Max(length, 0.001f), 1f);
        }

        private static void EnsureMeshes()
        {
            if (shaftMesh != null) return;
            var b = new MeshBuilder();
            b.Prism(Vector3.zero, ShaftRadius, ShaftRadius, 1f, 6);
            shaftMesh = b.Build("GraphShaft");

            b = new MeshBuilder();
            b.Prism(Vector3.zero, HeadRadius, 0.002f, HeadLength, 8);
            headMesh = b.Build("GraphHead");

            b = new MeshBuilder();
            b.Sphere(Vector3.zero, NodeRadius, 5, 10);
            sphereMesh = b.Build("GraphNode");

            // 輪（xy 平面のドーナツ）。12 個の短い角柱をつなぐ
            b = new MeshBuilder();
            const int seg = 14;
            for (var i = 0; i < seg; i++)
            {
                var a0 = 2f * Mathf.PI * i / seg;
                var a1 = 2f * Mathf.PI * (i + 1) / seg;
                var p0 = new Vector3(Mathf.Cos(a0), Mathf.Sin(a0), 0f) * LoopRadius;
                var p1 = new Vector3(Mathf.Cos(a1), Mathf.Sin(a1), 0f) * LoopRadius;
                Tube(b, p0, p1, ShaftRadius);
            }
            loopMesh = b.Build("GraphLoop");
        }

        // 2点を結ぶ四角い管
        private static void Tube(MeshBuilder b, Vector3 p0, Vector3 p1, float r)
        {
            var dir = (p1 - p0).normalized;
            var u = Vector3.forward * r;
            var v = Vector3.Cross(dir, Vector3.forward).normalized * r;
            Vector3[] c0 = { p0 + u + v, p0 + u - v, p0 - u - v, p0 - u + v };
            Vector3[] c1 = { p1 + u + v, p1 + u - v, p1 - u - v, p1 - u + v };
            for (var i = 0; i < 4; i++)
            {
                var j = (i + 1) % 4;
                b.Quad(c0[i], c1[i], c1[j], c0[j]);
                b.Quad(c0[j], c1[j], c1[i], c0[i]); // 裏側も（向きを気にしなくてよいように）
            }
        }
    }
}
