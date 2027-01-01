using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Algo.Core;
using ILW.Lab.Content;
using ILW.Lab.Quiz;
using ILW.Learning.Core.Guided;
using ILW.LearningUI;
using ILW.LearningUI.Guided;
using UnityEngine;

namespace ILW.Lab.Runtime
{
    /// <summary>
    /// バブルソートのガイド授業の表示と操作。並べ替え・回数・採点・誤答の見立ては Pure 側（既存の記録）に任せる。
    /// 図は <see cref="GuidedBubbleBoard"/>。
    /// </summary>
    public sealed class GuidedBubbleAdapter : GuidedPilotAdapter<GuidedBubbleScenario, GuidedBubbleState>, ILearningSourceAdapter
    {
        private readonly AlgorithmContent content;
        private readonly GuidedBubbleSource bubble;
        private readonly GuidedBubbleBoard board;
        private LearningRenderContext drawn;
        private (string step, int phase, string recovery)? scrolled;
        private bool modelOnly;

        // 入れ替えの動き
        private BubbleMotion motion;
        private bool held, shortRun;

        // 自分で決める練習（授業の中・自由実験）
        private BubbleJudge judge, freeJudge;
        private (Guid run, string step, int phase)? judgeKey;
        private string judgeMessage = "";

        // 結果の見直し（1 歩ずつ）と、計算量の比較
        private LearningFrameToken? reviewToken;
        private int reviewPosition;
        private BubbleCase costCase = BubbleCase.Sorted;
        private int costSize = 4;

        // 書きかけの答え（表示形式を切り替えても残す）
        private string draftId;
        private readonly List<int> picks = new List<int>();
        private readonly int?[] numbers = new int?[2];
        private string order;

        public GuidedBubbleAdapter(AlgorithmContent content, Func<string, CCode> code) : this(content, code, new GuidedBubbleSource(GuidedBubbleContent.Parse(content))) { }
        private GuidedBubbleAdapter(AlgorithmContent content, Func<string, CCode> code, GuidedBubbleSource source) : base(source)
        {
            this.content = content; bubble = source;
            board = new GuidedBubbleBoard(content, code);
        }

        void ILearningSourceAdapter.SetAnimationPaused(bool value)
        {
            SetAnimationPaused(value);
            if (motion != null) motion.Paused = value;
        }

        // ---------------------------------------------------------------- 再生

        protected override void AnimationStarted(GuidedBubbleState state, int from, int to)
        {
            held = false;
            if (judge?.Finished == true) return; // 自分で進めた分は、もう一度再生しない（最後の動きは続ける）
            motion = null; shortRun = to - from <= 6;
        }

        protected override int AdvanceVisual(int from, int to)
        {
            if (from >= to) return to;
            if (judge?.Finished == true)
            {
                if (held || motion == null) return to;
                held = true; return from;
            }
            var trace = Source.Current.Scenario.Trace;
            // 短い再生では、比べたところで少し止まる（条件の真偽を読む時間）
            if (shortRun && !held && trace.EventAt(from)?.Kind == EventKind.Compare && motion == null) { held = true; return from; }
            held = false;
            if (trace.EventAt(from + 1).Kind == EventKind.Swap && motion == null)
            {
                // 入れ替えは、動き終わってから次へ進む
                motion = new BubbleMotion { Scenario = Source.Current.Scenario, From = from, To = from + 1, Guided = true };
                return from;
            }
            motion = null;
            return from + 1;
        }

        // ---------------------------------------------------------------- 図

