using System;
using System.Collections.Generic;
using ILW.Learning.Core.Guided;
using ILW.Save;
using ILW.Learning.Core;
using UnityEngine;
using UnityEngine.UI;

namespace ILW.LearningUI.Guided
{
    /// <summary>旧教材画面が任意に提供する、試験授業への入口。</summary>
    public interface IPilotLessonView
    {
        IPilotCheckpointAdapter CreatePilotAdapter();
    }

    public interface IGuidedProgressAvailability
    {
        bool CanPersistGuided { get; }
        IGuidedProgressStore CreateGuidedStore();
    }

    /// <summary>成績の書込みが途中で止まった記録があり、学習者の承知なしには開けない。</summary>
    public sealed class GuidedUnresolvedException : InvalidOperationException
    {
        public GuidedUnresolvedException() : base("前回、成績を書き込む途中で止まりました。") { }
    }

    public static class GuidedPilotHost
    {
        // テストでは実データを書かない。
        public static Func<IGuidedProgressStore> StoreFactory { get; set; }
        public static GuidedLessonCoordinator Open(GuidedLessonDefinition definition,IReadOnlyDictionary<string,string> texts,
            IPilotCheckpointAdapter adapter,IExerciseProgress progress,bool newRun)
        {
            if(adapter==null)throw new ArgumentNullException(nameof(adapter));
            try
            {
                if(progress is IGuidedProgressAvailability availability && !availability.CanPersistGuided)
                    throw new InvalidOperationException("既存成績・学習履歴を正常に読み込めなかったため、安全のため授業の保存を開始しません。");
                progress=progress??new UnsavedExerciseProgress();
                var bridge=new GuidedProgressBridge(Store(progress),progress);
                if(bridge.Journal.HasUnresolvedIntent(definition.Id))
                    throw new GuidedUnresolvedException();
                if(!newRun && bridge.Journal.Record.Lessons.TryGetValue(definition.Id,out var checkpoint) &&
                    !adapter.TryLoadCheckpoint(checkpoint))
                    throw new InvalidOperationException("保存入力を復元できません。保存は変更していません。");
                return GuidedLessonCoordinator.Create(definition,texts,adapter,bridge,!newRun);
            }
            catch{adapter.Dispose();throw;}
        }

        private static IGuidedProgressStore Store(IExerciseProgress progress)=>
            StoreFactory?.Invoke()??(progress as IGuidedProgressAvailability)?.CreateGuidedStore()??(progress is UnsavedExerciseProgress
                ?(IGuidedProgressStore)new MemoryGuidedProgressStore()
                :new FileGuidedProgressStore(Application.persistentDataPath));

        /// <summary>授業の入口の下に、承知した上で再開するボタンを出す。押すと記録済みとみなし、reopen を呼ぶ。</summary>
        public static void OfferResume(Transform entry,LessonId lesson,IExerciseProgress progress,Action reopen,Action<string> notice)
        {
            if(entry==null)return;
            CloseOffer(entry);
            var box=UiKit.PlainColumn(entry.parent,OfferName,4f);
            box.SetSiblingIndex(entry.GetSiblingIndex()+1);
            UiKit.SetWrapped(UiKit.Label(box,"PilotResumeNote","",17,UiKit.WarningColor),
                "前回、成績を書き込む途中で止まりました。再開すると、その 1 回は記録済みとして扱います。二重には数えません。書き込めていなかったときは、その 1 回分は成績に入りません。");
            UiKit.Button(UiKit.Row(box,"PilotAcknowledgeRow",44),"PilotAcknowledge","記録済みとみなして再開する",()=>
            {
                try
                {
                    var journal=new GuidedProgressJournal(Store(progress??new UnsavedExerciseProgress()));
                    if(!journal.AcknowledgeUnresolved(lesson)){notice("再開の準備を保存できません："+journal.Error);return;}
                }
                catch(Exception e){notice("再開の準備ができません："+e.Message);return;}
                CloseOffer(entry);
                reopen();
            },18);
        }
        private const string OfferName="PilotResumeOffer";
        private static void CloseOffer(Transform entry)
        {
            var old=entry.parent.Find(OfferName);
            if(old==null)return;
            old.name="Closed";old.gameObject.SetActive(false);UnityEngine.Object.Destroy(old.gameObject);
        }
    }
}
