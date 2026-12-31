using System.Collections.Generic;
using System.Linq;
using ILW.Assessment;
using ILW.Learning.Core;
using ILW.LearningUI;
using ILW.Lessons.Math.Sets;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace ILW.Tests.Play
{
    /// <summary>練習問題の共通部品。答え方ごとの解答の集め方・成績の数え方を、教材に依らず確かめる。</summary>
    public class ExercisePanelTests
    {
        /// <summary>答えを記録するだけの問題（正解は決め打ち）。</summary>
        private sealed class FakeExercise : IExercise
        {
            public FakeExercise(AnswerFormat format) { Format = format; }
            public string KindId => Format.ToString();
            public int Seed => 1;
            public string Prompt => "問題 " + Format;
            public AnswerFormat Format { get; }
            public IReadOnlyList<ExerciseChoice> Choices =>
                Format == AnswerFormat.SingleChoice || Format == AnswerFormat.MultipleChoice
                    ? new[] { new ExerciseChoice("a", "A"), new ExerciseChoice("b", "B"), new ExerciseChoice("c", "C") }
                    : new ExerciseChoice[0];
            public int MatrixSize => 3;
            public bool[,] InitialMatrix { get { var m = new bool[3, 3]; m[0, 1] = true; return m; } }
            public object Data => null;
            public Answer LastAnswer;
            public GradeResult Grade(Answer answer)
            {
                LastAnswer = answer;
                var correct = answer.Format == AnswerFormat.Integer ? answer.Number == 7
                    : answer.Format == AnswerFormat.Matrix ? answer.ToMatrix()[2, 0]
                    : answer.ChoiceIds.SequenceEqual(new[] { "b" });
                return new GradeResult(correct, correct ? "正解" : "不正解", null);
            }
        }

        private sealed class FakeAssessable : IAssessable
        {
            public readonly Dictionary<string, FakeExercise> Made = new Dictionary<string, FakeExercise>();
            public IReadOnlyList<ExerciseKind> ExerciseKinds =>
                new[] { AnswerFormat.MultipleChoice, AnswerFormat.SingleChoice, AnswerFormat.Integer, AnswerFormat.Matrix }
                    .Select(f => new ExerciseKind(f.ToString(), f.ToString(), "")).ToList();
            public IExercise CreateExercise(string kindId, int seed)
            {
                var e = new FakeExercise((AnswerFormat)System.Enum.Parse(typeof(AnswerFormat), kindId));
                Made[kindId] = e;
                return e;
            }
        }

        private GameObject root;
        private ExercisePanel panel;
        private FakeAssessable assessable;
        private UnsavedExerciseProgress progress;
        private int draws;
        private int graded;

        [SetUp]
        public void Make()
        {
            draws = 0;
            graded = 0;
            var canvas = UiKit.CreateCanvas("PanelTest", 50);
            root = canvas.gameObject;
            var left = UiKit.CreateRect("Left", canvas.transform, Vector2.zero, new Vector2(0.5f, 1f), Vector2.zero, Vector2.zero);
            var right = UiKit.CreateRect("Right", canvas.transform, new Vector2(0.5f, 0f), Vector2.one, Vector2.zero, Vector2.zero);
            UiKit.MakeColumn(left);
            UiKit.MakeColumn(right);
            var session = new LessonSession(new BinaryRelationLesson(), ILW.Learning.Core.Data.LessonDefinitionParser.Parse(Resources.Load<TextAsset>("Lessons/" + BinaryRelationLesson.IdText).text, BinaryRelationLesson.IdText), new LessonContext());
            progress = new UnsavedExerciseProgress();
            var ctx = new LessonViewContext(session, left, right, root.transform, _ => { }, progress);
            assessable = new FakeAssessable();
            panel = new ExercisePanel(ctx, assessable, new ExerciseHooks
            {
                MatrixLabels = _ => new[] { "x", "y", "z" },
                PaintCell = (e, m, cell, a, b) => UiKit.SetButtonText(cell, m[a, b] ? "1" : "0"),
                Draw = (e, m) => draws++,
                CellEnabled = (e, a, b) => a != b,
                Graded = _ => graded++,
            });
            panel.BuildLeft(left);
            panel.BuildRight(right);
        }

        [TearDown]
        public void Clean() => Object.DestroyImmediate(root);

        [Test]
        public void 一つ選ぶ問題では選び直しになり_複数選ぶ問題では付け外しになる()
        {
            panel.Start("SingleChoice", 1);
            panel.ToggleChoice("a");
            panel.ToggleChoice("b");
            CollectionAssert.AreEquivalent(new[] { "b" }, panel.Selected);
            panel.ToggleChoice("b");
            CollectionAssert.IsEmpty(panel.Selected, "同じものを押すと外れる");

            panel.Start("MultipleChoice", 1);
            panel.ToggleChoice("a");
            panel.ToggleChoice("c");
            CollectionAssert.AreEquivalent(new[] { "a", "c" }, panel.Selected);
        }

        [Test]
        public void 成績は1問につき最初の答え合わせだけ数え_演出と結果を出す()
        {
            panel.Start("SingleChoice", 1);
            panel.ToggleChoice("a");
            panel.Check();
            Assert.IsFalse(panel.LastGrade.Correct);
            panel.ToggleChoice("b");
            Assert.IsNull(panel.LastGrade, "解答を変えたら前の結果は消える");
            panel.Check();
            Assert.IsTrue(panel.LastGrade.Correct);
            Assert.AreEqual(new ILW.Save.ExerciseScore(1, 0), progress.Score("SingleChoice"));
            Assert.AreEqual(2, graded);
            StringAssert.Contains("正解 0 / 1", panel.ScoreText);
            StringAssert.Contains("正解", panel.FeedbackText);
        }

        [Test]
        public void 一つ選ぶ問題は_選ばずに答え合わせしても採点も成績の記録もしない()
        {
            panel.Start("SingleChoice", 1);
            panel.Check();
            Assert.IsNull(panel.LastGrade);
            Assert.AreEqual(0, graded);
            Assert.AreEqual(new ILW.Save.ExerciseScore(0, 0), progress.Score("SingleChoice"));
            StringAssert.Contains("まだ選んでいない", panel.FeedbackText);
            panel.ToggleChoice("b");
            panel.Check();
            Assert.AreEqual(new ILW.Save.ExerciseScore(1, 1), progress.Score("SingleChoice"), "選び直した答えが 1 回目になる");
        }

        [Test]
        public void 数の答えは範囲に収め_数で答えられないも選べる()
        {
            panel.Start("Integer", 1);
            for (var i = 0; i < 7; i++) panel.SetNumber(panel.Number + 1);
            panel.Check();
            Assert.IsTrue(panel.LastGrade.Correct);
            panel.SetNumber(-5);
            Assert.AreEqual(0, panel.Number);
            panel.SetNumber(1000);
            Assert.AreEqual(ExercisePanel.MaxNumber, panel.Number);
            panel.SetNoNumber(true);
            panel.Check();
            Assert.IsNull(assessable.Made["Integer"].LastAnswer.Number);
        }

        [Test]
        public void 表の問題は最初の表から始まり_押せないマスは押せず_解答を戻すと最初に戻る()
        {
            panel.Start("Matrix", 1);
            Assert.IsTrue(panel.Marks[0, 1], "最初の表");
            Assert.IsFalse(panel.Cell(1, 1).interactable, "教材が押せないとしたマス");
            Assert.IsTrue(panel.Cell(2, 0).interactable);
            panel.Cell(2, 0).onClick.Invoke();
            Assert.AreEqual("1", panel.Cell(2, 0).GetComponentInChildren<Text>().text, "塗り直す");
            panel.Check();
            Assert.IsTrue(panel.LastGrade.Correct);
            Assert.Greater(draws, 0, "図を描き直す");
            panel.ResetAnswer();
            Assert.IsFalse(panel.Marks[2, 0]);
            Assert.IsTrue(panel.Marks[0, 1]);
        }

        [Test]
        public void 表以外の問題では表は押せない()
        {
            panel.Start("SingleChoice", 1);
            Assert.IsFalse(panel.Cell(2, 0).interactable);
        }
    }
}