        protected override void DrawModel(LearningRenderContext c, GuidedBubbleState state, int position, bool mask, Dictionary<string, RectTransform> focus)
        {
            drawn = c;
            var s = state.Scenario; var f = c.Frame; var free = c.AllowsFreeOperation;
            if (!scrolled.HasValue || !scrolled.Value.Equals((f.StepId, f.PhaseIndex, f.RecoveryRef)))
            {
                // 段階が変わったら、図が見えるように上から表示する
                scrolled = (f.StepId, f.PhaseIndex, f.RecoveryRef);
                var scroll = c.Model.GetComponentInParent<UnityEngine.UI.ScrollRect>();
                if (scroll != null) scroll.verticalNormalizedPosition = 1f;
            }
            var a = f.AssessmentRef == null ? null : Source.Definition.Assessments[f.AssessmentRef];
            if (!free) freeJudge = null;
            // 確認問題に答える前は、結果の図を見せない
            var asking = !free && f.Phase == LearningPhase.Check && c.AllowsAnswer;
            if (mask || asking)
            {
                var pair = a?.EvaluatorId == "bubble.next" || a?.EvaluatorId == "bubble.next-state";
                board.DrawQuestion(c.Model, s, pair || a?.EvaluatorId == "bubble.state" ? s.FocusPosition - 1 : 0, pair);
                return;
            }

            var waiting = !free && c.AllowsGuidedOperation;
            var phase = free ? null : PhaseOf(f);
            var judging = phase?.Operation?["type"]?.AsString == GuidedBubbleContent.Judge;
            if (!judging) { judge = null; judgeKey = null; }
            else if (waiting)
            {
                var key = (f.RunId, f.StepId, f.PhaseIndex);
                if (!judgeKey.HasValue || !judgeKey.Value.Equals(key) || judge == null || judge.Finished)
                { judgeKey = key; judge = new BubbleJudge(s.Trace, 0, s.FocusPosition); judgeMessage = ""; motion = null; }
                position = judge.Position;
            }
            else if (judge?.Finished == true) position = judge.Position;

            var review = !free && !waiting && (f.Phase == LearningPhase.Reveal || f.Phase == LearningPhase.Remedy || f.Phase == LearningPhase.Check);
            var end = s.FocusEvent.Kind == EventKind.Compare && s.GradeSwap(true) ? s.FocusPosition + 1 : s.FocusPosition;
            if (review)
            {
                if (!reviewToken.HasValue || !reviewToken.Value.Equals(f.Token))
                { reviewToken = f.Token; reviewPosition = f.Phase == LearningPhase.Check ? end : s.FocusPosition; }
                position = reviewPosition;
            }

            if (motion != null && motion.Guided && ReferenceEquals(motion.Scenario, s) && motion.From == position) position = motion.To;
            // 自分で決めた入れ替えは、動き終わるまでその 2 つを見せ、そのあと次の比較へ移る
            var deciding = free ? freeJudge : judge;
            if (deciding != null && motion != null && !motion.Guided && motion.Covers(s, motion.To) && motion.To <= position)
            { position = motion.To; motion.Arrived = () => RedrawModel(c, state); }
            if (motion != null && !motion.Covers(s, position)) motion = null;
            var ahead = waiting && judge == null && (s.FocusEvent.Kind == EventKind.Compare || s.FocusEvent.Kind == EventKind.Swap) ? s.FocusEvent : judge != null && waiting && motion == null ? judge.Question : free && freeJudge != null && motion == null ? freeJudge.Question : null;
            board.Draw(c.Model, s, position, motion, ahead);

            if (judge != null)
                UiKit.SetWrapped(Label(c.Model, "JudgeProgress", "", 19), "自分で決めた比較 " + judge.Decided + " / " + judge.Total + "（1 回で正解 " + judge.FirstTry + "）");
            if (review) DrawReview(c, state, end);
            if (free || (f.StepId == "bubble.cost" && f.Phase == LearningPhase.Reveal)) DrawCost(c, UiKit.CreateRect("CostArea", c.Model, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero));
            if (free || (f.Phase == LearningPhase.Reveal && (f.StepId == "bubble.cost" || f.StepId == "bubble.early")))
            {
                var b = s.CompareVariant("basic"); var e = s.CompareVariant("early");
                UiKit.SetWrapped(Label(c.Model, "VariantComparison", "", 19), "この入力の全回数　基本形：比較 " + b.Comparisons + "・交換 " + b.Swaps +
                    "　早期終了形：比較 " + e.Comparisons + "・交換 " + e.Swaps);
            }
            if (waiting && judge != null && !judge.Finished && !modelOnly) DrawJudge(c, judge, answer => GuidedJudge(c, answer));
        }

