using System.Collections.Generic;
using System.Linq;
using ILW.Algo.Core;
using ILW.Visualization.LowPoly;
using ILW.Visualization.Text;
using UnityEngine;

namespace ILW.Lab.Runtime
{
    /// <summary>
    /// 「文字列の装置」（探索研究室の KMP 法）：文字列 T と、その下にパターン P を文字の札で並べる。P は今当てている位置（ずれ）だけ右にずらす。
    /// 今比べている 2 文字は黄色、P のそろった部分は緑、今書いた文字・fail は橙色。見つけた位置は T の下に緑の帯。
    /// KMP 法の fail を作る間は、P の下に「P の先頭」をずらして並べ、P を P 自身と比べる様子を出す。
    /// 出すのはエンジンが状態から作った StringView と、今の処理（イベント）だけで、自分では計算しない。
    /// </summary>
    public sealed class StringDevice : MonoBehaviour
    {
        public const float BaseY = ArrayDevice.BaseY;
        public const float Width = ArrayDevice.Width;
        public const float Tile = 0.3f;

        /// <summary>状態の読み方（エンジンの View）。</summary>
        public System.Func<ArrayState, StringView> ViewOf { get; set; }

        private Transform frame;
        private Mesh box;
        private readonly Dictionary<string, BarRole> roles = new Dictionary<string, BarRole>();
        private readonly Dictionary<string, Vector3> positions = new Dictionary<string, Vector3>();

        /// <summary>札の役割（「T3」「P1」「Q0」（fail を作るときの P の先頭）・「F2」（fail の値）の名前で）。</summary>
        public BarRole RoleOf(string tile) => roles.TryGetValue(tile, out var r) ? r : BarRole.Normal;
        public bool HasTile(string tile) => positions.ContainsKey(tile);
        public Vector3 PositionOf(string tile) => positions[tile];
        public StringView LastView { get; private set; }
        /// <summary>下の行（見つかった位置など）。</summary>
        public string InfoText { get; private set; } = "";

        public static StringDevice Create(Transform stage)
        {
            var go = new GameObject("StringDevice");
            go.transform.SetParent(stage, false);
            go.transform.localPosition = new Vector3(0f, 0f, 0.5f);
            var d = go.AddComponent<StringDevice>();
            var x = new MeshBuilder();
            x.Box(Vector3.zero, Vector3.one);
            d.box = OwnedMeshes.Own(go, x.Build("LetterTile"));
            return d;
        }

        private static readonly Color LabelColor = new Color(0.75f, 0.80f, 0.88f);

