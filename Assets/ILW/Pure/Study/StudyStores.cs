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

        public StudyLog Load(out IReadOnlyList<string> problems)
        {
            problems = new string[0];
            if (!File.Exists(Path)) return new StudyLog();
            try { return StudySerializer.FromJson(File.ReadAllText(Path)); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                problems = new[] { "学習の履歴を読めなかった：" + e.Message };
                return new StudyLog();
            }
            catch (SaveDataException e)
            {
                var backup = Path + ".broken-" + DateTime.Now.ToString("yyyyMMdd-HHmmss");
                var list = new List<string> { "学習の履歴が壊れていたので、空から始める（元のファイルは " + System.IO.Path.GetFileName(backup) + " として残した。進み具合の保存は別なので、そのまま）。" };
                list.AddRange(e.Problems.Take(5));
                try { File.Move(Path, backup); }
                catch (IOException io) { list.Add("壊れたファイルを残せなかった：" + io.Message); }
                problems = list;
                return new StudyLog();
            }
        }

        public void Save(StudyLog log) => SafeFile.Write(Path, StudySerializer.ToJson(log));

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
