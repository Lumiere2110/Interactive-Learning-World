using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using ILW.Assessment;
using ILW.Study;
using ILW.Visualization.Audio;
using UnityEngine;
using UnityEngine.UI;

namespace ILW.LearningUI
{
    /// <summary>練習問題の画面で教材ごとに違う所（共通部品 <see cref="ExercisePanel"/> が呼ぶ）。</summary>
    public sealed class ExerciseHooks
    {
        /// <summary>解答の表の頂点・要素の名前（必須）。</summary>
        public Func<IExercise, IReadOnlyList<string>> MatrixLabels;
        /// <summary>表のマスを塗る（必須）。marks は解答の表（Matrix の問題）または最初の表。</summary>
        public Action<IExercise, bool[,], Button, int, int> PaintCell;
        /// <summary>3D の図を描く（必須）。marks は Matrix の問題の解答（それ以外は null）。</summary>
        public Action<IExercise, bool[,]> Draw;
        /// <summary>図の見方の一言。</summary>
        public Func<IExercise, string> Legend = _ => "";
        /// <summary>表の見出し。</summary>
        public Func<IExercise, string> MatrixHeading = e => e.Format == AnswerFormat.Matrix ? "解答" : "問題";
        /// <summary>表の左上の文字。</summary>
        public Func<IExercise, string> MatrixCorner = _ => "";
        /// <summary>押せるマスか（例：自分自身への辺は置けない）。Matrix 以外の問題では表は押せない。</summary>
        public Func<IExercise, int, int, bool> CellEnabled = (e, a, b) => true;
        /// <summary>マスを押したときの解答の変え方（例：無向グラフなら反対側のマスも）。</summary>
        public Action<IExercise, bool[,], int, int> Toggle = (e, m, a, b) => m[a, b] = !m[a, b];
        /// <summary>数で答える問題の「数で答えられない」ボタンの文字。</summary>
        public string NoNumberLabel = "答えが無い";
        /// <summary>「数で答えられない」ボタンを出すか（答えがいつも数の教材では出さない）。</summary>
        public bool ShowNoNumber = true;
        /// <summary>答え合わせの結果を見せる演出（例：図を跳ねさせる・揺らす）。</summary>
        public Action<GradeResult> Graded = _ => { };
    }

    /// <summary>
    /// 練習問題の画面（共通部品）。問題の種類・成績・問題文・答える部品（選択肢／1つ選ぶ／数／表）・答え合わせ・結果を持つ。
    /// 採点は問題（教材）が行い、ここは答えを集めて渡し、結果を表示するだけ。成績に数えるのは1問につき最初の答え合わせだけ。
    /// ボタンの名前：ExKind_種類・ExChoice_選択肢・ExNumMinus10／ExNumMinus／ExNumPlus／ExNumPlus10／ExNoNumber・ExCell_a_b・ExCheck・ExRetry・ExNext。
    /// </summary>
    public sealed class ExercisePanel
    {
        private static readonly Color CorrectColor = new Color(0.49f, 0.89f, 0.55f);
        private static readonly Color WrongColor = new Color(1f, 0.42f, 0.37f);
        public const int MaxNumber = 99;
        private const int ChoiceFont = 20;
        /// <summary>選択肢の文字はこれより小さくしない（入らなければ並べ方を変える）。</summary>
        public const int ChoiceMinFont = 16;

        private readonly LessonViewContext context;
        private readonly IAssessable assessable;
        private readonly ExerciseHooks hooks;
        private readonly Dictionary<string, Button> kindButtons = new Dictionary<string, Button>();
        private readonly Dictionary<string, Button> choiceButtons = new Dictionary<string, Button>();
        private readonly HashSet<string> selected = new HashSet<string>(StringComparer.Ordinal);
        private Text score, prompt, legend, feedback, matrixHeading, numberText, hintText;
        private Button hintButton;
        private GridLayoutGroup choiceGrid, matrixGrid;
        private RectTransform numberRow;
        private Button noNumber;
        private Button[,] cells;
        private bool[,] marks;
        private bool recorded;
        private int seedCounter;

