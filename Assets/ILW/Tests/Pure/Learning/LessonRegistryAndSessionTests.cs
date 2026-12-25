using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ILW.Learning.Core;
using ILW.Learning.Core.Data;
using ILW.Lessons.Math.Sets;
using NUnit.Framework;

namespace ILW.Tests.Pure.Learning
{
    /// <summary>パラメータを持たない最小の教材（共通基盤が「機能を強制しない」ことの確認用）。</summary>
    internal sealed class FakeLesson : ILessonModule
    {
        public static readonly LessonId FakeId = LessonId.Parse("math.test.sample");
        public readonly List<string> Calls = new List<string>();
        private int version;

        public LessonId Id => FakeId;
        public void Initialize(LessonContext context) => Calls.Add("Initialize");
        public void Load(LessonDefinition definition) { Calls.Add("Load"); version = 1; }
        public LessonSnapshot CurrentSnapshot => new LessonSnapshot(version, new Dictionary<string, ParameterValue>(), "結果");
        public void ResetToInitial() { Calls.Add("Reset"); version++; }
        public void Shutdown() => Calls.Add("Shutdown");
    }

    public class LessonRegistryTests
    {
        [Test]
        public void 属性の付いた教材をアセンブリから見つける()
        {
            var reg = new LessonRegistry();
            // Unity では教材ごとに別アセンブリ、dotnet test では1つにまとめてコンパイルされるので、数はアセンブリの中身から数える
            var asm = typeof(BinaryRelationLesson).Assembly;
            var expected = asm.GetTypes().Count(t => t.GetCustomAttributes(typeof(LessonAttribute), false).Length > 0);
            Assert.AreEqual(expected, reg.RegisterFromAssembly(asm));
            CollectionAssert.Contains(reg.Ids, LessonId.Parse(BinaryRelationLesson.IdText));
            Assert.IsInstanceOf<BinaryRelationLesson>(reg.Create(LessonId.Parse(BinaryRelationLesson.IdText)));
        }

        [Test]
        public void 作るたびに別のインスタンス()
        {
            var reg = new LessonRegistry();
            reg.RegisterFromAssembly(typeof(BinaryRelationLesson).Assembly);
            var id = LessonId.Parse(BinaryRelationLesson.IdText);
            Assert.AreNotSame(reg.Create(id), reg.Create(id));
        }

        [Test]
        public void 重複登録_未登録_ID食い違いは例外()
        {
            var reg = new LessonRegistry();
            reg.Register(FakeLesson.FakeId, () => new FakeLesson());
            Assert.Throws<InvalidOperationException>(() => reg.Register(FakeLesson.FakeId, () => new FakeLesson()));
            Assert.Throws<KeyNotFoundException>(() => reg.Create(LessonId.Parse("math.none.none")));
            var other = LessonId.Parse("math.test.other");
            reg.Register(other, () => new FakeLesson());
            Assert.Throws<InvalidOperationException>(() => reg.Create(other), "登録IDと教材のIdが違う");
            Assert.Throws<ArgumentNullException>(() => reg.Register(LessonId.Parse("math.test.x"), null));
        }
    }

    public class LessonSessionTests
    {
        private static LessonDefinition FakeDefinition() =>
            LessonDefinitionParser.Parse(LessonDefinitionTests.Minimal, "minimal");

        [Test]
        public void ライフサイクルを正しい順で呼ぶ()
        {
            var fake = new FakeLesson();
            var s = new LessonSession(fake, FakeDefinition(), new LessonContext());
            s.Reset();
            s.End();
            s.End(); // 2回目は何もしない
            CollectionAssert.AreEqual(new[] { "Initialize", "Load", "Reset", "Shutdown" }, fake.Calls);
        }

        [Test]
        public void パラメータの無い教材にも使える_機能を強制しない()
        {
            var s = new LessonSession(new FakeLesson(), FakeDefinition(), new LessonContext());
            Assert.IsFalse(s.Supports<IParameterizable>());
            CollectionAssert.IsEmpty(s.Parameters);
            var r = s.SetParameter("n", ParameterValue.Integer(1));
            Assert.IsFalse(r.Accepted);
            StringAssert.Contains("パラメータが無い", r.Reason);
            Assert.AreEqual("結果", s.Snapshot.Result);
        }

        [Test]
        public void 終了後の操作は例外()
        {
            var s = new LessonSession(new FakeLesson(), FakeDefinition(), new LessonContext());
            s.End();
            Assert.IsTrue(s.IsEnded);
            Assert.Throws<InvalidOperationException>(() => { var _ = s.Snapshot; });
            Assert.Throws<InvalidOperationException>(() => s.Reset());
            Assert.Throws<InvalidOperationException>(() => s.SetParameter("n", ParameterValue.Integer(1)));
        }

