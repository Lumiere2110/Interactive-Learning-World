using System.Collections.Generic;
using ILW.Visualization.LowPoly;
using ILW.Visualization.Text;
using TMPro;
using UnityEngine;

namespace ILW.DiagramBoard
{
    /// <summary>
    /// 部屋の黒板に平らな図（表・木・矢印の図・円）を描く部品。計算はしない。
    /// 座標は黒板の中心が原点、x は右、y は上（m）。描ける範囲は <see cref="HalfWidth"/>・<see cref="HalfHeight"/>。
    /// 重なりは層（Layer）で決める：線 → 塗り → 文字の順に手前。
    /// </summary>
    public sealed class DiagramStage : MonoBehaviour
    {
        public const float HalfWidth = 2.75f, HalfHeight = 2.05f;
        /// <summary>黒板の面（z = 1.16）のすぐ手前。</summary>
        private const float Face = 1.13f, Layer = 0.012f;

        public static readonly Color Ink = new Color(0.93f, 0.95f, 0.98f), Faint = new Color(0.62f, 0.70f, 0.80f), Cell = new Color(0.15f, 0.20f, 0.28f),
            On = new Color(0.22f, 0.45f, 0.82f), Orange = new Color(0.90f, 0.42f, 0.16f), Sky = new Color(0.25f, 0.68f, 0.90f), Good = new Color(0.12f, 0.60f, 0.38f),
            Bad = new Color(0.86f, 0.24f, 0.22f), Mark = new Color(1f, 0.80f, 0.25f);

        private readonly List<GameObject> parts = new List<GameObject>();
        private readonly List<Mesh> meshes = new List<Mesh>();
        private readonly Dictionary<string, GameObject> named = new Dictionary<string, GameObject>();
        private readonly Dictionary<string, Color> colors = new Dictionary<string, Color>();

