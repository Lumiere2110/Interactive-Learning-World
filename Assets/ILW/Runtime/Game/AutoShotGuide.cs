using System;
using System.Collections;
using System.Linq;
using ILW.Learning.Core;
using ILW.Learning.Core.Guided;
using ILW.LearningUI.Guided;
using ILW.Save;
using UnityEngine;
using UnityEngine.UI;

namespace ILW.Game
{
    /// <summary>ガイド授業の撮影（-ilw-autoshot-part guide）。バブルソートは全段階、ほかの 2 教材は回帰の確認用に最初の画面。</summary>
    internal static class AutoShotGuide
    {
        private static GuidedLessonCoordinator Guide => UnityEngine.Object.FindAnyObjectByType<GuidedLessonCoordinator>();
        private static Button Find(string name) => Guide?.GetComponentsInChildren<Button>().FirstOrDefault(b => b.name == name);

        private static void Press(string name)
        {
            var b = Find(name);
            if (b != null && b.interactable) b.onClick.Invoke();
            else Debug.LogWarning("[ILW] AutoShot: ガイドのボタン " + name + " が無い");
        }

        private static void Open(Func<string, Button> find)
        {
            var b = find("PilotNewRun") ?? find("PilotResume");
            if (b != null) b.onClick.Invoke();
            else Debug.LogWarning("[ILW] AutoShot: ガイド授業の入口が無い");
        }

        private static IEnumerator Wait(float s)
        {
            var end = Time.realtimeSinceStartup + s;
            while (Time.realtimeSinceStartup < end) yield return null;
        }

        /// <summary>動きが終わるまで待つ（30 秒で諦める）。</summary>
        private static IEnumerator Settle()
        {
            var end = Time.realtimeSinceStartup + 30f;
            while (Time.realtimeSinceStartup < end && Guide != null && Guide.Error == null &&
                   (Guide.State.Frame.PendingConditions & LearningCondition.AnimationCompleted) != 0) yield return null;
            yield return Wait(0.3f);
        }

        // 撮影のための回答。採点の正しさはテストで確かめる
        private static void Answer(bool correct)
        {
            var s = Guide.State; var q = s.Question.InstanceId; var t = s.Frame.Token;
            Guide.Receive(s.Frame.Phase == LearningPhase.Predict ? LearningFlowSignal.Prediction(t, q, correct) : LearningFlowSignal.Answer(t, q, correct));
        }

        /// <summary>成績の書込みが途中で止まった状態を作り、再開のボタンと、押した後の画面を撮る。撮影用の記録だけを使う。</summary>
        private static IEnumerator Unresolved(string id, string name, Func<string, Button> find, Func<string, IEnumerator> shot)
        {
            var store = new MemoryGuidedProgressStore();
            new GuidedProgressJournal(store).RecordFirst(
                new LearningAssessmentKey(LessonId.Parse(id), Guid.NewGuid(), "step", "group", LearningPhase.Check),
                () => throw new InvalidOperationException("撮影用の中断"));
            GuidedPilotHost.StoreFactory = () => store;
            try
            {
                find("PilotResume")?.onClick.Invoke();
                yield return Wait(0.3f);
                yield return shot("r_" + name + "_offer");
                var b = find("PilotAcknowledge");
                if (b != null) b.onClick.Invoke();
                else Debug.LogWarning("[ILW] AutoShot: 再開のボタンが無い " + id);
                yield return Wait(0.3f);
                if (Guide == null) { Debug.LogError("[ILW] AutoShot: 再開できない " + id); yield break; }
                yield return shot("r_" + name + "_resumed");
                Guide.RequestClose();
                yield return Wait(0.2f);
            }
            finally { GuidedPilotHost.StoreFactory = null; }
        }

