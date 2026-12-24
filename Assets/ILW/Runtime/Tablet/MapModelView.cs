using System;
using System.Collections.Generic;
using ILW.Campus;
using ILW.LearningUI;
using ILW.Learning.Core;
using ILW.Visualization.LowPoly;
using ILW.WorldMap;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ILW.Tablet
{
    /// <summary>
    /// 1 つの階の小さな 3D の模型を、専用のカメラで写して画面に出す。押した点がどの場所かを計算で求める
    /// （当たり判定は置かないので、歩く世界の物理に影響しない）。模型は世界のずっと下に置く（普通のカメラには写らない）。
    /// </summary>
    public sealed class MapModelView : MonoBehaviour, IPointerClickHandler, IPointerMoveHandler, IPointerExitHandler
    {
        public static readonly Vector3 Origin = new Vector3(0f, -600f, 0f);
        /// <summary>見下ろす角度（度。90 で真上）。</summary>
        public const float Pitch = 58f;
        public const float SlabTop = 0.3f, WallHeight = 1.3f;
        private const float Margin = 1.05f;

        private RawImage image;
        private RectTransform labels;
        private UnityEngine.Camera cam;
        private RenderTexture texture;
        private Transform root, marker;
        private MapFloor floor;
        private readonly Dictionary<MapPlace, MeshRenderer> slabs = new Dictionary<MapPlace, MeshRenderer>();
        private readonly Dictionary<MapPlace, Text> texts = new Dictionary<MapPlace, Text>();
        private MapPlace hovered, selected;
        private Vector2Int size;

        /// <summary>場所が左クリック（タップ）された。</summary>
        public event Action<MapPlace> Clicked;

        public MapFloor Floor => floor;
        public MapPlace Hovered => hovered;
        public UnityEngine.Camera ModelCamera => cam;
        public bool MarkerVisible => marker != null && marker.gameObject.activeSelf;

        public static MapModelView Create(RectTransform parent)
        {
            var rt = UiKit.CreateRect("MapModel", parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var v = rt.gameObject.AddComponent<MapModelView>();
            v.image = rt.gameObject.AddComponent<RawImage>();
            v.labels = UiKit.CreateRect("Labels", rt, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            return v;
        }

        /// <summary>階の模型を作り直す。here があれば、そこに現在地の印を出す（yaw：向き、度）。</summary>
        public void Show(MapFloor f, Vec2? here, float yaw)
        {
            Clear();
            floor = f ?? throw new ArgumentNullException(nameof(f));
            root = new GameObject("MapModelRoot").transform;
            root.position = Origin;
            foreach (var p in f.Places) BuildPlace(p);
            if (here.HasValue) BuildMarker(here.Value, yaw);

            var go = new GameObject("MapCamera");
            go.transform.SetParent(root, false);
            cam = go.AddComponent<UnityEngine.Camera>();
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.07f, 0.10f, 0.15f);
            cam.nearClipPlane = 1f;
            cam.farClipPlane = 250f;
            cam.depth = -10f;
            cam.enabled = false; // 写すのは変わったときだけ（Render）
            Fit(true);
        }

        private static Color ColorOf(MapPlace p)
        {
            if (p.Preparing) return new Color(0.38f, 0.41f, 0.46f);
            switch (p.Kind)
            {
                case MapPlaceKind.Hall: return new Color(0.60f, 0.66f, 0.74f);
                case MapPlaceKind.Elevator: return new Color(0.80f, 0.72f, 0.42f);
            }
            Color c;
            switch (p.Subject)
            {
                case Subject.Mathematics: c = Palette.Mathematics; break;
                case Subject.Physics: c = Palette.Physics; break;
                case Subject.Information: c = Palette.Information; break;
                case Subject.Engineering: c = Palette.Engineering; break;
                default: c = Palette.Floor; break;
            }
            // 上に白い字を載せるので暗めにする。廊下は部屋より灰色に寄せる
            return Color.Lerp(c, new Color(0.25f, 0.28f, 0.33f), p.Kind == MapPlaceKind.Corridor ? 0.72f : 0.45f);
        }

        private void BuildPlace(MapPlace p)
        {
            const float gap = 0.1f;
            var a = p.Area;
            var c = a.Center;
            var slab = new MeshBuilder();
            slab.Box(new Vector3(c.X, SlabTop / 2f, c.Z), new Vector3(a.Width - gap, SlabTop, a.Depth - gap));
            slabs[p] = Palette.CreateMeshObject("Slab_" + p.Id, slab.Build("MapSlab"), ColorOf(p), root).GetComponent<MeshRenderer>();
            // 低い壁（中が見えるように、奥と左右だけ高く、手前は低くする）
            const float t = 0.25f;
            var y = SlabTop;
            var walls = new MeshBuilder();
            walls.Box(new Vector3(c.X, y + WallHeight / 2f, a.MaxZ - t / 2f), new Vector3(a.Width - gap, WallHeight, t));
            walls.Box(new Vector3(a.MinX + t / 2f, y + WallHeight / 2f, c.Z), new Vector3(t, WallHeight, a.Depth - gap));
            walls.Box(new Vector3(a.MaxX - t / 2f, y + WallHeight / 2f, c.Z), new Vector3(t, WallHeight, a.Depth - gap));
            walls.Box(new Vector3(c.X, y + 0.15f, a.MinZ + t / 2f), new Vector3(a.Width - gap, 0.3f, t));
            Palette.CreateMeshObject("Walls", walls.Build("MapWalls"), Palette.Wall, root);
            if (p.Door.HasValue)
            {
                var door = new MeshBuilder();
                door.Box(new Vector3(p.Door.Value.X, y + 0.8f, p.Door.Value.Z), new Vector3(1.6f, 1.7f, 1.6f) * 0.55f);
                Palette.CreateMeshObject("Door", door.Build("MapDoor"), PropColor, root, 0.4f);
            }
            var text = UiKit.CreateText("Label_" + p.Id, labels, LabelOf(p.Name) + (p.Preparing ? "\n<color=#FFC759>準備中</color>" : ""), UiKit.Pick(22, 20), Color.white, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
            text.verticalOverflow = VerticalWrapMode.Overflow;
            var o = text.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(0f, 0f, 0f, 0.85f);
            texts[p] = text;
        }

        /// <summary>小さい画面では、隣の名前と重ならないように「研究室」を省く（確認の文では省かない）。</summary>
        private static string LabelOf(string name)
        {
            const string suffix = "研究室";
            return UiKit.SmallScreen && name.Length > suffix.Length && name.EndsWith(suffix, StringComparison.Ordinal) ? name.Substring(0, name.Length - suffix.Length) : name;
        }

        private static readonly Color PropColor = new Color(0.95f, 0.85f, 0.55f);

        private void BuildMarker(Vec2 here, float yaw)
        {
            marker = new GameObject("Here").transform;
            marker.SetParent(root, false);
            marker.localPosition = new Vector3(here.X, SlabTop, here.Z);
            marker.localRotation = Quaternion.Euler(0f, yaw, 0f);
            var red = new Color(1f, 0.25f, 0.25f);
            var pin = new MeshBuilder();
            pin.Gem(new Vector3(0f, 2.4f, 0f), 0.8f, 2.6f);
            Palette.CreateMeshObject("Pin", pin.Build("MapPin"), red, marker, 0.8f);
            var arrow = new MeshBuilder();
            // 足元の、向いている方を指す三角
            arrow.Triangle(new Vector3(-0.8f, 0.12f, 0.4f), new Vector3(0f, 0.12f, 2.2f), new Vector3(0.8f, 0.12f, 0.4f));
            Palette.CreateMeshObject("Arrow", arrow.Build("MapArrow"), red, marker, 0.8f);
        }

        /// <summary>画面の欄の大きさに合わせて写す画像を作り、階の全体が入るようにカメラを置く。</summary>
        private void Fit(bool force)
        {
            if (floor == null || cam == null) return;
            var canvas = image.canvas;
            var rect = image.rectTransform.rect;
            var k = canvas != null ? canvas.scaleFactor : 1f;
            var next = new Vector2Int(Mathf.Clamp(Mathf.RoundToInt(rect.width * k), 64, 2048), Mathf.Clamp(Mathf.RoundToInt(rect.height * k), 64, 2048));
            if (!force && next == size && texture != null) return;
            size = next;
            ReleaseTexture();
            texture = new RenderTexture(size.x, size.y, 24) { name = "MapModel", antiAliasing = 4 };
            image.texture = texture;
            cam.targetTexture = texture;
            var b = floor.Bounds;
            var sin = Mathf.Sin(Pitch * Mathf.Deg2Rad);
            var cos = Mathf.Cos(Pitch * Mathf.Deg2Rad);
            var aspect = (float)size.x / size.y;
            var height = b.Depth * sin + (SlabTop + WallHeight + 2.5f) * cos;
            cam.orthographicSize = Mathf.Max(height, b.Width / aspect) / 2f * Margin;
            cam.transform.localRotation = Quaternion.Euler(Pitch, 0f, 0f);
            cam.transform.localPosition = new Vector3(b.Center.X, 1.5f, b.Center.Z) - cam.transform.localRotation * Vector3.forward * 100f;
            PlaceLabels();
            Render();
        }

        private void PlaceLabels()
        {
            var r = labels.rect;
            // 1 m が画面の何単位になるか
            var perMeter = r.height / (2f * cam.orthographicSize);
            foreach (var pair in texts)
            {
                var a = pair.Key.Area;
                var v = ViewportOf(a.Center);
                var rt = pair.Value.rectTransform;
                rt.anchorMin = rt.anchorMax = v;
                // 狭い場所（廊下・エレベーター）でも名前が 1〜2 行で読める幅にする
                rt.sizeDelta = new Vector2(Mathf.Max(a.Width * perMeter - 10f, pair.Value.fontSize * (pair.Key.Kind == MapPlaceKind.Elevator ? 6.3f : 3.4f)), pair.Value.fontSize * 6f);
                rt.anchoredPosition = Vector2.zero;
            }
        }

        /// <summary>地図の点が、欄のどこ（0〜1）に写るか。</summary>
        public Vector2 ViewportOf(Vec2 p) => cam.WorldToViewportPoint(Origin + new Vector3(p.X, SlabTop, p.Z));

        /// <summary>欄の点（0〜1）にある場所（無ければ null）。</summary>
        public MapPlace PlaceAt(Vector2 viewport)
        {
            if (floor == null || cam == null || viewport.x < 0f || viewport.x > 1f || viewport.y < 0f || viewport.y > 1f) return null;
            var ray = cam.ViewportPointToRay(viewport);
            var t = (Origin.y + SlabTop - ray.origin.y) / ray.direction.y;
            var hit = ray.origin + ray.direction * t - Origin;
            return floor.PlaceAt(new Vec2(hit.x, hit.z));
        }

        private bool ToViewport(PointerEventData e, out Vector2 v)
        {
            v = default;
            var rt = image.rectTransform;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, e.position, e.pressEventCamera, out var local)) return false;
            v = Rect.PointToNormalized(rt.rect, local);
            return true;
        }

        public void OnPointerClick(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left || !ToViewport(e, out var v)) return;
            var p = PlaceAt(v);
            if (p != null) Clicked?.Invoke(p);
        }

        public void OnPointerMove(PointerEventData e) => SetHovered(ToViewport(e, out var v) ? PlaceAt(v) : null);
        public void OnPointerExit(PointerEventData e) => SetHovered(null);

        private void SetHovered(MapPlace p)
        {
            if (hovered == p) return;
            hovered = p;
            Paint();
        }

        /// <summary>選んでいる場所を明るくする（null で戻す）。</summary>
        public void SetSelected(MapPlace p)
        {
            if (selected == p) return;
            selected = p;
            Paint();
        }

        private void Paint()
        {
            foreach (var s in slabs)
            {
                var on = s.Key == selected || s.Key == hovered;
                s.Value.sharedMaterial = on ? Palette.Get(UiKit.ButtonSelectedColor, 0.35f) : Palette.Get(ColorOf(s.Key));
            }
            Render();
        }

        private void Render()
        {
            if (cam != null && texture != null) cam.Render();
        }

        private void LateUpdate()
        {
            Fit(false);
            // 画像の中身が失われたとき（全画面の切り替えなど）は作り直す
            if (texture != null && !texture.IsCreated()) Fit(true);
        }

        private void ReleaseTexture()
        {
            if (texture == null) return;
            if (cam != null) cam.targetTexture = null;
            image.texture = null;
            texture.Release();
            Destroy(texture);
            texture = null;
        }

        /// <summary>模型・カメラ・画像を片付ける。</summary>
        public void Clear()
        {
            ReleaseTexture();
            if (root != null)
            {
                foreach (var f in root.GetComponentsInChildren<MeshFilter>(true)) Destroy(f.sharedMesh);
                // Destroy はフレームの終わりまで効かない。同じフレームで次の模型を写すので、先に隠す（隠さないと前の階が重なって写る）
                root.gameObject.SetActive(false);
                Destroy(root.gameObject);
            }
            foreach (var t in texts.Values) if (t != null) { t.gameObject.SetActive(false); Destroy(t.gameObject); }
            root = marker = null;
            cam = null;
            floor = null;
            hovered = selected = null;
            slabs.Clear();
            texts.Clear();
        }

        private void OnDestroy() => Clear();
    }
}