        private LearningPhaseDefinition PhaseOf(LearningFrame f) =>
            f.RecoveryRef != null ? null : Source.Definition.StepsById[f.StepId].Phases[f.PhaseIndex];

        private bool IsDrawn(LearningRenderContext c) => ReferenceEquals(drawn, c) && c.Model != null;

        private void RedrawModel(LearningRenderContext c, GuidedBubbleState state)
        {
            if (!IsDrawn(c)) return;
            Clear(c.Model);
            modelOnly = true;
            try { DrawModel(c, state, c.AllowsFreeOperation ? state.Position : c.Frame.After.Position, false, new Dictionary<string, RectTransform>()); }
            finally { modelOnly = false; }
        }

        private void DrawReview(LearningRenderContext c, GuidedBubbleState state, int end)
        {
            void Go(int to)
            {
                if (!IsDrawn(c)) return;
                to = Mathf.Clamp(to, 0, end);
                motion = to == reviewPosition + 1 && state.Scenario.Trace.EventAt(to).Kind == EventKind.Swap
                    ? new BubbleMotion { Scenario = state.Scenario, From = reviewPosition, To = to } : null;
                reviewPosition = to;
                RedrawModel(c, state);
            }
            Choices(c.Model, "ReviewStep", new[] { ("最初から", (Action)(() => Go(0))), ("1歩戻る", () => Go(reviewPosition - 1)), ("1歩進む", () => Go(reviewPosition + 1)), ("結果", () => Go(end)) });
        }

        private void DrawCost(LearningRenderContext c, RectTransform area)
        {
            if (area.GetComponent<UnityEngine.UI.VerticalLayoutGroup>() == null) UiKit.MakeColumn(area, 0f);
            board.DrawCost(area, costCase, costSize, (kind, n) =>
            {
                if (!IsDrawn(c)) return;
                costCase = kind; costSize = Mathf.Clamp(n, BubbleCost.MinSize, BubbleCost.MaxSize);
                Clear(area);
                DrawCost(c, area);
            });
        }

        // ---------------------------------------------------------------- 自分で決める練習

        private void DrawJudge(LearningRenderContext c, BubbleJudge j, Action<bool> decide)
        {
            var q = j.Question; var array = bubble.Current.Scenario.Trace.StateAt(j.Position);
            UiKit.SetWrapped(Label(c.Operations, "JudgeQuestion", "", 22), "a[" + q.A + "] = " + array[q.A] + " と a[" + q.B + "] = " + array[q.B] + "。入れ替える？");
            Choices(c.Operations, "JudgeChoice", new[] { ("入れ替える", (Action)(() => decide(true))), ("入れ替えない", () => decide(false)) });
            if (judgeMessage.Length > 0) UiKit.SetWrapped(Label(c.Operations, "JudgeMessage", "", 20), judgeMessage);
        }

        private bool Decide(BubbleJudge j, GuidedBubbleScenario s, bool swap)
        {
            var q = j.Question; var before = j.Position; var array = s.Trace.StateAt(before);
            if (!j.Decide(swap))
            {
                judgeMessage = "もう一度。条件は a[" + q.A + "] > a[" + q.B + "]。" + array[q.A] + " は " + array[q.B] + " より大きい？";
                return false;
            }
            judgeMessage = "そのとおり。";
            motion = swap ? new BubbleMotion { Scenario = s, From = before, To = before + 2 } : null;
            return true;
        }

        private void GuidedJudge(LearningRenderContext c, bool swap)
        {
            if (!IsDrawn(c) || judge == null || judge.Finished || !c.AllowsGuidedOperation) return;
            Decide(judge, Source.Current.Scenario, swap);
            if (!judge.Finished) { Render(c); return; }
            // 全部決めたら、操作を終えたことを授業へ知らせる（位置は記録の対象処理）
            if (!Source.TryOperate(c.Frame, PhaseOf(c.Frame), out var reason)) { judgeMessage = reason ?? "この操作は受理できません。"; judge = null; Render(c); return; }
            c.Emit(LearningFlowSignal.OperationAccepted(c.Frame.Token, Source.Position));
        }

