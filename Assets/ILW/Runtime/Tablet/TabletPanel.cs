using System;
using System.Collections.Generic;
using System.Linq;
using ILW.LearningUI;
using UnityEngine;
using UnityEngine.UI;

namespace ILW.Tablet
{
    /// <summary>
    /// ゲームパッドに入れるアプリ。作ったら <see cref="TabletPanel.Register"/> で登録するとホームの一覧に出る。
    /// まだ作っていないアプリは登録しない（完成したように見せない）。
    /// </summary>
    public interface ITabletApp
    {
        /// <summary>ボタンの名前に使う英数字の名前。</summary>
        string Id { get; }
        string Title { get; }
        /// <summary>ホームの一覧に出す短い説明。</summary>
        string Description { get; }
        /// <summary>アイコンの絵を描く（正方形の枠の中）。</summary>
        void DrawIcon(RectTransform icon);
        /// <summary>画面を作る（1 回だけ）。</summary>
        void Build(RectTransform content);
        /// <summary>開いた（毎回）。</summary>
        void Opened();
        /// <summary>閉じた・ホームへ戻った。</summary>
        void Closed();
        /// <summary>戻る操作（Esc）。アプリの中の小さな画面を閉じたら true（ゲームパッドは閉じない）。</summary>
        bool Back();
    }

    /// <summary>
    /// ゲームパッド：スマートフォンのような端末の画面（設計：docs/PLATFORM_DESIGN.md §9）。
    /// 枠・アプリの一覧・アプリの切り替えだけを受け持ち、アプリの中身は知らない。
    /// </summary>
    public sealed class TabletPanel : MonoBehaviour
    {
        private sealed class Entry { public ITabletApp App; public RectTransform Content; }

        private readonly List<Entry> apps = new List<Entry>();
        private Canvas canvas;
        private RectTransform home, homeGrid, screen;
        private Text title;
        private Button homeButton;
        private Entry current;

        /// <summary>「閉じる」が押された。</summary>
        public event Action CloseRequested;

        public Canvas Canvas => canvas;
        public bool IsOpen => canvas.enabled && canvas.gameObject.activeSelf;
        public ITabletApp CurrentApp => current?.App;
        public IReadOnlyList<ITabletApp> Apps => apps.Select(a => a.App).ToList();
        public string TitleText => title.text;

        public static TabletPanel Create()
        {
            var c = UiKit.CreateCanvas("Tablet", 24, true);
            var p = c.gameObject.AddComponent<TabletPanel>();
            p.canvas = c;
            p.Build();
            c.gameObject.SetActive(false);
            return p;
        }

        private void Build()
        {
            var t = canvas.transform;
            UiKit.CreatePanel("Dim", t, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0.55f));
            var mx = UiKit.Pick(150f, 14f);
            var my = UiKit.Pick(56f, 22f);
            var bezel = UiKit.CreatePanel("Bezel", t, Vector2.zero, Vector2.one, new Vector2(mx, my), new Vector2(-mx, -UiKit.Pick(56f, 10f)), new Color(0.02f, 0.03f, 0.05f, 1f));
            var b = UiKit.Pick(16f, 6f);
            var glass = UiKit.CreatePanel("Glass", bezel.transform, Vector2.zero, Vector2.one, new Vector2(b, b), new Vector2(-b, -b), new Color(0.09f, 0.12f, 0.18f, 1f));

            var h = UiKit.Pick(72f, 52f);
            var bar = UiKit.CreatePanel("Bar", glass.transform, new Vector2(0, 1), Vector2.one, new Vector2(0, -h), Vector2.zero, new Color(0.13f, 0.18f, 0.26f, 1f));
            title = UiKit.CreateText("Title", bar.transform, "", UiKit.Pick(32, 24), UiKit.TextColor, TextAnchor.MiddleLeft,
                Vector2.zero, Vector2.one, new Vector2(24, 0), new Vector2(-UiKit.Pick(420f, 290f), 0));
            var w = UiKit.Pick(180f, 126f);
            homeButton = BarButton(bar.transform, "Tablet_Home", "ホーム", -2 * w - 20f, -w - 20f, ShowHome);
            BarButton(bar.transform, "Tablet_Close", "閉じる", -w - 10f, -10f, () => CloseRequested?.Invoke());

