using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ILW.Assessment;
using ILW.EMBuilding.Layout;
using ILW.Lab.Content;
using ILW.Lab.Quiz;
using ILW.Learning.Core;
using ILW.Learning.Core.Guided;
using ILW.LearningUI;
using ILW.Save;
using ILW.Study;
using ILW.Tablet;
using UnityEngine;

namespace ILW.Game
{
    /// <summary>学習の履歴（進み具合とは別のファイル）と、ゲームパッドの「学習の記録」。設計：docs/PLATFORM_DESIGN.md §8。</summary>
    public sealed partial class GameBootstrap
    {
        public const string StudyFileName = "study-log.json";

        /// <summary>履歴の置き場所を差し替える（テスト用）。進捗をメモリに置いているときは、履歴もメモリに置く。</summary>
        public static Func<IStudyStore> StudyStoreFactory { get; set; }
        /// <summary>今の日時（テストで差し替える）。</summary>
        public static Func<DateTimeOffset> Clock { get; set; } = () => DateTimeOffset.Now;

        public IStudyStore StudyStore { get; private set; }
        public StudyLog StudyLog { get; private set; }
        public StudyApp StudyApp { get; private set; }
        private bool experimentsCounted;

        private void LoadStudy()
        {
            StudyStore = StudyStoreFactory?.Invoke() ?? (UseMemoryStores || SaveStoreFactory != null
                ? (IStudyStore)new MemoryStudyStore() : new FileStudyStore(Path.Combine(Application.persistentDataPath, StudyFileName)));
            StudyLog = StudyStore.Load(out var problems);
            guidedLegacyLoadUnsafe |= problems.Count != 0;
            StudyLog.Compact(Clock().Date);
            saveProblems.AddRange(problems);
            foreach (var p in problems) Debug.LogWarning("[ILW] 学習の履歴：" + p);
        }

        /// <summary>履歴を保存する。失敗したら隠さずに知らせる。</summary>
        public bool SaveStudy()
        {
            experimentsCounted = false;
            return TrySave(() => StudyStore.Save(StudyLog), "学習の履歴");
        }

        private void RecordStudy(StudyKey key, bool correct, string mistake, int hints) =>
            RecordStudyChecked(key, correct, mistake, hints);

        private bool RecordStudyChecked(StudyKey key, bool correct, string mistake, int hints)
        {
            StudyLog.Add(new StudyEvent(Clock(), key, correct, mistake, hints));
            return SaveStudy();
        }

        /// <summary>実験で値を変えた。変えるたびには書かず、教材を閉じるときにまとめて保存する。</summary>
        private void CountExperiment(LessonId id)
        {
            StudyLog.AddExperiment(id.Value, Clock().Date);
            experimentsCounted = true;
        }

        private void SaveStudyIfCounted()
        {
            if (experimentsCounted) SaveStudy();
        }

        private void BuildStudyApp()
        {
            TextClipboard.Writer = BrowserBridge.IsWeb ? BrowserReceiver.Copy : (Action<string, Action<bool>>)null;
            StudyApp = new StudyApp(() => StudyLog, () => Clock().Date, new StudyInfo(this), BrowserBridge.IsWeb ? (IStudyFiles)new BrowserStudyFiles() : new FolderStudyFiles(StudyFolder), ImportStudy);
            StudyApp.GoRequested += id =>
            {
                var place = PlaceOfLesson(id);
                if (place != null) TeleportTo(place);
            };
            Tablet.Register(StudyApp);
        }

        /// <summary>履歴を書き出すフォルダ（Windows 版）。</summary>
        public static string StudyFolder => Path.Combine(Application.persistentDataPath, "study-export");

        /// <summary>書き出した履歴を足す。読めなければ何も変えない。先に今の履歴の控えを残す。</summary>
        public string ImportStudy(string json)
        {
            StudyLog other;
            try { other = StudySerializer.FromJson(json); }
            catch (SaveDataException e) { return "読み込めなかった（今の記録は変えていない）：" + string.Join(" ", e.Problems.Take(3)); }
            int Count() => StudyLog.Totals().Where(d => d.Key.Kind != StudyKind.Experiment).Sum(d => d.Attempts);
            var before = Count();
            if (!SaveStudy() || !TrySave(StudyStore.Backup, "学習の履歴の控え")) return "控えを残せなかったので、読み込みをやめた。";
            StudyLog.Merge(other);
            StudyLog.Compact(Clock().Date);
            if (!SaveStudy()) return "読み込んだが、保存できなかった。";
            return "読み込んだ：答えと予測が " + (Count() - before) + " 件増えた。";
        }

        /// <summary>教材のある部屋（マップの行き先の ID）。無ければ null。</summary>
        public string PlaceOfLesson(string lesson)
        {
            var id = StudyRoom(lesson);
            return id != null && WorldMap.TryFind(id, out _) ? id : null;
        }

