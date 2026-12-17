using ILW.Game;
using ILW.Save;
using NUnit.Framework;

namespace ILW.Tests.Play
{
    /// <summary>
    /// PlayMode テストは遊ぶ人の保存データ（persistentDataPath/progress.json）を読み書きしない。
    /// 設定（settings.json）も同じ。ゲームを作るたびに空のメモリ上の置き場所を使う（テストどうしで進捗が混ざらない）。
    /// </summary>
    [SetUpFixture]
    public class SaveIsolation
    {
        [OneTimeSetUp]
        public void UseMemory()
        {
            GameBootstrap.SaveStoreFactory = () => new MemorySaveStore();
            GameBootstrap.SettingsStoreFactory = () => new MemorySettingsStore();
        }

        [OneTimeTearDown]
        public void Restore()
        {
            GameBootstrap.SaveStoreFactory = null;
            GameBootstrap.SettingsStoreFactory = null;
        }
    }
}