        protected override string OperationLabel(LearningPhaseDefinition definition, GuidedBubbleState state) =>
            definition.Operation["type"].AsString == GuidedBubbleContent.Judge ? "決めずに、自動で再生する" :
            state.Scenario.FocusEvent.Kind == EventKind.Compare ? "比べる" :
            state.Scenario.FocusEvent.Kind == EventKind.Swap ? "入れ替える" : "再生する";

        // ---------------------------------------------------------------- 自由実験

        protected override void DrawFreeControls(LearningRenderContext c)
        {
            void Seek(int to) => FreeChange(c, () =>
            {
                var s = bubble.Current.Scenario; var from = bubble.Current.Position;
                to = Mathf.Clamp(to, 0, s.Trace.Length); freeJudge = null;
                motion = to == from + 1 && s.Trace.EventAt(to).Kind == EventKind.Swap ? new BubbleMotion { Scenario = s, From = from, To = to } : null;
                bubble.SeekFree(to);
            });
            void Use(string variant, IEnumerable<int> input) => FreeChange(c, () => { freeJudge = null; motion = null; bubble.SetFreeInput(variant, input, content.MinSize, content.MaxSize); });
            Choices(c.Operations, "FreeTrace", new[] { ("最初", (Action)(() => Seek(0))), ("1歩戻る", () => Seek(bubble.Current.Position - 1)),
                ("1歩進む", () => Seek(bubble.Current.Position + 1)), ("最後", () => Seek(int.MaxValue)) });
            Choices(c.Operations, "FreeJudge", new[] { ("自分で決めながら並べる", (Action)(() => FreeChange(c, () =>
            {
                var s = bubble.Current.Scenario;
                freeJudge = new BubbleJudge(s.Trace, 0, s.Trace.Length); judgeMessage = ""; motion = null;
                bubble.SeekFree(freeJudge.Position);
            }))) });
            if (freeJudge != null)
            {
                UiKit.SetWrapped(Label(c.Operations, "JudgeProgress", "", 19), "自分で決めた比較 " + freeJudge.Decided + " / " + freeJudge.Total + "（1 回で正解 " + freeJudge.FirstTry + "）" +
                    (freeJudge.Finished ? "　並べ終えた。" : ""));
                if (!freeJudge.Finished) DrawJudge(c, freeJudge, swap => FreeChange(c, () => { if (Decide(freeJudge, bubble.Current.Scenario, swap)) bubble.SeekFree(freeJudge.Position); }));
            }
            Input(c.Operations, "配列を入力（整数、カンマ区切り、" + content.MinSize + "〜" + content.MaxSize + " 個）", text =>
            {
                var n = Numbers(text);
                if (n == null || n.Length < content.MinSize || n.Length > content.MaxSize) return null;
                Use(bubble.Current.Scenario.Variant, n); return true;
            }, _ => { }, "配列を変更");
            Choices(c.Operations, "FreeCases", new[] { ("基本形", (Action)(() => Use("basic", bubble.Current.Scenario.Input))),
                ("早期終了形", () => Use("early", bubble.Current.Scenario.Input)), ("同じ値を含む", () => Use(bubble.Current.Scenario.Variant, new[] { 2, 1, 2, 1 })) });
        }

        private static int[] Numbers(string value)
        {
            var tokens = value.Split(new[] { ',', ' ', '、', '，', '　' }, StringSplitOptions.RemoveEmptyEntries);
            var result = new int[tokens.Length];
            for (var i = 0; i < tokens.Length; i++) if (!int.TryParse(tokens[i], out result[i])) return null;
            return result;
        }

        // ---------------------------------------------------------------- 問題

