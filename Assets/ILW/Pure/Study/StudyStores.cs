using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ILW.Save;

namespace ILW.Study
{
    /// <summary>学習の履歴の置き場所（この端末の中だけ）。</summary>
    public interface IStudyStore
    {
        /// <summary>読み込む。無ければ空。壊れていたら空を返し、理由を problems に入れる（黙って捨てない）。</summary>
        StudyLog Load(out IReadOnlyList<string> problems);
        void Save(StudyLog log);
        /// <summary>読み込みで書き換える前に、今の履歴の控えを残す（まだ無ければ何もしない）。</summary>
        void Backup();
    }

    /// <summary>ファイルに保存する。壊れたファイルは「.broken-日時」、読み込み前の控えは「.before-import」を付けて残す。</summary>
    public sealed class FileStudyStore : IStudyStore
    {
        public const string BackupSuffix = ".before-import";

        public FileStudyStore(string path)
        {
            if (string.IsNullOrEmpty(path)) throw new ArgumentException("保存先のパスが空。", nameof(path));
            Path = path;
        }

        public string Path { get; }

        /// <summary>中身を受け取れなかったファイルが Path に残っている。次に保存する前に控えを取る（正常かもしれない履歴を上書きで消さない）。</summary>
        private bool unreadRemains;

        public StudyLog Load(out IReadOnlyList<string> problems)
        {
            problems = new string[0];
            unreadRemains = false;
            try
            {
                SafeFile.RecoverInterrupted(Path);
                return File.Exists(Path) ? StudySerializer.FromJson(File.ReadAllText(Path)) : new StudyLog();
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                unreadRemains = true;
                problems = new[] { "学習の履歴を読めなかった（元のファイルは、次に保存するときに控えを残す）：" + e.Message };
                return new StudyLog();
            }
            catch (SaveDataException e)
            {
                var backup = SafeFile.AsideName(Path, ".broken-");
                var list = new List<string> { "学習の履歴が壊れていたので、空から始める（元のファイルは " + System.IO.Path.GetFileName(backup) + " として残した。進み具合の保存は別なので、そのまま）。" };
                list.AddRange(e.Problems.Take(5));
                try { File.Move(Path, backup); }
                catch (Exception io) when (io is IOException || io is UnauthorizedAccessException)
                {
                    unreadRemains = true;
                    list.Add("壊れたファイルを残せなかった：" + io.Message);
                }
                problems = list;
                return new StudyLog();
            }
        }

        /// <summary>控えを残せないうちは例外にして上書きしない（呼び出し側が保存の失敗として知らせる）。</summary>
        public void Save(StudyLog log)
        {
            if (unreadRemains && File.Exists(Path)) File.Copy(Path, SafeFile.AsideName(Path, ".unread-"));
            unreadRemains = false;
            SafeFile.Write(Path, StudySerializer.ToJson(log));
        }

        public void Backup()
        {
            if (File.Exists(Path)) File.Copy(Path, Path + BackupSuffix, true);
        }
    }

    /// <summary>メモリに置くだけ（テストや自動撮影用）。</summary>
    public sealed class MemoryStudyStore : IStudyStore
    {
        public string Json { get; set; }
        public string BackupJson { get; private set; }
        public int SaveCount { get; private set; }

        public StudyLog Load(out IReadOnlyList<string> problems)
        {
            problems = new string[0];
            if (Json == null) return new StudyLog();
            try { return StudySerializer.FromJson(Json); }
            catch (SaveDataException e) { problems = e.Problems; return new StudyLog(); }
        }

        public void Save(StudyLog log) { Json = StudySerializer.ToJson(log); SaveCount++; }
        public void Backup() => BackupJson = Json;
    }
}