        [Test]
        public void データのIDが教材と違えば始めない()
        {
            var json = LessonDefinitionTests.Minimal.Replace("math.test.sample", "math.test.other");
            var def = LessonDefinitionParser.Parse(json, "other");
            var fake = new FakeLesson();
            Assert.Throws<LessonDataException>(() => new LessonSession(fake, def, new LessonContext()));
            CollectionAssert.IsEmpty(fake.Calls, "教材は初期化されない");
        }

        [Test]
        public void 受理されたときだけ変更を通知する()
        {
            var reg = new LessonRegistry();
            reg.RegisterFromAssembly(typeof(BinaryRelationLesson).Assembly);
            var s = LessonSession.Start(reg, LessonTestData.Load(BinaryRelationLesson.IdText), new LessonContext());
            var received = new List<LessonSnapshot>();
            s.SnapshotChanged += received.Add;

            Assert.IsTrue(s.SetParameter("size", ParameterValue.Integer(3)).Accepted);
            Assert.IsFalse(s.SetParameter("size", ParameterValue.Integer(99)).Accepted);
            Assert.IsFalse(s.SetParameter("size", null).Accepted);
            s.Reset();

            Assert.AreEqual(2, received.Count, "拒否は通知しない");
            Assert.AreEqual(3, received[0].Parameters["size"].AsInteger);
            Assert.AreEqual(BinaryRelationLesson.InitialSize, received[1].Parameters["size"].AsInteger);
            Assert.Less(received[0].Version, received[1].Version);

            s.End();
            Assert.Throws<InvalidOperationException>(() => s.Reset());
        }
    }

    /// <summary>
    /// 教材データのファイルとコードの対応（データだけ・コードだけの教材を作らない）。
    /// 教材を追加すると自動でこのテストの対象になる。
    /// </summary>
    public class LessonDataFilesTests
    {
        private static LessonRegistry AllLessons()
        {
            var reg = new LessonRegistry();
            // 教材のアセンブリを追加したらここにも足す（ArchitectureRulesTests が ILW.Lessons.* の一覧と照合する）。
            // dotnet test では全教材が1つのアセンブリにまとまるので、同じアセンブリは1回だけ登録する
            foreach (var asm in new[] { typeof(BinaryRelationLesson).Assembly, typeof(ILW.Lessons.Info.Graph.ShortestPathLesson).Assembly, typeof(ILW.Lessons.Eng.Circuit.CircuitLesson).Assembly,
                         typeof(ILW.Lessons.Physics.Electrostatics.CoulombLesson).Assembly, typeof(ILW.Lessons.Physics.Magnetism.WaveLesson).Assembly, typeof(ILW.Lessons.Math.Discrete.PropositionLesson).Assembly,
                         typeof(ILW.Lessons.Eng.Electric.NetworkLesson).Assembly, typeof(ILW.Lessons.Info.Security.RiskLesson).Assembly, typeof(ILW.Lessons.Math.Calculus.LimitsLesson).Assembly }.Distinct())
                reg.RegisterFromAssembly(asm);
            return reg;
        }

        internal static readonly string[] LessonAssemblies = { "ILW.Lessons.Eng.Circuit", "ILW.Lessons.Eng.Electric", "ILW.Lessons.Info.Graph", "ILW.Lessons.Info.Security", "ILW.Lessons.Math.Calculus", "ILW.Lessons.Math.Discrete", "ILW.Lessons.Math.Sets", "ILW.Lessons.Physics.Electrostatics", "ILW.Lessons.Physics.Magnetism" };

        [Test]
        public void すべての教材データが読めてファイル名とIDが一致する()
        {
            var files = Directory.GetFiles(LessonTestData.LessonsDirectory, "*.json");
            Assert.IsNotEmpty(files);
            foreach (var f in files)
            {
                var def = LessonDefinitionParser.Parse(File.ReadAllText(f), f);
                Assert.AreEqual(Path.GetFileNameWithoutExtension(f), def.Id.Value, f);
            }
        }

        [Test]
        public void データとコードが1対1に対応し読み込みに成功する()
        {
            var reg = AllLessons();
            var dataIds = Directory.GetFiles(LessonTestData.LessonsDirectory, "*.json")
                .Select(f => LessonId.Parse(Path.GetFileNameWithoutExtension(f))).OrderBy(i => i).ToList();
            CollectionAssert.AreEqual(reg.Ids.OrderBy(i => i).ToList(), dataIds, "教材クラスと教材データの組（登録の順は問わない）");

            foreach (var id in reg.Ids)
            {
                var s = LessonSession.Start(reg, LessonTestData.Load(id.Value), new LessonContext());
                Assert.IsNotNull(s.Snapshot);
                s.End();
            }
        }
    }
}