        protected override void DrawQuestion(LearningRenderContext c, GuidedBubbleState state, GuidedAssessmentDefinition a, Action<bool> submit)
        {
            var s = state.Scenario; var id = c.State.Question.InstanceId;
            if (draftId != id) { draftId = id; picks.Clear(); numbers[0] = numbers[1] = null; order = null; }
            void Send(bool correct, string mistake)
            {
                if (!IsDrawn(c)) return;
                // 原因が 1 つに決まる誤答だけ、原因に合った復習へ進む
                if (correct || mistake == null || c.Frame.Phase == LearningPhase.Predict) submit(correct);
                else c.Emit(LearningFlowSignal.Answer(c.Frame.Token, id, false, mistake));
            }
            var area = UiKit.PlainColumn(c.Assessment, "AnswerArea", 6f);
            switch (a.EvaluatorId)
            {
                case "bubble.next":
                    Prompt(area, "a[" + s.FocusEvent.A + "] と a[" + s.FocusEvent.B + "] を比べると、入れ替える？");
                    Choices(area, "SwapChoice", new[] { ("入れ替える", (Action)(() => Send(s.GradeSwap(true), null))), ("入れ替えない", () => Send(s.GradeSwap(false), null)) });
                    break;
                case "bubble.fixed-index":
                    Prompt(area, "最初のパスで確定する位置を選ぼう。");
                    Choices(area, "IndexChoice", Enumerable.Range(0, s.Input.Count).Select(i => ("位置 " + i, (Action)(() => Send(s.GradeFixedIndex(i), null)))));
                    break;
                case "bubble.counts":
                    Prompt(area, VariantQuestion(s) + "終わるまでの回数は？");
                    Counts(area, c, false, () => Send(s.GradeCounts(numbers[0].Value, numbers[1].Value), GuidedBubbleMistakes.Counts(s, numbers[0].Value, numbers[1].Value)));
                    break;
                case "bubble.cost":
                    Prompt(area, VariantQuestion(s) + "終わるまでの回数は？　また、整列済みの入力で n を増やすと、比較の回数はどう増える？");
                    Counts(area, c, true, () => Send(s.GradeCost(numbers[0].Value, numbers[1].Value, order, content), GuidedBubbleMistakes.Counts(s, numbers[0].Value, numbers[1].Value)));
                    break;
                case "bubble.origin-order":
                    Prompt(area, "並べ終えたときの並びを、左から順に選ぼう。");
                    Picker(area, c, s.Input.Count, BubbleLabels.Of(s.Input), () => Send(s.GradeOrders(picks), GuidedBubbleMistakes.Orders(s, picks)));
                    break;
                case "bubble.next-state":
                    Prompt(area, VariantQuestion(s) + "▲ の 2 つを比べて、処理が終わった直後の配列を選ぼう。");
                    Picker(area, c, s.Input.Count, s.Before.Values.Select(v => v.ToString()).ToList(), () => { var v = Picked(s.Before.Values); Send(s.GradeNextState(v), GuidedBubbleMistakes.NextState(s, v)); });
                    break;
                case "bubble.state":
                    Prompt(area, "最初の交換が終わった直後の配列を、左から順に選ぼう。");
                    Picker(area, c, s.Input.Count, s.Before.Values.Select(v => v.ToString()).ToList(), () => Send(s.GradeState(Picked(s.Before.Values)), null));
                    break;
                default: throw new InvalidOperationException("表示できない問題：" + a.EvaluatorId);
            }
        }

        private static string VariantQuestion(GuidedBubbleScenario s) => GuidedBubbleBoard.VariantName(s) + "で、";
        private static void Prompt(Transform area, string text) => UiKit.SetWrapped(Label(area, "QuestionPrompt", "", 21), text);
        private int[] Picked(IReadOnlyList<int> values) => picks.Select(i => values[i]).ToArray();

        /// <summary>要素を左から順に選んで並べる答え方（スマホでも文字を打たない）。</summary>
        private void Picker(RectTransform area, LearningRenderContext c, int count, IReadOnlyList<string> labels, Action send)
        {
            var box = UiKit.PlainColumn(area, "PickArea", 6f);
            void Redraw() { if (!IsDrawn(c)) return; Clear(box); Fill(); }
            void Fill()
            {
                UiKit.SetWrapped(Label(box, "Picked", "", 24), "答え：" + string.Join("　", Enumerable.Range(0, count).Select(i => i < picks.Count ? "[" + labels[picks[i]] + "]" : "[　]")));
                var row = UiKit.Row(box, "PickRow", 48);
                for (var i = 0; i < count; i++)
                {
                    var k = i;
                    UiKit.Button(row, "Pick_" + k, labels[k], () => { if (picks.Contains(k) || picks.Count >= count) return; picks.Add(k); Redraw(); }, 22).interactable = !picks.Contains(k);
                }
                var end = UiKit.Row(box, "PickEnd", 46);
                UiKit.Button(end, "PickUndo", "1つ取り消す", () => { if (picks.Count == 0) return; picks.RemoveAt(picks.Count - 1); Redraw(); }, 19).interactable = picks.Count > 0;
                UiKit.Button(end, "SubmitAnswer", "回答を確定", () => { if (picks.Count == count) send(); }, 20).interactable = picks.Count == count;
            }
            Fill();
        }