        public ExercisePanel(LessonViewContext context, IAssessable assessable, ExerciseHooks hooks)
        {
            this.context = context ?? throw new ArgumentNullException(nameof(context));
            this.assessable = assessable ?? throw new ArgumentNullException(nameof(assessable));
            this.hooks = hooks ?? throw new ArgumentNullException(nameof(hooks));
            if (hooks.MatrixLabels == null || hooks.PaintCell == null || hooks.Draw == null)
                throw new ArgumentException("MatrixLabels・PaintCell・Draw は必須。", nameof(hooks));
            context.Exercises = this;
        }

        public IExercise Current { get; private set; }
        public GradeResult LastGrade { get; private set; }
        /// <summary>選んだ選択肢（MultipleChoice は複数、SingleChoice は 0〜1 個）。</summary>
        public IReadOnlyCollection<string> Selected => selected;
        public int Number { get; private set; }
        /// <summary>「数で答えられない」を選んでいるか。</summary>
        public bool NoNumber { get; private set; }
        /// <summary>解答の表（複製）。</summary>
        public bool[,] Marks => marks == null ? null : (bool[,])marks.Clone();
        /// <summary>今の問題で見たヒントの数。</summary>
        public int HintsShown { get; private set; }
        public string HintText => UiKit.Plain(hintText);
        private IReadOnlyList<string> Hints => (Current as IHintedExercise)?.Hints ?? Array.Empty<string>();
        public Button Cell(int a, int b) => cells[a, b];
        public string PromptText => UiKit.Plain(prompt);
        public string FeedbackText => UiKit.Plain(feedback);
        public string ScoreText => UiKit.Plain(score);

        /// <summary>左の列に解答の表を作る。</summary>
        public void BuildLeft(Transform left)
        {
            matrixHeading = UiKit.Heading(left, "");
            matrixHeading.name = "ExerciseMatrixHeading";
            matrixGrid = UiKit.Grid(left, "ExerciseMatrix", new Vector2(44, 40), 1, 3);
        }

        /// <summary>右の列に問題の種類・問題文・答える部品・答え合わせを作る。</summary>
        public void BuildRight(Transform right)
        {
            UiKit.Heading(right, "問題の種類");
            BuildKinds(right);
            score = UiKit.Label(right, "ExerciseScore", "", 16, UiKit.SubTextColor);
            prompt = UiKit.Label(right, "ExercisePrompt", "", 19, UiKit.TextColor);
            prompt.lineSpacing = 1.1f;
            legend = UiKit.Label(right, "ExerciseLegend", "", 16, UiKit.WarningColor);
            choiceGrid = UiKit.Grid(right, "ExerciseChoices", new Vector2(236, 36), 2);
            numberRow = UiKit.Row(right, "ExerciseNumber", 40);
            UiKit.Button(numberRow, "ExNumMinus10", "−10", () => SetNumber(Number - 10), 20);
            UiKit.Button(numberRow, "ExNumMinus", "−", () => SetNumber(Number - 1), 24);
            numberText = UiKit.Label(numberRow, "ExNumText", "", 24, UiKit.TextColor, TextAnchor.MiddleCenter);
            UiKit.Button(numberRow, "ExNumPlus", "+", () => SetNumber(Number + 1), 24);
            UiKit.Button(numberRow, "ExNumPlus10", "+10", () => SetNumber(Number + 10), 20);
            noNumber = UiKit.Button(numberRow, "ExNoNumber", hooks.NoNumberLabel, () => SetNoNumber(!NoNumber), 17);
            noNumber.gameObject.SetActive(hooks.ShowNoNumber);
            var actions = UiKit.Row(right, "ExerciseActions", 42);
            UiKit.Button(actions, "ExCheck", "答え合わせ", Check, 20);
            UiKit.Button(actions, "ExRetry", "解答を戻す", ResetAnswer, 18);
            UiKit.Button(actions, "ExNext", "次の問題 ▶", () => Start(Current.KindId, NewSeed()), 20);
            hintButton = UiKit.Button(UiKit.Row(right, "ExerciseHint", 38), "ExHint", "", ShowHint, 17);
            hintText = UiKit.Label(right, "ExerciseHintText", "", 17, UiKit.WarningColor);
            feedback = UiKit.Label(right, "ExerciseFeedback", "", 17, UiKit.TextColor);
            feedback.lineSpacing = 1.1f;
        }

