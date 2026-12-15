using System;
using System.Collections.Generic;
using System.IO;

namespace ILW.Save
{
    /// <summary>進捗の置き場所（設計書 §1.2 ISaveStore）。</summary>
    public interface ISaveStore
    {
        /// <summary>
        /// 読み込む。無ければ空の進捗。壊れていたら空の進捗を返し、問題を problems に入れる（黙って捨てない）。
        /// </summary>
        ProgressRecord Load(out IReadOnlyList<string> problems);

        void Save(ProgressRecord record);
    }

    /// <summary>
    /// ファイルに保存する。書き込みは一時ファイルに書いてから置き換える（途中で落ちても前の保存が残る）。
    /// 壊れたファイルは消さずに「.broken-日時」を付けて残す。
    /// </summary>
    public sealed class FileSaveStore : ISaveStore
    {
        public FileSaveStore(string path)
        {
            if (string.IsNullOrEmpty(path)) throw new ArgumentException("保存先のパスが空。", nameof(path));
            Path = path;
        }

        public string Path { get; }

        public ProgressRecord Load(out IReadOnlyList<string> problems)
        {
            problems = new string[0];
            if (!File.Exists(Path)) return new ProgressRecord();
            string text;
            try { text = File.ReadAllText(Path); }
            catch (IOException e) { problems = new[] { "保存データを読めなかった：" + e.Message }; return new ProgressRecord(); }
            catch (UnauthorizedAccessException e) { problems = new[] { "保存データを読めなかった：" + e.Message }; return new ProgressRecord(); }
            try
            {
                return ProgressSerializer.FromJson(text);
            }
            catch (SaveDataException e)
            {
                var backup = Path + ".broken-" + DateTime.Now.ToString("yyyyMMdd-HHmmss");
                var list = new List<string> { "保存データが壊れていたので、最初から始める（元のファイルは " + System.IO.Path.GetFileName(backup) + " として残した）。" };
                list.AddRange(e.Problems);
                try { File.Move(Path, backup); }
                catch (IOException io) { list.Add("壊れたファイルを残せなかった：" + io.Message); }
                problems = list;
                return new ProgressRecord();
            }
        }

        public void Save(ProgressRecord record)
        {
            var json = ProgressSerializer.ToJson(record);
            var dir = System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(Path));
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            var temp = Path + ".tmp";
            File.WriteAllText(temp, json);
            if (!File.Exists(Path)) { File.Move(temp, Path); return; }
            try
            {
                File.Replace(temp, Path, null);
            }
            catch (PlatformNotSupportedException)
            {
                // Web 版（ブラウザの中のファイル）では置き換えが使えないことがある：消してから移す
                File.Delete(Path);
                File.Move(temp, Path);
            }
        }
    }

    /// <summary>メモリに置くだけ（テストや自動撮影用。ファイルを汚さない）。</summary>
    public sealed class MemorySaveStore : ISaveStore
    {
        public string Json { get; set; }
        public int SaveCount { get; private set; }

        public ProgressRecord Load(out IReadOnlyList<string> problems)
        {
            problems = new string[0];
            if (Json == null) return new ProgressRecord();
            try { return ProgressSerializer.FromJson(Json); }
            catch (SaveDataException e) { problems = e.Problems; return new ProgressRecord(); }
        }

        public void Save(ProgressRecord record)
        {
            Json = ProgressSerializer.ToJson(record);
            SaveCount++;
        }
    }
}