        /// <summary>比較と交換の回数（＋増え方）を選ぶ答え方。選ぶまでは確定できない。</summary>
        private void Counts(RectTransform area, LearningRenderContext c, bool askOrder, Action send)
        {
            var box = UiKit.PlainColumn(area, "CountArea", 6f);
            bool Ready() => numbers[0].HasValue && numbers[1].HasValue && (!askOrder || order != null);
            void Redraw() { if (!IsDrawn(c)) return; Clear(box); Fill(); }
            void Fill()
            {
                for (var i = 0; i < 2; i++)
                {
                    var k = i;
                    var row = UiKit.Row(box, "CountRow_" + k, 46);
                    var caption = UiKit.CreateText("CountValue_" + k, row, (k == 0 ? "比較 " : "交換 ") + (numbers[k]?.ToString() ?? "？") + " 回", 22, UiKit.TextColor, TextAnchor.MiddleCenter,
                        Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                    caption.supportRichText = false;
                    UiKit.Button(row, "CountDown_" + k, "減らす", () => { numbers[k] = System.Math.Max(0, (numbers[k] ?? 0) - 1); Redraw(); }, 20);
                    UiKit.Button(row, "CountUp_" + k, "増やす", () => { numbers[k] = System.Math.Min(99, (numbers[k] ?? -1) + 1); Redraw(); }, 20);
                }
                if (askOrder)
                {
                    var row = UiKit.Row(box, "OrderRow", 46);
                    foreach (var o in Orders)
                        UiKit.SetSelected(UiKit.Button(row, "Order_" + System.Array.IndexOf(Orders, o), o, () => { order = o; Redraw(); }, 21), o == order);
                }
                UiKit.Button(UiKit.Row(box, "SubmitRow", 46), "SubmitAnswer", "回答を確定", () => { if (Ready()) send(); }, 20).interactable = Ready();
            }
            Fill();
        }

        internal static readonly string[] Orders = { "O(1)", "O(n)", "O(n log n)", "O(n²)" };

        protected override string Hint(GuidedAssessmentDefinition a)
        {
            switch (a.EvaluatorId)
            {
                case "bubble.next": return "左の値が右の値より大きいときだけ、入れ替える。";
                case "bubble.state": return "先頭から比べて、初めて「左 > 右」になる 2 つを探そう。";
                case "bubble.fixed-index": return "1 回目のパスでは、いちばん大きい値が右へ運ばれる。";
                case "bubble.counts": return "比較は入れ替えなくても数える。交換は入れ替えたときだけ数える。";
                case "bubble.origin-order": return "同じ値どうしは、入れ替えない。";
                default: return "隣の 2 つだけを比べる。";
            }
        }

        protected override string DetailedHint(GuidedAssessmentDefinition a)
        {
            switch (a.EvaluatorId)
            {
                case "bubble.next": return "2 つの値を「左 > 右」に当てはめる。等しいときも、入れ替えない。";
                case "bubble.state": return "入れ替わるのは、その 2 つの場所だけ。残りの値は同じ場所に置く。";
                case "bubble.fixed-index": return "n 個の配列の、いちばん右の位置は n − 1。";
                case "bubble.counts": return "1 回目のパスは n − 1 回比べ、次のパスから 1 回ずつ減る。早期終了形は、交換の無いパスで終わる。";
                case "bubble.origin-order": return "まず値を小さい順に並べる。同じ値は、もとの左右の順（a、b）のまま置く。";
                default: return "比べた結果で、2 つの場所がどう変わるかを書き出そう。";
            }
        }
    }
}
