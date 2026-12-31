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

        /// <summary>中身を受け取れなかったファイルが Path に残っている。次に保存する前に控えを取る（正常かもしれない進捗を上書きで消さない）。</summary>
        private bool unreadRemains;

        public ProgressRecord Load(out IReadOnlyList<string> problems)
        {
            problems = new string[0];
            unreadRemains = false;
            string text;
            try
            {
                SafeFile.RecoverInterrupted(Path);
                if (!File.Exists(Path)) return new ProgressRecord();
                text = File.ReadAllText(Path);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                unreadRemains = true;
                problems = new[] { "保存データを読めなかった（元のファイルは、次に保存するときに控えを残す）：" + e.Message };
                return new ProgressRecord();
            }
            try
            {
                return ProgressSerializer.FromJson(text);
            }
            catch (SaveDataException e)
            {
                var backup = SafeFile.AsideName(Path, ".broken-");
                var list = new List<string> { "保存データが壊れていたので、最初から始める（元のファイルは " + System.IO.Path.GetFileName(backup) + " として残した）。" };
                list.AddRange(e.Problems);
                try { File.Move(Path, backup); }
                catch (Exception io) when (io is IOException || io is UnauthorizedAccessException)
                {
                    unreadRemains = true;
                    list.Add("壊れたファイルを残せなかった：" + io.Message);
                }
                problems = list;
                return new ProgressRecord();
            }
        }

        /// <summary>控えを残せないうちは例外にして上書きしない（呼び出し側が保存の失敗として知らせる）。</summary>
        public void Save(ProgressRecord record)
        {
            if (unreadRemains && File.Exists(Path)) File.Copy(Path, SafeFile.AsideName(Path, ".unread-"));
            unreadRemains = false;
            SafeFile.Write(Path, ProgressSerializer.ToJson(record));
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