        private string StudyRoom(string lesson)
        {
            var floor = (EMPlan ?? PlanEMBuilding()).FloorOf(lesson);
            if (floor != null) return "em." + floor.Number + ".room";
            var room = StudyRooms.FirstOrDefault(r => r.Topics.Any(t => t.AlgorithmId == lesson && t.Status == TopicStatus.Verified));
            if (room != null) return "lab." + room.Id;
            var def = Catalog.Lessons.FirstOrDefault(l => l.Id.Value == lesson);
            if (def == null || EMBuildingLayout.IsBuildingLesson(lesson)) return null;
            return "campus." + def.Subject.ToString().ToLowerInvariant() + "." + def.Unit;
        }

        private IReadOnlyList<LabRoomData> studyRooms;
        /// <summary>LAB の研究室（LAB にいないときも、名前を出すために読む。読めないときは空：名前の代わりに ID を出す）。</summary>
        private IReadOnlyList<LabRoomData> StudyRooms
        {
            get
            {
                if (studyRooms != null) return studyRooms;
                if (LabRooms != null && LabRooms.Count > 0) return studyRooms = LabRooms;
                try { return studyRooms = ParseLabRooms(); }
                catch (LabContentException e)
                {
                    Debug.LogWarning("[ILW] 研究室データが読めないので、学習の記録に LAB の教材の名前を出せない：" + string.Join("／", e.Problems));
                    return studyRooms = new LabRoomData[0];
                }
            }
        }

        private sealed class StudyInfo : IStudyInfo
        {
            private readonly GameBootstrap game;
            private readonly Dictionary<string, IReadOnlyList<ExerciseKind>> kinds = new Dictionary<string, IReadOnlyList<ExerciseKind>>(StringComparer.Ordinal);

            public StudyInfo(GameBootstrap game) { this.game = game; }

            private LabTopic Topic(string lesson) => game.StudyRooms.SelectMany(r => r.Topics).FirstOrDefault(t => t.AlgorithmId == lesson);

            public string LessonTitle(string lesson) => game.Catalog.Lessons.FirstOrDefault(l => l.Id.Value == lesson)?.Title ?? Topic(lesson)?.Title ?? lesson;

            private IReadOnlyList<ExerciseKind> Kinds(string lesson)
            {
                if (kinds.TryGetValue(lesson, out var k)) return k;
                var def = game.Catalog.Lessons.FirstOrDefault(l => l.Id.Value == lesson);
                if (def == null) k = Topic(lesson) == null ? new ExerciseKind[0] : QuizKinds.All.Select(x => new ExerciseKind(x, QuizKinds.Title(x), "")).ToArray();
                else
                {
                    var s = LessonSession.Start(game.Catalog.Registry, def, new LessonContext());
                    try { k = s.Feature<IAssessable>()?.ExerciseKinds ?? new ExerciseKind[0]; }
                    finally { s.End(); }
                }
                // ガイドの成績は旧演習とは別の kindId。履歴・復習一覧に日本語の見出しで出す。
                GuidedLessonDefinition guide=def?.GuidedLearning;
                IReadOnlyDictionary<string,string> texts=def?.Texts;
                if(guide==null && lesson=="info.sort.bubble")
                {
                    try
                    {
                        if(!game.labAlgorithms.TryGetValue(lesson,out var algorithm))
                        {
                            var asset=Resources.Load<TextAsset>(LabAlgorithmsFolder+"/"+lesson+"/content");
                            if(asset!=null)algorithm=AlgorithmContent.Parse(asset.text,lesson+"/content.json",null,null);
                        }
                        guide=algorithm?.GuidedLearning;texts=algorithm?.Texts;
                    }
                    catch(LabContentException e){Debug.LogWarning("[ILW] ガイドの履歴見出しを取得できない："+e.Message);}
                }
                if(guide!=null && texts!=null)
                {
                    var known=new HashSet<string>(k.Select(x=>x.Id),StringComparer.Ordinal);
                    var combined=k.ToList();
                    foreach(var phase in guide.Steps.SelectMany(x=>x.Phases).Where(x=>x.Phase==LearningPhase.Check && x.AssessmentRef!=null))
                    {
                        var a=guide.Assessments[phase.AssessmentRef];
                        if(known.Add(a.KindId))
                            combined.Add(new ExerciseKind(a.KindId,"ガイド："+(texts.TryGetValue(phase.ExplanationKey,out var prompt)?prompt:a.KindId),""));
                    }
                    k=combined.AsReadOnly();
                }
                return kinds[lesson] = k;
            }

