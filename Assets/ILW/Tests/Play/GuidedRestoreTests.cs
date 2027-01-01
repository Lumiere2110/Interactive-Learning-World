using System.Collections;
using System.Collections.Generic;
using ILW.Learning.Core;
using ILW.Learning.Core.Data;
using ILW.Learning.Core.Guided;
using ILW.LearningUI.Guided;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace ILW.Tests.Play
{
    /// <summary>元の値に戻しても版が進む教材（実教材はすべてこの形）で、自由実験から授業へ戻れるか。</summary>
    [Timeout(60000)]
    public class GuidedRestoreTests
    {
        private const string Guide = @"{""format"":1,""startStepId"":""u"",""scenarios"":{},
          ""recoveries"":{""r"":{""explanationKey"":""t"",""focusIds"":[],""waitFor"":[]}},
          ""assessments"":{""a"":{""evaluatorId"":""x"",""kindId"":""x"",""questionGroupId"":""x"",""inputFormat"":""choice"",
            ""seedPolicy"":""fixed"",""visibility"":""guided"",""recoveryRefs"":{""unknown"":""r""}}},
          ""steps"":[{""id"":""u"",""phases"":[{""phase"":""act"",""explanationKey"":""t"",""focusIds"":[],""waitFor"":[""accepted-operation""]}],""next"":null}]}";

        private sealed class VersionedSource : ILearningSourceAdapter
        {
            public bool WrongPosition;
            public LearningSourcePosition Position { get; private set; } = new LearningSourcePosition("qa", 1, 0);
            public bool TryEnterPhase(LearningFrame frame, LearningPhaseDefinition phase, out string reason) { reason = null; return true; }
            public IDictionary<string, string> NarrationArguments(LearningFrame frame) => new Dictionary<string, string>();
            public LearningProjection Render(LearningRenderContext context) => new LearningProjection(new Dictionary<string, RectTransform>(), true);
            public void TickAnimation(float deltaTime) { }
            public void SetAnimationPaused(bool paused) { }
            public void Dispose() { }
            private void Move(int position) => Position = new LearningSourcePosition("qa", Position.Revision + 1, position);
            public void Change() => Move(Position.Position + 1);
            public bool TryRestore(LearningSourcePosition position, out string reason) { Move(position.Position + (WrongPosition ? 1 : 0)); reason = null; return true; }
        }

        [UnityTest]
        public IEnumerator 自由実験で変えて元に戻すと授業へ戻り_何度でも繰り返せる()
        {
            var texts = new Dictionary<string, string> { ["t"] = "説明" };
            var source = new VersionedSource();
            var c = GuidedLessonCoordinator.Create(GuidedLessonParser.Parse(Guide, LessonId.Parse("math.test.qa"), texts, "qa"), texts, source);
            try
            {
                yield return null;
                var step = c.State.Frame.StepId;
                for (var i = 0; i < 3; i++)
                {
                    c.SetMode(LearningMode.FreeExperiment);
                    source.Change();
                    c.RestoreAndReturn();
                    Assert.IsNull(c.Error);
                    Assert.AreEqual(LearningMode.Guided, c.State.Mode);
                    Assert.AreEqual(source.Position, c.State.LiveSource);
                    Assert.AreEqual(step, c.State.Frame.StepId);
                }
                c.SetMode(LearningMode.FreeExperiment);
                source.WrongPosition = true;
                c.RestoreAndReturn();
                Assert.IsNotNull(c.Error, "元の位置に戻っていなければ、授業へ戻さず知らせる");
                Assert.AreEqual(LearningMode.FreeExperiment, c.State.Mode);
            }
            finally { Object.Destroy(c.gameObject); }
            yield return null;
        }
    }
}