        /// <summary>種類のボタン：名前が 1 行に入るなら横 1 列、入らなければ 3 個ずつ並べる（文字を縮めて切らない）。</summary>
        private void BuildKinds(Transform right)
        {
            const int font = 17, minFont = 14, columns = 3;
            var width = UiKit.SmallScreen ? UiKit.SmallPaneContent - 8f : 476f;
            var kinds = assessable.ExerciseKinds;
            var row = UiKit.Row(right, "ExerciseKinds", 42);
            foreach (var k in kinds)
            {
                var id = k.Id;
                kindButtons[id] = UiKit.Button(row, "ExKind_" + id, k.Title, () => Start(id, NewSeed()), font);
            }
            var longest = kindButtons.Values.Max(b => b.GetComponentInChildren<Text>().preferredWidth) * minFont / font;
            if (longest <= (width - 6f * (kinds.Count - 1)) / kinds.Count - 12f) return;
            var grid = UiKit.Grid(right, "ExerciseKindGrid", new Vector2((width - 6f * (columns - 1)) / columns, 52), columns, 6f);
            foreach (var k in kinds)
            {
                kindButtons[k.Id].transform.SetParent(grid.transform, false);
                Wrap(kindButtons[k.Id], UiKit.SmallScreen ? 16 : 15);
            }
            Fit(grid, (kinds.Count + columns - 1) / columns, grid.cellSize.y);
            // 空の行は消す（隠すだけだと、欄を出し直したときに空きとして残る）
            row.SetParent(null, false);
            UnityEngine.Object.Destroy(row.gameObject);
        }

        /// <summary>
        /// ボタンの文字を決まった大きさで折り返す。自動で縮める設定のままだと、空白の無い日本語は 1 つの長い単語とみなされ、
        /// 折り返す前にいちばん小さい文字まで縮むため。
        /// </summary>
        private static void Wrap(Button b, int size)
        {
            var t = b.GetComponentInChildren<Text>();
            t.resizeTextForBestFit = false;
            t.fontSize = size;
        }

        /// <summary>種（問題番号）。同じ番号なら同じ問題になる。</summary>
        private int NewSeed() => unchecked(Environment.TickCount * 31 + ++seedCounter * 7919) & int.MaxValue;

        /// <summary>まだ問題が無ければ最初の種類の問題を出す。</summary>
        public void EnsureStarted()
        {
            if (Current == null) Start(assessable.ExerciseKinds[0].Id, NewSeed());
        }

        /// <summary>問題を出す（同じ種類・同じ種なら同じ問題）。</summary>
        public void Start(string kindId, int seed)
        {
            Current = assessable.CreateExercise(kindId, seed);
            recorded = false;
            HintsShown = 0;

            UiKitClear(choiceGrid.transform);
            choiceButtons.Clear();
            var choices = Current.Choices;
            foreach (var c in choices)
            {
                var id = c.Id;
                choiceButtons[id] = UiKit.Button(choiceGrid.transform, "ExChoice_" + id, c.Label, () => ToggleChoice(id), ChoiceFont);
            }
            LayoutChoices(choices);
            BuildMatrix();
            ResetAnswer();
        }

        /// <summary>
        /// 選択肢の並べ方：短い名前（頂点の名前など）は 1 行に 8 個、ふつうの名前は 2 列、
        /// 長い名前（式や文）は 1 列。1 列でも 1 行に入らなければ高さを増やして折り返す（文字を縮めて切らない）。
        /// </summary>
        private void LayoutChoices(IReadOnlyList<ExerciseChoice> choices)
        {
            var compact = choices.Count > 0 && choices.All(c => c.Label.Length <= 2);
            var cell = new Vector2(compact ? 58 : 236, 36);
            var columns = compact ? 8 : 2;
            if (!compact && choices.Count > 0)
            {
                // 文字を ChoiceMinFont まで縮めたときの、いちばん長い選択肢の幅（ボタンの左右の余白は 12）
                var width = choiceButtons.Values.Max(b => b.GetComponentInChildren<Text>().preferredWidth) * ChoiceMinFont / ChoiceFont;
                if (width > cell.x - 12f)
                {
                    columns = 1;
                    cell.x = UiKit.SmallScreen ? UiKit.SmallPaneContent - 8f : 476f;
                    // 折り返すと行の終わりが余るので、少し余裕を見て行数を決める
                    var lines = width <= cell.x - 12f ? 1 : Mathf.CeilToInt(width / (cell.x - 12f) * 1.1f);
                    cell.y = 36f + (lines - 1) * 24f;
                    if (lines > 1) foreach (var b in choiceButtons.Values) Wrap(b, ChoiceMinFont);
                }
            }
            choiceGrid.cellSize = cell;
            choiceGrid.constraintCount = columns;
            Fit(choiceGrid, (choices.Count + columns - 1) / columns, cell.y);
        }

