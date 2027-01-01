using System;
using System.Collections.Generic;
using ILW.Learning.Core.Guided;
using ILW.Save;
using UnityEngine;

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
                var store=StoreFactory?.Invoke()??(progress as IGuidedProgressAvailability)?.CreateGuidedStore()??(progress is UnsavedExerciseProgress
                    ?(IGuidedProgressStore)new MemoryGuidedProgressStore()
                    :new FileGuidedProgressStore(Application.persistentDataPath));
                var bridge=new GuidedProgressBridge(store,progress);
                if(bridge.Journal.HasUnresolvedIntent(definition.Id))
                    throw new InvalidOperationException("この教材の成績確定が中断しています。記録を保護するため授業を開始しません。従来の教材画面は利用できます。");
                if(!newRun && bridge.Journal.Record.Lessons.TryGetValue(definition.Id,out var checkpoint) &&
                    !adapter.TryLoadCheckpoint(checkpoint))
                    throw new InvalidOperationException("保存入力を復元できません。保存は変更していません。");
                return GuidedLessonCoordinator.Create(definition,texts,adapter,bridge,!newRun);
            }
            catch{adapter.Dispose();throw;}
        }
    }
}