            screen = UiKit.CreateRect("Screen", glass.transform, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(0, -h));
            home = UiKit.CreateRect("Home", screen, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var pad = UiKit.Pick(40f, 20f);
            homeGrid = UiKit.CreateRect("Apps", home, Vector2.zero, Vector2.one, new Vector2(pad, pad), new Vector2(-pad, -pad));
            var g = homeGrid.gameObject.AddComponent<GridLayoutGroup>();
            g.cellSize = new Vector2(UiKit.Pick(300f, 220f), UiKit.Pick(290f, 226f));
            g.spacing = new Vector2(24f, 24f);
        }

        private static Button BarButton(Transform parent, string name, string label, float left, float right, Action onClick)
        {
            var b = UiKit.Button(parent, name, label, onClick, UiKit.Pick(24, 22));
            var rt = (RectTransform)b.transform;
            rt.anchorMin = new Vector2(1, 0);
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(left, 6);
            rt.offsetMax = new Vector2(right, -6);
            return b;
        }

        /// <summary>アプリを足す。登録した順にホームに並ぶ。</summary>
        public void Register(ITabletApp app)
        {
            if (app == null) throw new ArgumentNullException(nameof(app));
            if (apps.Any(a => a.App.Id == app.Id)) throw new ArgumentException("アプリ " + app.Id + " は登録済み。");
            var content = UiKit.CreateRect("App_" + app.Id, screen, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            content.gameObject.SetActive(false);
            app.Build(content);
            var entry = new Entry { App = app, Content = content };
            apps.Add(entry);

            var tile = UiKit.Button(homeGrid, "TabletApp_" + app.Id, "", () => Launch(app.Id));
            var half = UiKit.Pick(64f, 46f);
            var top = UiKit.Pick(20f, 14f);
            var icon = UiKit.CreatePanel("Icon", tile.transform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-half, -top - 2 * half), new Vector2(half, -top), new Color(0.16f, 0.42f, 0.62f, 1f));
            icon.raycastTarget = false;
            app.DrawIcon(icon.rectTransform);
            foreach (var i in icon.GetComponentsInChildren<Graphic>()) i.raycastTarget = false;
            var y = top + 2 * half + 6f;
            var lh = UiKit.Pick(44f, 38f);
            UiKit.CreateText("Name", tile.transform, app.Title, UiKit.Pick(28, 24), UiKit.TextColor, TextAnchor.MiddleCenter,
                new Vector2(0, 1), Vector2.one, new Vector2(8, -y - lh), new Vector2(-8, -y));
            UiKit.CreateText("Description", tile.transform, app.Description, 20, UiKit.SubTextColor, TextAnchor.UpperCenter,
                Vector2.zero, Vector2.one, new Vector2(10, 6), new Vector2(-10, -y - lh - 4f));
        }

        /// <summary>ゲームパッドを出す（ホームから始める）。</summary>
        public void Open()
        {
            canvas.gameObject.SetActive(true);
            ShowHome();
        }

        public void Close()
        {
            LeaveApp();
            canvas.gameObject.SetActive(false);
        }

        public void ShowHome()
        {
            LeaveApp();
            home.gameObject.SetActive(true);
            homeButton.gameObject.SetActive(false);
            title.text = "ゲームパッド";
        }

        public void Launch(string id)
        {
            var e = apps.FirstOrDefault(a => a.App.Id == id) ?? throw new KeyNotFoundException("アプリ " + id + " が無い。");
            LeaveApp();
            home.gameObject.SetActive(false);
            homeButton.gameObject.SetActive(true);
            current = e;
            title.text = e.App.Title;
            e.Content.gameObject.SetActive(true);
            e.App.Opened();
        }

        private void LeaveApp()
        {
            if (current == null) return;
            var e = current;
            current = null;
            e.App.Closed();
            e.Content.gameObject.SetActive(false);
        }

        /// <summary>Esc：アプリの中の小さな画面があればそれだけ閉じて true。無ければ false（呼んだ側がゲームパッドを閉じる）。</summary>
        public bool Back() => current != null && current.App.Back();

        public Button FindButton(string name) => canvas.GetComponentsInChildren<Button>(false).FirstOrDefault(b => b.name == name);

        private void OnDestroy()
        {
            foreach (var a in apps) (a.App as IDisposable)?.Dispose();
        }
    }
}
