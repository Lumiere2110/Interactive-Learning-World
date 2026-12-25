using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Assessment;
using ILW.Experiments;
using ILW.Learning.Core;
using ILW.Sketches;
using NUnit.Framework;

namespace ILW.Tests.Pure.Learning
{
    /// <summary>図を純C#で決める教材（SketchLesson）すべてに共通の決まり。教材を足すと自動で対象になる。</summary>
    public class SketchLessonTests
    {
        private static IEnumerable<string> Names() => LabLessonTests.Types().Where(t => typeof(SketchLesson).IsAssignableFrom(t)).Select(t => t.Name);

        private static SketchLesson Load(string name)
        {
            var l = (SketchLesson)Activator.CreateInstance(LabLessonTests.Types().Single(t => t.Name == name));
            LabLessonTests.Prepare(l);
            return l;
        }

        private static Sketch Drawn(SketchLesson l, object result, bool answers) { var s = new Sketch(); l.Draw(s, result, answers); return s; }

        /// <summary>部品が黒板（横 ±2.75、縦 ±2.05）に収まる。文字の幅は描くときに縮むので、上限の幅で調べる。</summary>
        private static void Inside(Sketch s, string where)
        {
            foreach (var i in s.Items)
                foreach (var (x, y) in i.Points)
                {
                    double w = 0, h = 0;
                    if (i.Kind == SketchKind.Box || i.Kind == SketchKind.Frame) { w = i.Width / 2; h = i.Height / 2; }
                    if (i.Kind == SketchKind.Disc || i.Kind == SketchKind.Ring) w = h = i.Width;
                    if (i.Kind == SketchKind.Text)
                    {
                        h = i.Height / 2;
                        // 全角 1、半角 0.6 として見積もった幅
                        var wide = i.Text.Split('\n').Max(t => t.Sum(c => c < 128 ? 0.6 : 1)) * i.Height * 0.95;
                        w = i.Width > 0 ? System.Math.Min(i.Width, wide) : wide;
                        Assert.LessOrEqual(i.Align < 0 ? x + w : i.Align > 0 ? x : x + w / 2, 2.86, where + " 文字「" + i.Text + "」の右");
                        Assert.GreaterOrEqual(i.Align < 0 ? x : i.Align > 0 ? x - w : x - w / 2, -2.86, where + " 文字「" + i.Text + "」の左");
                        w = 0;
                    }
                    Assert.LessOrEqual(System.Math.Abs(x) + w, 2.8, where + " " + i.Kind + " " + i.Name + " の横");
                    Assert.LessOrEqual(System.Math.Abs(y) + h, 2.12, where + " " + i.Kind + " " + i.Name + "「" + i.Text + "」の縦");
                }
        }

        [Test]
        public void 図は_よく使う設定でも乱数の設定でも黒板に収まり_描けない文字が無い([ValueSource(nameof(Names))] string name)
        {
            var l = Load(name);
            var rng = new SeededRandom(7);
            var all = l.Presets.Select(p => p.Values).ToList();
            foreach (var p in l.Presets)
                for (var k = 0; k < 40; k++)
                {
                    var v = p.Values.ToDictionary(x => x.Key, x => x.Value);
                    foreach (var f in l.Fields) if (f.Id != "mode" && rng.Next(0, 3) == 0) v[f.Id] = rng.Next(f.Min, f.Max + 1);
                    if (l.TrySetAll(v).Accepted) all.Add(v);
                }
            foreach (var v in all)
            {
                l.TrySetAll(v);
                var r = l.CurrentSnapshot.Result;
                var where = l.Id + " " + string.Join(" ", v.Where(x => l.Uses(x.Key, v)).Select(x => x.Key + "=" + x.Value));
                foreach (var answers in new[] { true, false })
                {
                    var s = Drawn(l, r, answers);
                    Assert.Greater(s.Items.Count, 5, where);
                    Inside(s, where);
                    foreach (var i in s.Items.Where(i => i.Kind == SketchKind.Text)) foreach (var bad in new[] { "NaN", "Infinity", "∞", "{", "}" }) Assert.IsFalse(i.Text.Contains(bad), where + " " + i.Text);
                }
                foreach (var t in new[] { l.ResultText(r) }.Concat(l.CurrentSnapshot.Steps.Select(x => x.Title + x.Detail))) foreach (var bad in new[] { "NaN", "Infinity", "∞", "{", "}" }) Assert.IsFalse(t.Contains(bad), where + " " + t);
                foreach (var g in l.Plots(r)) foreach (var m in g.Markers) Assert.IsTrue(g.Visible(m), where + " " + g.Title);
            }
        }

        [Test]
        public void 予測を考えている間は_答えが決まる所を伏せる([ValueSource(nameof(Names))] string name)
        {
            var l = Load(name);
            foreach (var p in l.Presets)
            {
                l.TrySetAll(p.Values);
                var r = l.CurrentSnapshot.Result;
                string Show(Sketch s) => string.Join("|", s.Items.Select(i => i.Kind + i.Text + i.Tone + string.Join(",", i.Points)));
                Assert.AreNotEqual(Show(Drawn(l, r, true)), Show(Drawn(l, r, false)), l.Id + " " + p.Id);
            }
        }

        [Test]
        public void グラフの線は_枠の外で切れ_枠の上まではつながる()
        {
            var s = new Sketch();
            var c = s.Chart(0, 0, 2, 1, -1, 1, 0, 1);
            c.Curve(x => 4 * x * x, Tone.Ink, count: 200);
            var line = s.Items.Single(i => i.Kind == SketchKind.Path);
            Assert.AreEqual(1, line.Points[0].y, 1e-9); Assert.AreEqual(1, line.Points[line.Points.Count - 1].y, 1e-9);
            Assert.AreEqual(0.5, line.Points[0].x, 0.01);
            s = new Sketch();
            s.Chart(0, 0, 2, 1, -1, 1, -1, 1).Curve(x => x < 0 ? -1 / 2.0 : x > 0 ? 1 / 2.0 : double.NaN, Tone.Ink, count: 200);
            Assert.AreEqual(2, s.Items.Count(i => i.Kind == SketchKind.Path), "値の無い点で線が切れる");
        }
    }
}
