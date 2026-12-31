using System.Collections;
using System.Linq;
using ILW.Game;
using ILW.Save;
using NUnit.Framework;
using UnityEngine.UI;
using UnityEngine;
using UnityEngine.TestTools;

namespace ILW.Tests.Play
{
    /// <summary>設定の項目の名前が、決めた幅に 1 行で収まること。</summary>
    public class SettingsLabelTests
    {
        [UnityTest]
        public IEnumerator 設定の項目の名前が途中で切れない([Values(false, true)] bool web)
        {
            var menu = MenuScreens.Create(false, web);
            try
            {
                menu.ShowSettings(new GameSettings());
                yield return null;
                Canvas.ForceUpdateCanvases();
                var labels = menu.GetComponentsInChildren<Text>().Where(t => t.name == "Label" && t.transform.parent.name.StartsWith("Settings_")).ToList();
                Assert.GreaterOrEqual(labels.Count, 3);
                foreach (var t in labels)
                    Assert.LessOrEqual(t.preferredWidth, t.rectTransform.rect.width + 0.5f, t.text);
            }
            finally { Object.Destroy(menu.gameObject); }
            yield return null;
        }
    }
}