        public static IEnumerator Bubble(GameBootstrap lab, Func<string, IEnumerator> shot)
        {
            lab.OpenAlgorithm(LessonId.Parse("info.sort.bubble"));
            yield return Wait(0.5f);
            yield return Unresolved("info.sort.bubble", "bubble", lab.AlgoPanel.FindButton, shot);
            Open(lab.AlgoPanel.FindButton);
            yield return Wait(0.3f);
            if (Guide == null) { Debug.LogError("[ILW] AutoShot: ガイド授業を開けない"); yield break; }
            var n = 0;
            IEnumerator Take(string name) => shot("g" + (++n).ToString("00") + "_" + name);
            yield return Take("compare_predict");
            Answer(true);
            yield return null;
            Press("GuideNext"); yield return null;
            Press("ApplyOperation"); yield return Settle();
            yield return Take("compare_done");
            Press("GuideNext"); yield return null; Press("GuideNext"); yield return null;
            yield return Take("swap_before");
            Press("ApplyOperation");
            yield return Wait(1.05f);
            yield return Take("swap_moving");
            yield return Settle();
            Press("GuideNext"); yield return Wait(0.2f);
            yield return Take("swap_reveal");
            Press("GuideNext"); yield return null;
            Press("Pick_1"); Press("Hint"); yield return Wait(0.2f);
            yield return Take("swap_check");
            Answer(true); yield return null;
            Press("GuideNext"); yield return null;
            Answer(true); yield return null;
            Press("GuideNext"); yield return null; Press("ApplyOperation"); yield return Settle();
            Press("GuideNext"); yield return Wait(0.2f);
            yield return Take("keep_reveal");
            Press("GuideNext"); yield return null;
            Press("JudgeChoice1"); yield return Wait(0.2f);
            yield return Take("judge_wrong");
            Press("JudgeChoice0"); yield return Wait(0.3f);
            yield return Take("judge_moving");
            Press("JudgeChoice0"); yield return Settle();
            Press("GuideNext"); yield return Wait(0.7f);
            yield return Take("pass_reveal");
            Press("GuideNext"); yield return null; Answer(true); yield return null;
            Press("GuideNext"); yield return null; Press("ApplyOperation"); yield return Settle();
            Press("GuideNext"); yield return Wait(0.2f);
            yield return Take("early_reveal");
            Press("GuideNext"); yield return null;
            Press("CountUp_0"); yield return Wait(0.2f);
            yield return Take("early_check");
            Answer(true); yield return null;
            Press("GuideNext"); yield return Wait(0.2f);
            yield return Take("stable_predict");
            Answer(true); yield return null;
            Press("GuideNext"); yield return null; Press("ApplyOperation"); yield return Settle();
            Press("GuideNext"); yield return Wait(0.2f);
            yield return Take("stable_reveal");
            Press("GuideNext"); yield return null; Press("ApplyOperation"); yield return Settle();
            Press("GuideNext"); yield return null; Press("CostCase_Sorted"); yield return Wait(0.2f);
            yield return Take("cost_reveal");
            foreach (var s in Guide.GetComponentsInChildren<ScrollRect>()) s.verticalNormalizedPosition = 0f;
            yield return Wait(0.2f);
            yield return Take("cost_reveal_bottom");
            Press("GuideNext"); yield return null; Answer(true); yield return null;
            foreach (var name in new[] { "final_next", "final_stable", "final_cost" })
            {
                Press("GuideNext"); yield return Wait(0.2f);
                yield return Take(name);
                Answer(false); yield return Wait(0.2f);
                yield return Take(name + "_remedy");
                Press("GuideRetry"); yield return Wait(0.2f);
                Answer(true); yield return Wait(0.2f);
            }
            yield return Take("final_answered");
            Press("GuideNext"); yield return Wait(0.2f);
            yield return Take("finished");
            Press("GuideFreeMode"); yield return null;
            for (var k = 0; k < 6; k++) { Press("FreeTrace2"); yield return Wait(0.1f); }
            yield return Wait(0.6f);
            yield return Take("free");
            Press("GuideRestore"); yield return null; Press("GuideBlackboard"); yield return Wait(0.2f);
            yield return Take("blackboard");
            if (Guide.Error != null) Debug.LogError("[ILW] AutoShot: ガイドのエラー " + Guide.Error);
            Guide.RequestClose();
            yield return Wait(0.3f);
            yield return Take("closed");
            lab.CloseLesson();
            yield return null;
        }