        public void Show(Trace trace, int k)
        {
            if (frame != null) Destroy(frame.gameObject);
            frame = new GameObject("Frame").transform;
            frame.SetParent(transform, false);
            roles.Clear();
            positions.Clear();
            var view = ViewOf(trace.StateAt(k));
            LastView = view;
            var e = trace.EventAt(k);

            var x0 = -Width / 2f + 0.75f; // 左に行の名前
            float X(int i) => x0 + i * Tile;
            const float yT = BaseY + 2.75f, yP = BaseY + 1.85f, yQ = BaseY + 0.95f;
            var building = view.FailJ >= 0;

            // 今の処理の札：比べた 2 文字、書いた文字
            var compared = new HashSet<string>();
            var written = new HashSet<string>();
            if (e != null && e.Kind == EventKind.Compare)
            {
                if (e.LineId == "cmp" || e.LineId == "back") { compared.Add("T" + e.A); compared.Add("P" + e.B); }
                else if (e.LineId == "fback" || e.LineId == "fsame") { compared.Add("P" + e.A); compared.Add("Q" + e.B); }
            }
            if (e != null && e.Kind == EventKind.Assign)
            {
                if (e.Name == "t") written.Add("T" + e.A);
                else if (e.Name == "p") written.Add("P" + e.A);
                else if (e.Name == "fail") written.Add("F" + e.A);
            }

            // T（下に位置の番号。見つけた位置から P の長さの分に緑の帯）
            Label("T", "T", new Vector3(x0 - 0.5f, yT, 0f));
            for (var i = 0; i < view.Text.Length; i++)
            {
                var role = compared.Contains("T" + i) ? BarRole.Compared : written.Contains("T" + i) ? BarRole.Swapped
                    : view.Shift >= 0 && i >= view.Shift && i < view.Shift + view.J ? BarRole.Fixed : BarRole.Normal;
                Letter("T" + i, view.Text[i], new Vector3(X(i), yT, 0f), role);
                Fonts.CreateWorldText("TIndex" + i, i.ToString(), frame, new Vector3(X(i), yT - 0.27f, -0.2f), 0.016f, LabelColor);
            }
            if (view.Text.Length == 0) Label("TEmpty", "（T は空）", new Vector3(x0 + 0.4f, yT, 0f));
            foreach (var f in view.Found)
            {
                var band = Palette.CreateMeshObject("Found" + f, box, ArrayDevice.FixedColor, frame);
                band.transform.localPosition = new Vector3((X(f) + X(f + view.Pattern.Length - 1)) / 2f, yT - 0.4f, 0f);
                band.transform.localScale = new Vector3(view.Pattern.Length * Tile - 0.06f, 0.05f, 0.05f);
            }

            // P（今当てている位置だけずらす。まだ当てていなければ T の先頭にそろえる）
            var shift = building ? 0 : System.Math.Max(0, view.Shift);
            Label("P", "P", new Vector3(x0 - 0.5f, yP, 0f));
            for (var j = 0; j < view.Pattern.Length; j++)
            {
                var role = compared.Contains("P" + j) ? BarRole.Compared : written.Contains("P" + j) ? BarRole.Swapped
                    : !building && view.Shift >= 0 && j < view.J ? BarRole.Fixed
                    : building && j >= view.FailJ - view.FailK && j < view.FailJ ? BarRole.Fixed : BarRole.Normal; // fail を作る間は、そろっている接尾辞
                Letter("P" + j, view.Pattern[j], new Vector3(X(shift + j), yP, 0f), role);
            }
            if (view.Pattern.Length == 0) Label("PEmpty", "（P は空）", new Vector3(x0 + 0.4f, yP, 0f));

            // fail（P の下に値。作っている途中は書いた所だけ）
            if (view.Fail != null)
            {
                Label("F", "fail", new Vector3(x0 - 0.5f, yP - 0.36f, 0f));
                for (var j = 0; j < view.Fail.Count; j++)
                {
                    var c = written.Contains("F" + j) ? ArrayDevice.SwappedColor : new Color(0.92f, 0.94f, 1f);
                    roles["F" + j] = written.Contains("F" + j) ? BarRole.Swapped : BarRole.Normal;
                    positions["F" + j] = new Vector3(X(shift + j), yP - 0.36f, 0f);
                    Fonts.CreateWorldText("Fail" + j, view.Fail[j].ToString(), frame, new Vector3(X(shift + j), yP - 0.36f, -0.2f), 0.022f, c);
                }
            }

            // fail を作る間：P の先頭を、j の位置に P[k] が来るようにずらして並べる（P を P 自身と比べる）
            if (building)
            {
                var qs = view.FailJ - view.FailK;
                Label("Q", "先頭", new Vector3(x0 - 0.5f, yQ, 0f));
                for (var j = 0; j + qs < view.Pattern.Length && j <= view.FailK; j++)
                {
                    var role = compared.Contains("Q" + j) ? BarRole.Compared : j < view.FailK ? BarRole.Fixed : BarRole.Normal;
                    Letter("Q" + j, view.Pattern[j], new Vector3(X(qs + j), yQ, 0f), role);
                }
            }

            InfoText = "見つかった位置：" + (view.Found.Count == 0 ? "まだ無い" : string.Join(", ", view.Found)) +
                       (building ? "　fail[" + view.FailJ + "] を求めている：P[" + view.FailJ + "] と、下の P の先頭の P[" + view.FailK + "] を比べる"
                        : view.Shift >= 0 ? "　P のずれ " + view.Shift + "（T の位置 = ずれ + j）" : "");
            var lines = InfoText.Split(new[] { "　" }, 2, System.StringSplitOptions.None);
            for (var l = 0; l < lines.Length; l++)
                Fonts.CreateWorldText("Info" + l, lines[l], frame, new Vector3(0f, BaseY + 0.42f - l * 0.26f, -0.2f), 0.021f, new Color(0.92f, 0.94f, 1f));
        }

        private void Label(string name, string text, Vector3 p) =>
            Fonts.CreateWorldText("Row" + name, text, frame, p + new Vector3(0f, 0f, -0.2f), 0.019f, LabelColor);

        private void Letter(string name, char c, Vector3 p, BarRole role)
        {
            roles[name] = role;
            positions[name] = p;
            var color = role == BarRole.Compared ? ArrayDevice.ComparedColor : role == BarRole.Swapped ? ArrayDevice.SwappedColor
                : role == BarRole.Fixed ? ArrayDevice.FixedColor : ArrayDevice.NormalColor;
            var go = Palette.CreateMeshObject("Tile" + name, box, color, frame, role == BarRole.Compared ? 0.35f : 0f);
            go.transform.localPosition = p + (role == BarRole.Compared ? new Vector3(0f, 0.05f, -0.06f) : Vector3.zero);
            go.transform.localScale = new Vector3(Tile - 0.04f, Tile - 0.04f, 0.1f);
            Fonts.CreateWorldText("Char" + name, c.ToString(), frame, go.transform.localPosition + new Vector3(0f, 0f, -0.07f), 0.03f, new Color(0.08f, 0.08f, 0.1f));
        }
    }
}
