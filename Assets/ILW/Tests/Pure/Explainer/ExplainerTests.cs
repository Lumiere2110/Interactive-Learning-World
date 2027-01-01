using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ILW.Explainer;
using ILW.Learning.Core;
using ILW.Lessons.Math.Sets;
using ILW.Models.Math.Sets;
using ILW.Tests.Pure.Architecture;
using NUnit.Framework;

namespace ILW.Tests.Pure.Explainer
{
    public class ExplainerTests
    {
        // ---- 教材データ ----

        // 場面 2 つ、字幕 3 つ：0〜2、2〜5、5〜9 秒
        private const string Sample = @"{""lesson"": ""math.test.sample"", ""title"": ""見本"", ""scenes"": [
          {""id"": ""a"", ""title"": ""場面 A"", ""state"": {""x"": ""1""}, ""cues"": [
            {""caption"": ""x は {x}"", ""seconds"": 2},
            {""caption"": ""x は {x}"", ""seconds"": 3, ""state"": {""x"": ""2""}, ""effects"": [
              {""kind"": ""highlight"", ""target"": ""t"", ""at"": 1, ""seconds"": 1}, {""kind"": ""reveal"", ""target"": ""t"", ""at"": 2}]}]},
          {""id"": ""b"", ""title"": ""場面 B"", ""cues"": [{""caption"": ""終わり"", ""seconds"": 4}]}]}";

        /// <summary>受け取った state をそのまま値にする計算（再生の仕組みだけを調べる）。</summary>
        private sealed class EchoSource : IExplainerModelSource
        {
            public int Calls;
            public ExplainerFrame Evaluate(IReadOnlyDictionary<string, string> state)
            {
                Calls++;
                if (state.ContainsKey("bad")) throw new FormatException("bad は使えない");
                return new ExplainerFrame(state, state, new Dictionary<string, IReadOnlyList<ExplainerEffectKind>>
                {
                    ["t"] = new[] { ExplainerEffectKind.Highlight, ExplainerEffectKind.Reveal }, ["h"] = new[] { ExplainerEffectKind.Highlight },
                });
            }
        }

        private static ExplainerPlayer Player(string json = Sample) =>
            new ExplainerPlayer(ExplainerTimeline.Build(ExplainerDefinitionParser.Parse(json, "test"), new EchoSource()));

        private static IReadOnlyList<string> Problems(string json)
        {
            try { Player(json); return Array.Empty<string>(); }
            catch (LessonDataException e) { return e.Problems; }
        }

        [Test]
        public void 場面の状態に字幕の状態を重ね_計算した値が字幕に入る()
        {
            var t = Player().Timeline;
            CollectionAssert.AreEqual(new[] { "x は 1", "x は 2", "終わり" }, t.Steps.Select(s => s.Caption));
            CollectionAssert.AreEqual(new[] { 0.0, 2.0, 5.0 }, t.Steps.Select(s => s.Start));
            CollectionAssert.AreEqual(new[] { 0, 0, 1 }, t.Steps.Select(s => s.Scene));
            Assert.AreEqual(9, t.Duration);
        }

        [Test]
        public void 秒数が無ければ字幕の長さから決める()
        {
            Assert.AreEqual(3.0, ExplainerTimeline.ReadingSeconds("短い"));
            Assert.AreEqual(1.5 + 70 / 7.0, ExplainerTimeline.ReadingSeconds(new string('あ', 70)), 1e-9);
        }

        [Test]
        public void データの不備は全部まとめて報告する()
        {
            var p = Problems(Sample.Replace(@"""title"": ""見本""", @"""titel"": ""見本""").Replace(@"""kind"": ""reveal""", @"""kind"": ""spin""").Replace(@"""seconds"": 4", @"""seconds"": -1"));
            Assert.IsTrue(p.Any(x => x.Contains("titel")));
            Assert.IsTrue(p.Any(x => x.Contains("title は空でない")));
            Assert.IsTrue(p.Any(x => x.Contains("spin") && x.Contains("scenes[0].cues[1].effects[1]")));
            Assert.IsTrue(p.Any(x => x.Contains("seconds は 0 より大きく")));
            Assert.IsNotEmpty(Problems("{"));
            Assert.IsNotEmpty(Problems("[]"));
            Assert.IsNotEmpty(Problems(@"{""lesson"": ""math.test.sample"", ""title"": ""t"", ""scenes"": []}"));
            Assert.IsTrue(Problems(Sample.Replace(@"""id"": ""b""", @"""id"": ""a""")).Any(x => x.Contains("2 回")));
        }

        [Test]
        public void 計算と合わない字幕や演出は_再生の前に見つかる()
        {
            Assert.IsTrue(Problems(Sample.Replace("終わり", "{y}")).Any(x => x.Contains("{y}") && x.Contains("場面 b")), "値が無い名前");
            Assert.IsTrue(Problems(Sample.Replace(@"{""x"": ""2""}", @"{""bad"": ""2""}")).Any(x => x.Contains("bad は使えない")));
            Assert.IsTrue(Problems(Sample.Replace(@"""target"": ""t"", ""at"": 2", @"""target"": ""none"", ""at"": 2")).Any(x => x.Contains("none")));
            Assert.IsTrue(Problems(Sample.Replace(@"""target"": ""t"", ""at"": 2", @"""target"": ""h"", ""at"": 2")).Any(x => x.Contains("使えない")));
            Assert.IsTrue(Problems(Sample.Replace(@"""at"": 2", @"""at"": 3")).Any(x => x.Contains("先に")), "字幕が終わってから始まる演出");
        }

        // ---- 再生 ----

        [Test]
        public void 再生すると時刻どおりに字幕と場面が進み_終わりで止まる()
        {
            var p = Player();
            p.Tick(5);
            Assert.AreEqual(0, p.Position, "始めは止まっている");
            p.Play();
            p.Tick(1.5);
            Assert.AreEqual(0, p.Step.Index);
            p.Tick(0.5);
            Assert.AreEqual(1, p.Step.Index, "ちょうどの時刻で次の字幕");
            p.Tick(3.5);
            Assert.AreEqual("場面 B", p.Snapshot.SceneTitle);
            p.Tick(100);
            Assert.AreEqual(ExplainerStatus.Finished, p.Status);
            Assert.AreEqual(9, p.Position);
            Assert.AreEqual(2, p.Step.Index);
            p.Play();
            Assert.AreEqual(0, p.Position, "終わった後の再生は最初から");
            Assert.AreEqual(ExplainerStatus.Playing, p.Status);
        }

        [Test]
        public void 一時停止の間は進まない()
        {
            var p = Player();
            p.Play();
            p.Tick(1);
            p.Pause();
            p.Tick(10);
            Assert.AreEqual(1, p.Position);
            p.Play();
            p.Tick(0.5);
            Assert.AreEqual(1.5, p.Position);
        }

        [Test]
        public void 前後移動()
        {
            var p = Player();
            p.Previous();
            Assert.AreEqual(0, p.Position);
            p.Next();
            Assert.AreEqual(2, p.Position);
            Assert.AreEqual(ExplainerStatus.Paused, p.Status, "止まったまま移る");
            p.Play();
            p.Next();
            Assert.AreEqual(ExplainerStatus.Playing, p.Status, "再生中なら続ける");
            Assert.IsFalse(p.Snapshot.CanNext);
            p.Next();
            Assert.AreEqual(5, p.Position, "最後では動かない");
            p.Tick(100);
            p.Previous();
            Assert.AreEqual(2, p.Position);
            Assert.AreEqual(ExplainerStatus.Paused, p.Status);
            p.GoToScene(1);
            Assert.AreEqual(5, p.Position);
            Assert.Throws<ArgumentOutOfRangeException>(() => p.GoToScene(2));
            p.Seek(-3);
            Assert.AreEqual(0, p.Position);
            p.Seek(99);
            Assert.AreEqual(ExplainerStatus.Finished, p.Status);
            Assert.Throws<ArgumentOutOfRangeException>(() => p.Seek(double.NaN));
        }

        [Test]
        public void 繰り返し()
        {
            var p = Player();
            p.SetRepeat(ExplainerRepeat.Scene);
            p.Play();
            p.Tick(5.5);
            Assert.AreEqual(0.5, p.Position, 1e-9, "場面 A（5 秒）の頭へ");
            p.Tick(5 * 1000);
            Assert.AreEqual(0.5, p.Position, 1e-6, "長い時間でも場面の中");
            p.GoToScene(1);
            p.Tick(4.25);
            Assert.AreEqual(5.25, p.Position, 1e-9, "場面を移ると、その場面を繰り返す");
            p.SetRepeat(ExplainerRepeat.All);
            p.Tick(4);
            Assert.AreEqual(0.25, p.Position, 1e-9);
            p.SetRepeat(ExplainerRepeat.None);
            p.Tick(9);
            Assert.AreEqual(ExplainerStatus.Finished, p.Status);
        }

        [Test]
        public void 速さを変えても時刻と演出はずれない()
        {
            var p = Player();
            p.SetSpeed(2);
            p.Play();
            p.Tick(1.5);
            Assert.AreEqual(3, p.Position);
            Assert.AreEqual(1, p.Snapshot.ActiveEffects.Count, "演出も同じ時刻で決まる");
            p.SetSpeed(0.5);
            p.Tick(1);
            Assert.AreEqual(3.5, p.Position);
            Assert.Throws<ArgumentOutOfRangeException>(() => p.SetSpeed(3));
            Assert.Throws<ArgumentOutOfRangeException>(() => p.Tick(-1));
        }

        [Test]
        public void 演出は時刻だけで決まり_細かく進めても飛んでも同じ()
        {
            string Show(ExplainerSnapshot s) => s.Step.Index + ":" + string.Join(",", s.ActiveEffects.Select(e => e.Kind)) + "/" + s.PendingReveals.Count;
            foreach (var (time, expected) in new[] { (1.0, "0:/0"), (2.5, "1:/1"), (3.5, "1:Highlight/1"), (4.5, "1:Reveal/0"), (6.0, "2:/0") })
            {
                var jump = Player();
                jump.Seek(time);
                Assert.AreEqual(expected, Show(jump.Snapshot), time.ToString());
                var play = Player();
                play.Play();
                for (var i = 0; i < time * 64; i++) play.Tick(1 / 64.0);
                Assert.AreEqual(time, play.Position);
                Assert.AreEqual(expected, Show(play.Snapshot));
            }
        }

        [Test]
        public void 変化は操作1回につき1度だけ知らせ_計算は始めにだけ行う()
        {
            var source = new EchoSource();
            var p = new ExplainerPlayer(ExplainerTimeline.Build(ExplainerDefinitionParser.Parse(Sample, "test"), source));
            var n = 0;
            p.Changed += _ => n++;
            p.Play(); p.Play(); p.Tick(1); p.SetSpeed(1); p.SetSpeed(1.5); p.Next(); p.Pause(); p.Pause(); p.Tick(1);
            Assert.AreEqual(5, n, "再生・時間・速さ・次へ・停止");
            Assert.AreEqual(3, source.Calls, "字幕 3 つ分だけ");
        }

        // ---- 本物の教材データと計算 ----

        private static string Folder => Path.Combine(AsmdefCatalog.FindProjectRoot(), "Assets", "ILW", "Resources", "Explainers");

        private static ExplainerTimeline Real()
        {
            var path = Path.Combine(Folder, BinaryRelationLesson.IdText + ".json");
            return ExplainerTimeline.Build(ExplainerDefinitionParser.Parse(File.ReadAllText(path), path), new RelationExplainerSource());
        }

        [Test]
        public void 解説データのファイル名は教材IDで_教材がある()
        {
            var lessons = ILW.Tests.Pure.Learning.LessonTestData.AllIds().ToList();
            foreach (var f in Directory.GetFiles(Folder, "*.json"))
            {
                var d = ExplainerDefinitionParser.Parse(File.ReadAllText(f), f);
                Assert.AreEqual(Path.GetFileNameWithoutExtension(f), d.Lesson.Value);
                CollectionAssert.Contains(lessons, d.Lesson.Value);
            }
        }

        [Test]
        public void 関係の解説は計算した値を字幕に出す()
        {
            var t = Real();
            Assert.AreEqual(4, t.SceneTitles.Count);
            var captions = string.Join("\n", t.Steps.Select(s => s.Caption));
            StringAssert.Contains("(1, 2) (2, 3) があるのに、(1, 3) がありません", captions);
            StringAssert.Contains("中継点 1：足す対は無し", captions);
            StringAssert.Contains("中継点 2：(1, 3) を足します。対は 3 個から 4 個", captions);
            StringAssert.Contains("中継点 3：(1, 4) (2, 4) を足します", captions);
            StringAssert.Contains("中継点 4：足す対は無し", captions);
            StringAssert.Contains("足した対は 3 個、全部で 6 個", captions);
            StringAssert.Contains("矢印は 14 本", captions, "1〜6 の約数の個数の合計 1+2+2+3+2+4");
            StringAssert.Contains("残る線は 6 本", captions, "1-2 1-3 1-5 2-4 2-6 3-6");
            StringAssert.Contains("ここでは 4, 5, 6", captions);
            Assert.Less(t.Duration, 180, "長すぎない");
        }

        [Test]
        public void 関係の状態の書き間違いは理由を付けて断る()
        {
            var source = new RelationExplainerSource();
            foreach (var (bad, reason) in new[]
                     {
                         ("size=9", "1〜8"), ("preset=leq", "size"), ("size=4 preset=custom", "custom"), ("size=4 preset=leq pairs=1-2", "一方"), ("size=3 pairs=1-4", "1〜3"),
                         ("size=3 pairs=12", "1-2 のように"), ("size=4 show=map", "map"), ("size=4 property=Nice", "Nice"), ("size=4 show=closure property=Transitive", "property"),
                         ("size=4 step=1", "step"), ("size=4 show=closure step=5", "1〜4"), ("size=4 preset=lt show=hasse", "半順序ではない"), ("size=4 color=red", "color"),
                     })
            {
                var state = bad.Split(' ').Select(x => x.Split('=')).ToDictionary(x => x[0], x => x[1]);
                StringAssert.Contains(reason, Assert.Throws<FormatException>(() => source.Evaluate(state), bad).Message);
            }
            // 成り立つ性質には反例の値も対象も無い（「反例がある」と書いた字幕は読み込めない）
            var holds = source.Evaluate(new Dictionary<string, string> { ["size"] = "4", ["preset"] = "lt", ["property"] = "Transitive" });
            Assert.IsFalse(holds.Values.ContainsKey("missing"));
            Assert.IsFalse(holds.Targets.ContainsKey("counterexample"));
        }

        [Test]
        public void 演出の対象は計算結果と一致する()
        {
            var step = Real().Steps.Single(s => s.Caption.StartsWith("中継点 3", StringComparison.Ordinal));
            var m = (RelationExplainerModel)step.Frame.Model;
            CollectionAssert.AreEquivalent(m.Result.TransitiveSteps[2].Added, m.Targets["added"].Pairs);
            CollectionAssert.AreEquivalent(new[] { m.Result.TransitiveSteps[2].Via }, m.Targets["via"].Elements);
            foreach (var s in Real().Steps)
                CollectionAssert.AreEquivalent(s.Frame.Targets.Keys, ((RelationExplainerModel)s.Frame.Model).Targets.Keys, "舞台が引ける名前と同じ");
        }

        // ---- 独立 ----

        [Test]
        public void 再生の仕組みは成績と保存を参照できない()
        {
            var asm = AsmdefCatalog.LoadAll().Single(a => a.Name == "ILW.Explainer");
            CollectionAssert.AreEqual(new[] { "ILW.Learning.Core" }, asm.References);
            Assert.IsTrue(asm.NoEngineReferences);
            // 画面側も、成績・履歴・ガイド授業の型を使わない
            var ui = Path.Combine(AsmdefCatalog.FindProjectRoot(), "Assets", "ILW", "Runtime", "LearningUI", "Explainer");
            foreach (var f in Directory.GetFiles(ui, "*.cs"))
                foreach (var word in new[] { "ILW.Save", "ILW.Study", "ILW.Assessment", "IExerciseProgress", "LessonSession", "Guided" })
                    StringAssert.DoesNotContain(word, File.ReadAllText(f), Path.GetFileName(f));
        }
    }
}