        /// <summary>
        /// 1 つの教材を最初から最後まで進め、全ステップの全段階を撮る（-ilw-autoshot-part guide-all）。
        /// 各段階はシミュレーター形式、結果の段階は黒板形式でも撮る。後半のステップは自動進行で進める。
        /// </summary>
        private static IEnumerator Walk(string name, Func<string, Button> find, Func<string, IEnumerator> shot)
        {
            Open(find);
            yield return Wait(0.3f);
            if (Guide == null) { Debug.LogError("[ILW] AutoShot: ガイド授業を開けない " + name); yield break; }
            Press("GuideSpeedFast");
            var seen = new System.Collections.Generic.HashSet<string>();
            var steps = new System.Collections.Generic.List<string>();
            string last = null;
            var auto = false;
            var limit = Time.realtimeSinceStartup + 300f;
            while (Guide.State.Status != LearningRunStatus.Finished && Time.realtimeSinceStartup < limit && Guide.Error == null)
            {
                var s = Guide.State;
                var f = s.Frame;
                if (!steps.Contains(f.StepId)) steps.Add(f.StepId);
                if (!auto && steps.Count == 5) { auto = true; Press("GuideAuto"); }
                var wait = f.PendingConditions;
                var key = name + "_" + steps.Count.ToString("00") + "_" + f.PhaseIndex + "_" + f.Phase.ToString().ToLowerInvariant();
                if (key != last && seen.Add(key))
                {
                    last = key;
                    yield return Wait(0.1f);
                    yield return shot(key);
                    if (f.Phase == LearningPhase.Reveal)
                    {
                        Press("GuideBlackboard"); yield return Wait(0.1f);
                        yield return shot(key + "_board");
                        Press("GuideSimulator"); yield return Wait(0.1f);
                    }
                    continue; // 撮る間に自動進行で進んでいることがある
                }
                if ((wait & LearningCondition.AcceptedOperation) != 0)
                {
                    if (Find("ApplyOperation") != null) Press("ApplyOperation");
                    else
                    {
                        var before = f.Token;
                        Press("JudgeChoice0"); yield return Wait(0.1f);
                        if (Guide.State.Frame.Token.Equals(before)) Press("JudgeChoice1");
                    }
                }
                else if ((wait & (LearningCondition.PredictionSubmitted | LearningCondition.AnswerSubmitted)) != 0 && s.Question != null) Answer(true);
                else if (s.Status == LearningRunStatus.Completed && s.Pacing == PacingMode.Manual) Press("GuideNext");
                yield return Wait(0.05f);
            }
            yield return Wait(0.2f);
            yield return shot(name + "_end");
            if (Guide.State.Status != LearningRunStatus.Finished || Guide.Error != null)
                Debug.LogError("[ILW] AutoShot: " + name + " を最後まで進められない " + Guide.State.Frame.StepId + " " + Guide.Error);
            else Debug.Log("[ILW] AutoShot: ガイドの全ステップ " + name + " " + steps.Count);
            Guide.RequestClose();
            yield return Wait(0.2f);
        }

        public static IEnumerator WalkLesson(GameBootstrap game, string id, string name, Func<string, IEnumerator> shot)
        {
            game.OpenLesson(LessonId.Parse(id));
            yield return Wait(0.4f);
            yield return Walk(name, game.LessonPanel.FindButton, shot);
            game.CloseLesson();
            yield return null;
        }

        public static IEnumerator WalkBubble(GameBootstrap lab, Func<string, IEnumerator> shot)
        {
            lab.OpenAlgorithm(LessonId.Parse("info.sort.bubble"));
            yield return Wait(0.4f);
            yield return Walk("bubble", lab.AlgoPanel.FindButton, shot);
            lab.CloseLesson();
            yield return null;
        }

        public static IEnumerator Other(GameBootstrap game, string id, string name, Func<string, IEnumerator> shot)
        {
            game.OpenLesson(LessonId.Parse(id));
            yield return Wait(0.5f);
            yield return Unresolved(id, name, game.LessonPanel.FindButton, shot);
            Open(game.LessonPanel.FindButton);
            yield return Wait(0.3f);
            if (Guide == null) { Debug.LogError("[ILW] AutoShot: ガイド授業を開けない " + id); yield break; }
            yield return shot("h_" + name + "_1");
            if (Find("ApplyOperation") != null) { Press("ApplyOperation"); yield return Settle(); }
            else if (Guide.State.Question != null) { Answer(true); yield return Wait(0.2f); }
            yield return shot("h_" + name + "_2");
            Guide.RequestClose();
            yield return Wait(0.2f);
            game.CloseLesson();
            yield return null;
        }
    }
}