        private void BuildMatrix()
        {
            UiKitClear(matrixGrid.transform);
            var labels = hooks.MatrixLabels(Current);
            var n = labels.Count;
            matrixGrid.constraintCount = n + 1;
            Fit(matrixGrid, n + 1, matrixGrid.cellSize.y);
            cells = new Button[n, n];
            UiKit.Label(matrixGrid.transform, "Corner", hooks.MatrixCorner(Current), 18, UiKit.SubTextColor, TextAnchor.MiddleCenter);
            for (var b = 0; b < n; b++) UiKit.Label(matrixGrid.transform, "Col_" + b, labels[b], 18, UiKit.SubTextColor, TextAnchor.MiddleCenter);
            var editable = Current.Format == AnswerFormat.Matrix;
            for (var a = 0; a < n; a++)
            {
                UiKit.Label(matrixGrid.transform, "Row_" + a, labels[a], 18, UiKit.SubTextColor, TextAnchor.MiddleCenter);
                for (var b = 0; b < n; b++)
                {
                    int ca = a, cb = b;
                    var enabled = editable && hooks.CellEnabled(Current, a, b);
                    cells[a, b] = UiKit.Button(matrixGrid.transform, "ExCell_" + a + "_" + b, "", enabled ? () => ToggleCell(ca, cb) : (Action)null, 18);
                    if (!enabled)
                    {
                        // 押せないマスは半透明にせず、塗った色をそのまま見せる
                        cells[a, b].interactable = false;
                        var colors = cells[a, b].colors;
                        colors.disabledColor = Color.white;
                        cells[a, b].colors = colors;
                    }
                }
            }
        }

        private static void UiKitClear(Transform t)
        {
            for (var i = t.childCount - 1; i >= 0; i--)
            {
                var c = t.GetChild(i).gameObject;
                c.SetActive(false);
                UnityEngine.Object.Destroy(c);
            }
        }

        private static void Fit(GridLayoutGroup grid, int rows, float cell)
        {
            var le = grid.gameObject.GetComponent<LayoutElement>() ?? grid.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = rows * (cell + grid.spacing.y);
            le.flexibleHeight = 0f;
        }

        // ---------------- 答える ----------------

        /// <summary>選択肢を押す（1つ選ぶ問題では選び直し、複数選ぶ問題では付け外し）。</summary>
        public void ToggleChoice(string id)
        {
            if (Current.Format == AnswerFormat.SingleChoice)
            {
                var wasOn = selected.Contains(id);
                selected.Clear();
                if (!wasOn) selected.Add(id);
            }
            else if (!selected.Remove(id)) selected.Add(id);
            Changed();
        }

        public void ToggleCell(int a, int b)
        {
            hooks.Toggle(Current, marks, a, b);
            Changed();
        }

        public void SetNumber(int value)
        {
            Number = Mathf.Clamp(value, 0, MaxNumber);
            NoNumber = false;
            Changed();
        }

        public void SetNoNumber(bool on)
        {
            NoNumber = on;
            Changed();
        }

        /// <summary>解答を変えたら前の答え合わせは消す（古い結果を残さない）。</summary>
        private void Changed()
        {
            LastGrade = null;
            Refresh();
        }

        public void ResetAnswer()
        {
            selected.Clear();
            marks = Current.InitialMatrix;
            Number = 0;
            NoNumber = false;
            Changed();
        }

        /// <summary>いまの解答（問題の答え方に合わせる）。</summary>
        public Answer CurrentAnswer()
        {
            switch (Current.Format)
            {
                case AnswerFormat.MultipleChoice: return Answer.Choices(selected);
                case AnswerFormat.SingleChoice: return selected.Count == 1 ? Answer.Single(selected.First()) : Answer.Choices(new string[0]);
                case AnswerFormat.Integer: return Answer.Integer(NoNumber ? (int?)null : Number);
                default: return Answer.Matrix(marks);
            }
        }

