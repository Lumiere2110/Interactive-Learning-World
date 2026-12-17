using System.IO;
using ILW.Save;
using NUnit.Framework;

namespace ILW.Tests.Pure.Save
{
    public class GameSettingsTests
    {
        [Test]
        public void 既定の値()
        {
            var s = new GameSettings();
            Assert.AreEqual(0.5f, s.Volume);
            Assert.AreEqual(0.12f, s.MouseSensitivity);
            Assert.IsTrue(s.FullScreen);
            Assert.IsFalse(s.FirstPerson);
        }

        [Test]
        public void 値は範囲に収まり_段階の上げ下げは誤差をためない()
        {
            var s = new GameSettings { Volume = 3f, MouseSensitivity = -1f };
            Assert.AreEqual(1f, s.Volume);
            Assert.AreEqual(GameSettings.MinSensitivity, s.MouseSensitivity);
            s.Volume = 0f;
            for (var i = 0; i < 3; i++) s.StepVolume(1);
            Assert.AreEqual(0.3f, s.Volume, 1e-6f);
            for (var i = 0; i < 20; i++) s.StepVolume(1);
            Assert.AreEqual(1f, s.Volume);
            for (var i = 0; i < 30; i++) s.StepVolume(-1);
            Assert.AreEqual(0f, s.Volume);
            s.MouseSensitivity = 0.12f;
            s.StepSensitivity(2);
            Assert.AreEqual(0.16f, s.MouseSensitivity, 1e-6f);
            Assert.Throws<System.ArgumentException>(() => s.Volume = float.NaN);
        }

        [Test]
        public void 保存して読むと同じ値に戻る()
        {
            var s = new GameSettings { Volume = 0.3f, MouseSensitivity = 0.2f, FullScreen = false, FirstPerson = true };
            var back = SettingsSerializer.FromJson(SettingsSerializer.ToJson(s), out var problems);
            CollectionAssert.IsEmpty(problems);
            Assert.AreEqual(s.Volume, back.Volume);
            Assert.AreEqual(s.MouseSensitivity, back.MouseSensitivity);
            Assert.AreEqual(false, back.FullScreen);
            Assert.AreEqual(true, back.FirstPerson);
        }

        [Test]
        public void 読めない項目は既定にして理由を知らせ_読める項目は使う()
        {
            var s = SettingsSerializer.FromJson("{\"format\": 1, \"volume\": \"大\", \"mouseSensitivity\": 9, \"fullScreen\": false, \"view\": \"top\", \"color\": 1}", out var p);
            Assert.AreEqual(GameSettings.DefaultVolume, s.Volume);
            Assert.AreEqual(GameSettings.MaxSensitivity, s.MouseSensitivity, "範囲の外は端にする");
            Assert.IsFalse(s.FullScreen, "読める項目は使う");
            Assert.IsFalse(s.FirstPerson);
            Assert.AreEqual(4, p.Count, string.Join("\n", p));
        }

        [Test]
        public void 壊れた設定は既定にして理由を知らせる()
        {
            var s = SettingsSerializer.FromJson("{ 壊れて", out var p);
            Assert.AreEqual(1, p.Count);
            Assert.AreEqual(GameSettings.DefaultVolume, s.Volume);
            SettingsSerializer.FromJson("{\"format\": 2}", out p);
            Assert.AreEqual(1, p.Count);
        }

        [Test]
        public void ファイルに保存して読み込める()
        {
            var dir = Path.Combine(Path.GetTempPath(), "ilw-settings-" + System.Guid.NewGuid().ToString("N"));
            try
            {
                var store = new FileSettingsStore(Path.Combine(dir, "settings.json"));
                var first = store.Load(out var p0);
                CollectionAssert.IsEmpty(p0, "無ければ既定");
                Assert.AreEqual(GameSettings.DefaultVolume, first.Volume);
                store.Save(new GameSettings { Volume = 0.8f });
                store.Save(new GameSettings { Volume = 0.7f });
                Assert.AreEqual(0.7f, store.Load(out var p1).Volume, 1e-6f);
                CollectionAssert.IsEmpty(p1);
            }
            finally
            {
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
            }
        }
    }
}
