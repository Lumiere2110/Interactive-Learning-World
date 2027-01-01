using System.Collections.Generic;
using ILW.Algo.Core;
using ILW.Visualization.LowPoly;
using ILW.Visualization.Text;
using UnityEngine;

namespace ILW.Lab.Runtime
{
    /// <summary>
    /// 「表の装置」（最適化研究室）：マスを並べた表で、硬貨の列・予定の帯（横が時刻）・動的計画法の表・N クイーンの盤を出す。
    /// マスの色は役割（今調べている＝黄色・少し浮く、今書いた＝橙色、選んだ・置いた＝緑、今の候補＝紫、使えない＝暗い、まだ空＝暗い台）。
    /// 出すのはエンジンが状態と今の処理から作った GridView だけで、自分では計算しない。
    /// </summary>
    public sealed class GridDevice : MonoBehaviour
    {
        public const float BaseY = ArrayDevice.BaseY;
        public const float Width = ArrayDevice.Width;
        private const float Top = BaseY + 3.05f;
        private const float LineGap = 0.25f;

        /// <summary>表の作り方（エンジンの View）。</summary>
        public System.Func<ArrayState, AlgoEvent, GridView> ViewOf { get; set; }

        private Transform frame;
        private Mesh box;
        private readonly Dictionary<string, Vector3> positions = new Dictionary<string, Vector3>();

        public GridView LastView { get; private set; }
        /// <summary>マスの大きさ（表が大きいほど小さい）。</summary>
        public float CellSize { get; private set; }
        public bool HasCell(int r, int c) => positions.ContainsKey(r + "_" + c);
        public Vector3 PositionOf(int r, int c) => positions[r + "_" + c];
        public GridRole RoleOf(int r, int c) => LastView.Roles[r, c];
        public string TextOf(int r, int c) => LastView.Cells[r, c];

        public static GridDevice Create(Transform stage)
        {
            var go = new GameObject("GridDevice");
            go.transform.SetParent(stage, false);
            go.transform.localPosition = new Vector3(0f, 0f, 0.5f);
            var d = go.AddComponent<GridDevice>();
            var x = new MeshBuilder();
            x.Box(Vector3.zero, Vector3.one);
            d.box = OwnedMeshes.Own(go, x.Build("GridCell"));
            return d;
        }

        private static readonly Color LabelColor = new Color(0.75f, 0.80f, 0.88f);
        private static readonly Color InfoColor = new Color(0.92f, 0.94f, 1f);
        private static readonly Color EmptyColor = new Color(0.22f, 0.24f, 0.29f);
        private static readonly Color DimColor = new Color(0.42f, 0.45f, 0.52f);

        public static Color ColorOf(GridRole role)
        {
            switch (role)
            {
                case GridRole.Compared: return ArrayDevice.ComparedColor;
                case GridRole.Written: return ArrayDevice.SwappedColor;
                case GridRole.Chosen: return ArrayDevice.FixedColor;
                case GridRole.Pointed: return ArrayDevice.PointedColor;
                case GridRole.Dim: return DimColor;
                case GridRole.Empty: return EmptyColor;
                default: return ArrayDevice.NormalColor;
            }
        }

        public void Show(Trace trace, int k)
        {
            if (frame != null) Destroy(frame.gameObject);
            frame = new GameObject("Frame").transform;
            frame.SetParent(transform, false);
            positions.Clear();
            var view = ViewOf(trace.StateAt(k), trace.EventAt(k));
            LastView = view;

            // 行の名前の幅（いちばん長い名前に合わせる）と、表に使える広さ
            var longest = 0;
            foreach (var l in view.RowLabels) longest = Mathf.Max(longest, l.Length);
            var labelW = longest == 0 ? 0.1f : Mathf.Clamp(longest * 0.13f + 0.15f, 0.5f, 1.8f);
            var hasColLabels = false;
            foreach (var l in view.ColLabels) hasColLabels |= l.Length > 0;
            var linesH = view.Lines.Count * LineGap;
            var availW = Width - labelW - 0.15f;
            var availH = Top - (BaseY + 0.15f) - linesH - (hasColLabels ? 0.24f : 0f) - 0.12f;
            var cell = Mathf.Min(0.55f, availW / view.Cols, availH / view.Rows);
            CellSize = cell;
            var gridW = cell * view.Cols;
            var x0 = -Width / 2f + labelW + (availW - gridW) / 2f + cell / 2f; // 表を残りの幅の真ん中に
            var yTop = Top - (hasColLabels ? 0.24f : 0f) - cell / 2f;
            float X(int c) => x0 + c * cell;
            float Y(int r) => yTop - r * cell;
            var textSize = Mathf.Min(0.028f, cell * (view.BigText ? 0.12f : 0.085f));

            for (var c = 0; c < view.Cols; c++)
                if (view.ColLabels[c].Length > 0)
                    Fonts.CreateWorldText("Col" + c, view.ColLabels[c], frame, new Vector3(X(c), Top - 0.1f, -0.2f), Mathf.Min(0.018f, cell * 0.075f), LabelColor);
            for (var r = 0; r < view.Rows; r++)
            {
                if (view.RowLabels[r].Length > 0)
                    Fonts.CreateWorldText("RowLabel" + r, view.RowLabels[r], frame, new Vector3(x0 - cell / 2f - labelW / 2f, Y(r), -0.2f), Mathf.Min(0.018f, cell * 0.09f), LabelColor);
                for (var c = 0; c < view.Cols; c++)
                {
                    var role = view.Roles[r, c];
                    var p = new Vector3(X(c), Y(r), 0f);
                    positions[r + "_" + c] = p;
                    var lift = role == GridRole.Compared ? new Vector3(0f, 0f, -0.08f) : Vector3.zero;
                    var go = Palette.CreateMeshObject("Cell" + r + "_" + c, box, ColorOf(role), frame, role == GridRole.Compared ? 0.35f : 0f);
                    go.transform.localPosition = p + lift;
                    go.transform.localScale = new Vector3(cell - Mathf.Min(0.04f, cell * 0.12f), cell - Mathf.Min(0.04f, cell * 0.12f), role == GridRole.Empty ? 0.04f : 0.1f);
                    var text = view.Cells[r, c];
                    if (text.Length == 0) continue;
                    var dark = role == GridRole.Empty || role == GridRole.Dim;
                    Fonts.CreateWorldText("Text" + r + "_" + c, text, frame, p + lift + new Vector3(0f, 0f, -0.07f), text.Length > 3 ? textSize * 0.75f : textSize,
                        dark ? InfoColor : new Color(0.08f, 0.08f, 0.1f));
                }
            }

            var yLine = Y(view.Rows - 1) - cell / 2f - 0.22f;
            for (var l = 0; l < view.Lines.Count; l++)
                Fonts.CreateWorldText("Info" + l, view.Lines[l], frame, new Vector3(0f, yLine - l * LineGap, -0.2f), 0.02f, InfoColor);
        }
    }
}