        /// <summary>今の問題のようす（AI への質問文に使う）。まだ問題を出していなければ null。</summary>
        public ExerciseState State => Current == null ? null : new ExerciseState(Current, CurrentAnswer(), LastGrade, Hints.Take(HintsShown).ToList());

        /// <summary>次のヒントを 1 つ見せる（答えの前に、少しずつ）。</summary>
        public void ShowHint()
        {
            if (HintsShown >= Hints.Count) return;
            HintsShown++;
            Refresh();
        }

        /// <summary>答え合わせ。採点は問題が行う。成績に数えるのは1問につき最初の答え合わせだけ。</summary>
        public void Check()
        {
            if (Current == null) return;
            if (Current.Format == AnswerFormat.SingleChoice && selected.Count == 0)
            {
                // 押し間違いを誤答 1 問として成績に残さない
                UiKit.SetWrapped(feedback, "まだ選んでいない。選択肢を 1 つ選んでから「答え合わせ」を押す（成績には数えていない）。");
                return;
            }
            LastGrade = Current.Grade(CurrentAnswer());
            hooks.Graded(LastGrade);
            Sfx.Play(LastGrade.Correct ? Sfx.Kind.Correct : Sfx.Kind.Wrong);
            if (!recorded)
            {
                context.Progress.Record(Current.KindId, LastGrade.Correct, LastGrade.Mistake, HintsShown);
                recorded = true;
            }
            Refresh();
        }

        // ---------------- 描画 ----------------

        public void Refresh()
        {
            if (Current == null) return;
            var e = Current;
            foreach (var kv in kindButtons) UiKit.SetSelected(kv.Value, kv.Key == e.KindId);
            var s = context.Progress.Score(e.KindId);
            UiKit.SetWrapped(score, "成績：1回目の答え合わせで正解 " + s.Correct + " / " + s.Attempts + " 問\n問題番号 " + e.Seed + "（同じ番号なら同じ問題）");
            UiKit.SetWrapped(prompt, e.Prompt);
            UiKit.SetWrapped(legend, hooks.Legend(e));

            var choiceFormat = e.Format == AnswerFormat.MultipleChoice || e.Format == AnswerFormat.SingleChoice;
            choiceGrid.gameObject.SetActive(choiceFormat);
            foreach (var kv in choiceButtons) UiKit.SetSelected(kv.Value, selected.Contains(kv.Key));
            numberRow.gameObject.SetActive(e.Format == AnswerFormat.Integer);
            numberText.text = NoNumber ? "－" : Number.ToString();
            UiKit.SetSelected(noNumber, NoNumber);

            matrixHeading.text = hooks.MatrixHeading(e);
            var n = cells.GetLength(0);
            for (var a = 0; a < n; a++)
                for (var b = 0; b < n; b++)
                    hooks.PaintCell(e, marks, cells[a, b], a, b);

            hooks.Draw(e, e.Format == AnswerFormat.Matrix ? marks : null);

            hintButton.transform.parent.gameObject.SetActive(Hints.Count > 0);
            hintButton.interactable = HintsShown < Hints.Count;
            UiKit.SetButtonText(hintButton, HintsShown == 0 ? "ヒントを見る（全部で " + Hints.Count + " つ）" : HintsShown < Hints.Count ? "次のヒントを見る（" + HintsShown + " / " + Hints.Count + "）" : "ヒントは全部見た");
            hintText.gameObject.SetActive(HintsShown > 0);
            UiKit.SetWrapped(hintText, string.Join("\n", Hints.Take(HintsShown).Select((h, i) => "ヒント" + (i + 1) + "：" + h)));

            if (LastGrade == null)
            {
                UiKit.SetWrapped(feedback, "<color=#9AA8BA>答えたら「答え合わせ」。成績に数えるのは1問につき最初の答え合わせだけ。</color>");
            }
            else
            {
                var sb = new StringBuilder();
                var color = LastGrade.Correct ? CorrectColor : WrongColor;
                sb.AppendLine("<color=#" + ColorUtility.ToHtmlStringRGB(color) + "><b>" + LastGrade.Summary + "</b></color>");
                foreach (var d in LastGrade.Details) sb.AppendLine("・" + d);
                UiKit.SetWrapped(feedback, sb.ToString().TrimEnd());
            }
        }
    }
}
