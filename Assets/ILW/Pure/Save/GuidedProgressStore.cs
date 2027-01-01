using System;
using System.IO;

namespace ILW.Save
{
    public interface IGuidedProgressStore
    {
        // 破損や読込み不能は例外。空の記録と誤認し、成績を再度記録しない。
        GuidedProgressRecord Load();
        void Save(GuidedProgressRecord record);
    }

    public sealed class FileGuidedProgressStore : IGuidedProgressStore
    {
        public const string FileName = "guided-progress.json";
        public const string BackupSuffix = ".before-write";
        private string lastRead;
        private bool loaded;
        public FileGuidedProgressStore(string directory)
        {
            if (string.IsNullOrWhiteSpace(directory)) throw new ArgumentException("保存ディレクトリが空。", nameof(directory));
            Path = System.IO.Path.Combine(directory, FileName);
        }
        public string Path { get; }

        private string Read(bool checkTemp = true)
        {
            if (checkTemp && File.Exists(Path + ".tmp")) throw new IOException("ガイド保存の未完了一時ファイルが残っている。");
            try { return File.ReadAllText(Path); }
            catch (Exception e) when (e is FileNotFoundException || e is DirectoryNotFoundException)
            {
                if (File.Exists(Path + BackupSuffix)) throw new IOException("ガイド保存本体がなく控えがある。自動復旧は禁止。", e);
                return null;
            }
        }
        public GuidedProgressRecord Load()
        {
            // 完全に読める本体がある場合だけ中断したtmpを隔離。本体以外からの自動復元・再送はしない。
            var json = Read(checkTemp: false);
            if (json == null && File.Exists(Path + ".tmp"))
                throw new IOException("ガイド保存本体がなく未完了一時ファイルがある。自動復旧は禁止。");
            var record = json == null ? new GuidedProgressRecord() : GuidedProgressSerializer.FromJson(json);
            if (File.Exists(Path + ".tmp")) File.Move(Path + ".tmp", SafeFile.AsideName(Path, ".interrupted-"));
            lastRead = json; loaded = true; return record;
        }
        public void Save(GuidedProgressRecord record)
        {
            if (!loaded) throw new InvalidOperationException("既存ガイド保存の確認が必要。");
            if (!string.Equals(Read(), lastRead, StringComparison.Ordinal)) throw new IOException("他の書込みでガイド保存が変化した。");
            var json = GuidedProgressSerializer.ToJson(record);
            // SafeFile の置換が使えない環境でも前回版を失わない。古い控えを自動再送には使わない。
            if (lastRead != null) File.Copy(Path, Path + BackupSuffix, true);
            SafeFile.Write(Path, json);
            lastRead = json;
        }
    }

    public sealed class MemoryGuidedProgressStore : IGuidedProgressStore
    {
        public string Json { get; private set; }
        public GuidedProgressRecord Load() => Json == null ? new GuidedProgressRecord() : GuidedProgressSerializer.FromJson(Json);
        public void Save(GuidedProgressRecord record) => Json = GuidedProgressSerializer.ToJson(record);
    }
}
