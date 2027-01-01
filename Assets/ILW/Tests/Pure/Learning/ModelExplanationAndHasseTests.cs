using System.Linq;
using ILW.Learning.Core.ModelExplanation;
using ILW.Lessons.Math.Sets;
using ILW.Models.Math.Sets;
using NUnit.Framework;

namespace ILW.Tests.Pure.Learning
{
    public sealed class ModelExplanationAndHasseTests
    {
        [Test]
        public void ハッセ図の部分集合解析が割り切り関係の上界下界上限下限最大最小比較不能を正しく求める()
        {
            var u = Universe.OfSize(6);
            var divides = RelationPresets.Build("divides", u);

            // S = {2, 3} (index 1, 2): 上界={6}, 上限=6, 下界={1}, 下限=1, 最大元なし, 最小元なし, (2,3)比較不能
            var r23 = HasseSubsetAnalysis.Analyze(divides, new[] { 1, 2 });
            CollectionAssert.AreEqual(new[] { 5 }, r23.UpperBounds.Elements.ToArray());
            CollectionAssert.AreEqual(new[] { 0 }, r23.LowerBounds.Elements.ToArray());
            Assert.AreEqual(5, r23.Supremum);
            Assert.AreEqual(0, r23.Infimum);
            Assert.IsNull(r23.Maximum);
            Assert.IsNull(r23.Minimum);
            CollectionAssert.AreEqual(new[] { 1, 2 }, r23.MaximalInSubset.Elements.ToArray());
            CollectionAssert.AreEqual(new[] { 1, 2 }, r23.MinimalInSubset.Elements.ToArray());
            Assert.AreEqual(1, r23.IncomparablePairsInSubset.Count);
            Assert.AreEqual(new OrderedPair(1, 2), r23.IncomparablePairsInSubset[0]);
            // 5 (index 4) は 2 とも 3 とも比較不能
            Assert.IsTrue(r23.IncomparableToAllInSubset.Contains(4));

            // S = {2, 4} (index 1, 3): 比較可能鎖 -> 最大元=4, 最小元=2, 上限=4, 下限=2
            var r24 = HasseSubsetAnalysis.Analyze(divides, new[] { 1, 3 });
            Assert.AreEqual(3, r24.Maximum);
            Assert.AreEqual(1, r24.Minimum);
            Assert.AreEqual(3, r24.Supremum);
            Assert.AreEqual(1, r24.Infimum);
            Assert.AreEqual(0, r24.IncomparablePairsInSubset.Count);

            // n = 5 の割り切り関係で S = {2, 3}: 6 が無いので上界は空、上限なし
            var div5 = RelationPresets.Build("divides", Universe.OfSize(5));
            var r5 = HasseSubsetAnalysis.Analyze(div5, new[] { 1, 2 });
            Assert.AreEqual(0, r5.UpperBounds.Count);
            Assert.IsNull(r5.Supremum);
            Assert.AreEqual(0, r5.Infimum);
        }

        [Test]
        public void モデル解説再生コントローラが再生停止巻戻し場面選択速度変更と2行字幕制約を満たす()
        {
            var scenes = RelationExplanationCatalog.CreateScenes();
            Assert.AreEqual(6, scenes.Count);
            foreach (var s in scenes)
            {
                Assert.LessOrEqual(s.SubtitleLineCount, 2, "字幕は2行以内：" + s.Id);
                Assert.LessOrEqual(s.SubtitleText.Split('\n').Length, 2);
            }

            var player = new ModelExplanationPlayback(scenes, autoPlay: true);
            Assert.IsTrue(player.IsPlaying);
            Assert.AreEqual(0, player.SceneIndex);

            // 速度 2x で半分の時間で場面 1 を通過
            player.SetSpeed(2f);
            player.Tick(scenes[0].DurationSeconds * 0.5f + 0.05f);
            Assert.AreEqual(1, player.SceneIndex);

            // 一時停止中は Tick で進まない
            player.Pause();
            float before = player.ElapsedInScene;
            player.Tick(2f);
            Assert.AreEqual(before, player.ElapsedInScene, 1e-5f);

            // 巻き戻しと場面選択
            player.SelectScene(3);
            Assert.AreEqual(3, player.SceneIndex);
            player.Play();
            player.Tick(1f);
            player.Rewind(); // 途中なので同場面先頭へ
            Assert.AreEqual(3, player.SceneIndex);
            Assert.AreEqual(0f, player.ElapsedInScene, 1e-5f);
            player.Rewind(); // 先頭なので前場面へ
            Assert.AreEqual(2, player.SceneIndex);

            // 解説カタログは教材と同じ 1 始まりラベル {1..6} を使う
            var hRes = RelationExplanationCatalog.ResultForScene(
                RelationExplanationCatalog.SceneHasseBounds, 0.8f, out _, out _, out var hSub);
            Assert.AreEqual("1", hRes.Set.LabelOf(0));
            Assert.AreEqual("6", hRes.Set.LabelOf(5));
            var hCheck = HasseSubsetAnalysis.Analyze(hRes.Relation, hSub);
            Assert.AreEqual("6", hRes.Set.LabelOf(hCheck.Supremum.Value));
            Assert.AreEqual("1", hRes.Set.LabelOf(hCheck.Infimum.Value));

            // 最後まで進めて完了
            player.SelectScene(scenes.Count - 1);
            player.SetSpeed(2f);
            player.Tick(scenes[scenes.Count - 1].DurationSeconds);
            Assert.IsTrue(player.IsCompleted);
            Assert.IsFalse(player.IsPlaying);
        }
    }
}