        public int PartCount => parts.Count;
        public IEnumerable<string> Names => named.Keys;
        public bool Has(string name) => named.ContainsKey(name);
        /// <summary>部品の色（テスト用）。</summary>
        public Color ColorOf(string name) => colors[name];
        public string TextOf(string name) => named.TryGetValue(name, out var g) && g.TryGetComponent<TextMeshPro>(out var t) ? t.text : null;
        /// <summary>図全体が収まっている範囲（文字も含む。黒板からはみ出していないかを調べる）。</summary>
        public Rect Extent()
        {
            Vector2 min = Vector2.one * float.MaxValue, max = -min;
            foreach (var p in parts)
            {
                Bounds b;
                if (p.TryGetComponent<TextMeshPro>(out var t))
                {
                    if (t.text.Length == 0) continue;
                    t.ForceMeshUpdate();
                    b = t.textBounds;
                    b.center += p.transform.localPosition;
                }
                else b = p.GetComponent<MeshFilter>().sharedMesh.bounds;
                min = Vector2.Min(min, b.min); max = Vector2.Max(max, b.max);
            }
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        public static DiagramStage Create(Transform stage, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(stage, false);
            return go.AddComponent<DiagramStage>();
        }

        public void Clear()
        {
            // 同じ名前の図をすぐ描き直すので、消えるまでの 1 フレームも見えないようにする
            foreach (var p in parts) if (p != null) { p.SetActive(false); Destroy(p); }
            parts.Clear();
            foreach (var m in meshes) if (m != null) Destroy(m);
            meshes.Clear();
            named.Clear();
            colors.Clear();
        }

        private void OnDestroy() => Clear();

        private static Vector3 At(Vector2 p, float layer) => new Vector3(p.x, p.y, Face - layer * Layer);

        private void Add(string name, MeshBuilder b, Color color)
        {
            var mesh = b.Build(name);
            var go = Palette.CreateMeshObject(name, mesh, color, transform, 0.55f);
            var r = go.GetComponent<MeshRenderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            meshes.Add(mesh);
            Register(name, go, color);
        }

        private void Register(string name, GameObject go, Color color)
        {
            parts.Add(go);
            named[name] = go;
            colors[name] = color;
        }

        /// <summary>塗った四角（中心と大きさ）。layer は前後（線は 1。大きいほど手前）。</summary>
        public void Box(string name, Vector2 center, Vector2 size, Color color, float layer = 2f)
        {
            var h = size / 2f;
            var b = new MeshBuilder();
            b.Quad(At(center + new Vector2(-h.x, -h.y), layer), At(center + new Vector2(-h.x, h.y), layer), At(center + new Vector2(h.x, h.y), layer), At(center + new Vector2(h.x, -h.y), layer));
            Add(name, b, color);
        }

        /// <summary>四角の枠。</summary>
        public void Frame(string name, Vector2 center, Vector2 size, Color color, float width = 0.03f)
        {
            var h = size / 2f;
            var c = new[] { center + new Vector2(-h.x, -h.y), center + new Vector2(-h.x, h.y), center + new Vector2(h.x, h.y), center + new Vector2(h.x, -h.y) };
            var b = new MeshBuilder();
            for (var i = 0; i < 4; i++) Segment(b, c[i], c[(i + 1) % 4], width, 3, width / 2f);
            Add(name, b, color);
        }

        private static void Segment(MeshBuilder b, Vector2 from, Vector2 to, float width, int layer, float extend = 0f)
        {
            var d = to - from;
            if (d.sqrMagnitude < 1e-10f) return;
            d.Normalize();
            from -= d * extend; to += d * extend;
            var n = new Vector2(-d.y, d.x) * (width / 2f);
            b.Quad(At(from + n, layer), At(to + n, layer), At(to - n, layer), At(from - n, layer));
        }

        public void Line(string name, Vector2 from, Vector2 to, Color color, float width = 0.02f, int layer = 1)
        {
            var b = new MeshBuilder();
            Segment(b, from, to, width, layer);
            if (b.VertexCount > 0) Add(name, b, color);
        }

        /// <summary>矢印。endGap は、先を手前で止める長さ（丸の半径など）。</summary>
        public void Arrow(string name, Vector2 from, Vector2 to, Color color, float width = 0.03f, float startGap = 0f, float endGap = 0f)
        {
            var d = to - from;
            var length = d.magnitude - startGap - endGap;
            if (length <= 0.01f) return;
            d.Normalize();
            from += d * startGap; to -= d * endGap;
            var head = Mathf.Min(width * 5f, length * 0.6f);
            var n = new Vector2(-d.y, d.x) * (head * 0.45f);
            var b = new MeshBuilder();
            Segment(b, from, to - d * head, width, 1);
            b.Triangle(At(to - d * head + n, 1), At(to, 1), At(to - d * head - n, 1));
            Add(name, b, color);
        }

        /// <summary>折れ線（曲線は細かい点で渡す）。head なら最後の点に矢じりを付ける。</summary>
        public void Path(string name, IReadOnlyList<Vector2> points, Color color, float width = 0.03f, bool head = true)
        {
            var b = new MeshBuilder();
            var last = points.Count - 1;
            for (var i = 0; i < last; i++) Segment(b, points[i], points[i + 1], width, 1, width * 0.25f);
            if (head && last > 0)
            {
                // 矢じりの向きは、先の少し手前から先までで決める（最後の 1 区間だけだと、短い区間で向きがぶれる）
                var tip = points[last];
                var k = last;
                while (k > 0 && (points[k] - tip).magnitude < width * 5f) k--;
                var d = (tip - points[k]).normalized;
                var n = new Vector2(-d.y, d.x) * (width * 2.4f);
                var back = tip - d * (width * 5f);
                b.Triangle(At(back + n, 2), At(tip, 2), At(back - n, 2));
            }
            if (b.VertexCount > 0) Add(name, b, color);
        }

        /// <summary>塗った丸。</summary>
        public void Disc(string name, Vector2 center, float radius, Color color, int layer = 2)
        {
            const int n = 32;
            var b = new MeshBuilder();
            Vector2 P(int i) => center + new Vector2(Mathf.Cos(-2f * Mathf.PI * i / n), Mathf.Sin(-2f * Mathf.PI * i / n)) * radius;
            for (var i = 0; i < n; i++) b.Triangle(At(center, layer), At(P(i), layer), At(P(i + 1), layer));
            Add(name, b, color);
        }

        /// <summary>輪。</summary>
        public void Ring(string name, Vector2 center, float radius, Color color, float width = 0.025f, int layer = 1)
        {
            const int n = 64;
            var b = new MeshBuilder();
            Vector2 P(int i, float r) => center + new Vector2(Mathf.Cos(-2f * Mathf.PI * i / n), Mathf.Sin(-2f * Mathf.PI * i / n)) * r;
            float a = radius - width / 2f, c = radius + width / 2f;
            for (var i = 0; i < n; i++) b.Quad(At(P(i, a), layer), At(P(i, c), layer), At(P(i + 1, c), layer), At(P(i + 1, a), layer));
            Add(name, b, color);
        }

        /// <summary>文字。height は字の大きさ（m）。maxWidth より長ければ縮める。</summary>
        public void Text(string name, string text, Vector2 at, float height, Color? color = null, TextAlignmentOptions align = TextAlignmentOptions.Center, float maxWidth = 0f)
        {
            var t = Fonts.CreateWorldText(name, text, transform, At(at, 4), height / 6.4f, color ?? Ink, align);
            if (align == TextAlignmentOptions.Left) t.rectTransform.pivot = new Vector2(0f, 0.5f);
            if (align == TextAlignmentOptions.Right) t.rectTransform.pivot = new Vector2(1f, 0.5f);
            t.transform.localPosition = At(at, 4);
            if (maxWidth > 0f)
            {
                var w = t.GetPreferredValues(text).x;
                if (w > maxWidth) t.fontSize *= maxWidth / w;
            }
            Register(name, t.gameObject, color ?? Ink);
        }
    }
}