            public string ItemTitle(string lesson, string item) => Kinds(lesson).FirstOrDefault(k => k.Id == item)?.Title ?? item;
            public IReadOnlyList<string> Items(string lesson) => Kinds(lesson).Select(k => k.Id).ToList();
            public ExerciseScore Score(string lesson, string item) =>
                LessonId.TryParse(lesson, out var id, out _) && game.Progress.Has(id) ? game.Progress.Lesson(id).Score(item) : ExerciseScore.Zero;

            public IReadOnlyList<string> SavedLessons => game.Progress.LessonIds
                .Where(x => game.Progress.Lesson(LessonId.Parse(x)).Exercises.Values.Any(s => s.Attempts > 0)).OrderBy(x => x, StringComparer.Ordinal).ToList();

            public bool CanGo(string lesson) => game.PlaceOfLesson(lesson) != null;
        }
    }

    /// <summary>Windows 版：履歴をフォルダに書き出し、フォルダのファイルを読む。</summary>
    public sealed class FolderStudyFiles : IStudyFiles
    {
        /// <summary>読み込むファイルの大きさの上限（文字ではなくバイト）。</summary>
        public const long MaxBytes = 20L * 1024 * 1024;
        private readonly string folder;

        public FolderStudyFiles(string folder) { this.folder = folder; }

        public string Where => "ほかの端末に移すときは、書き出したファイルを使う。";
        public bool HasFolder => true;

        public void OpenFolder()
        {
            Directory.CreateDirectory(folder);
            Application.OpenURL(new Uri(folder + Path.DirectorySeparatorChar).AbsoluteUri);
        }

        public IReadOnlyList<string> Files() => !Directory.Exists(folder) ? new string[0]
            : new DirectoryInfo(folder).GetFiles("*.json").OrderByDescending(f => f.LastWriteTimeUtc).ThenByDescending(f => f.Name, StringComparer.Ordinal).Select(f => f.Name).ToArray();

        public static string FileName(DateTimeOffset now) => "ilw-study-" + now.ToString("yyyyMMdd-HHmmss") + ".json";

        public void Export(string text, Action<string> notice)
        {
            try
            {
                var name = FileName(GameBootstrap.Clock());
                SafeFile.Write(Path.Combine(folder, name), text);
                notice("書き出した：" + name + "（「フォルダを開く」で見られる）");
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { notice("書き出せなかった：" + e.Message); }
        }

        public void Import(string file, Action<string> read, Action<string> notice)
        {
            string text;
            try
            {
                var f = new FileInfo(Path.Combine(folder, Path.GetFileName(file)));
                if (f.Length > MaxBytes) { notice("ファイルが大きすぎるので読まなかった（20 MB まで）。"); return; }
                text = File.ReadAllText(f.FullName);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { notice("読めなかった：" + e.Message); return; }
            read(text);
        }
    }

    /// <summary>Web 版：ブラウザの「ダウンロード」と「ファイルを選ぶ」を使う。</summary>
    internal sealed class BrowserStudyFiles : IStudyFiles
    {
        public string Where => "ブラウザのデータ（サイトのデータ）を消すと、記録も消える。大事な記録は、書き出してファイルに残す。";
        public bool HasFolder => false;
        public void OpenFolder() { }
        public IReadOnlyList<string> Files() => null;

        public void Export(string text, Action<string> notice)
        {
            var name = FolderStudyFiles.FileName(GameBootstrap.Clock());
            BrowserBridge.SaveFile(name, text);
            notice("書き出した：" + name + "（ブラウザのダウンロードに入る）");
        }

        public void Import(string file, Action<string> read, Action<string> notice) => BrowserReceiver.PickFile(read, notice);
    }

    /// <summary>ブラウザからの返事（コピーの結果・選んだファイル）を受け取る。</summary>
    internal sealed class BrowserReceiver : MonoBehaviour
    {
        private const string ObjectName = "ILWBrowserReceiver";
        private static BrowserReceiver instance;
        private Action<bool> copied;
        private Action<string> read, notice;

        private static BrowserReceiver Instance
        {
            get
            {
                if (instance != null) return instance;
                var go = new GameObject(ObjectName);
                DontDestroyOnLoad(go);
                return instance = go.AddComponent<BrowserReceiver>();
            }
        }

        public static void Copy(string text, Action<bool> done)
        {
            Instance.copied = done;
            BrowserBridge.CopyText(text, ObjectName);
        }

        public static void PickFile(Action<string> read, Action<string> notice)
        {
            Instance.read = read;
            Instance.notice = notice;
            BrowserBridge.PickFile(ObjectName);
        }

        // ILWBrowser.jslib から SendMessage で呼ばれる
        public void OnCopied(int ok) { var c = copied; copied = null; c?.Invoke(ok == 1); }
        public void OnFileText(string text) { var r = read; read = null; r?.Invoke(text); }
        public void OnFileProblem(string why) { read = null; notice?.Invoke("読めなかった：" + why); }
    }
}
