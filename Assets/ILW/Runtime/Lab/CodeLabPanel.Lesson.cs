using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using ILW.LearningUI;
using UnityEngine;
using UnityEngine.UI;

namespace ILW.Lab.Runtime
{
    /// <summary>コード実験室で開ける、教材の C のコード（教材のコード ＋ 試すための main。Pure の LessonProgram で作る）。</summary>
    public sealed class LessonCodeEntry
    {
        public string Lesson, LessonTitle, Room, Variant, VariantLabel;
        /// <summary>教材のままのプログラム。</summary>
        public string Original;
        /// <summary>書き換えたものを保存する場所（ProgressRecord.LessonCodeSlot）。</summary>
        public string Slot;
    }

    /// <summary>
    /// コード実験室の、教材の C のコードを書き換えて試す部分（Phase 6e）。
    /// 書き換えたものは、ほかのコードへ移るとき・実行するとき・閉じるときに、教材の変種ごとの場所へ自動で保存する
    /// （教材のままに戻したら、その場所は消す）。行ごとの実行した回数（行番号の左）もここ。
    /// </summary>
    public sealed partial class CodeLabPanel
    {
        private RectTransform pickerPanel, pickerList;
        private Button pickerButton, resetButton;
        private Text sourceText, pickerHint;

        /// <summary>開ける教材のコード（ゲームが研究室のデータから作って渡す）。</summary>
        public IReadOnlyList<LessonCodeEntry> LessonCodes { get; set; } = Array.Empty<LessonCodeEntry>();
        /// <summary>今開いている教材のコード（ひな形・保存したコードなら null）。</summary>
        public LessonCodeEntry CurrentLesson { get; private set; }
        public bool PickerOpen => pickerPanel != null && pickerPanel.gameObject.activeSelf;
        public string SourceShownText => sourceText.text;

        private void BuildLessonControls(Transform right)
        {
            var row = UiKit.Row(right, "LessonRow", UiKit.Pick(38f, 46f));
            pickerButton = UiKit.Button(row, "LessonPicker", "教材のコードを開く", () => ShowPicker(!PickerOpen), UiKit.Pick(17, 20));
            resetButton = UiKit.Button(row, "LessonReset", "教材のままに戻す", ResetLesson, UiKit.Pick(17, 20));
            sourceText = UiKit.Label(right, "Source", "", 16, UiKit.SubTextColor);
        }

        private void BuildPicker(Transform t)
        {
            pickerPanel = UiKit.CreatePanel("LessonPickerPanel", t, new Vector2(EditorRight, 0), new Vector2(MemoryRight, 1), new Vector2(8, 110), new Vector2(-8, -104), new Color(0.10f, 0.13f, 0.19f, 1f)).rectTransform;
            UiKit.MakeColumn(pickerPanel, 6f, 12);
            UiKit.Heading(pickerPanel, "教材の C のコード");
            pickerHint = UiKit.Label(pickerPanel, "PickerHint", "教材のコードに、試すための main をつないで開く。書き換えたものは教材の書き方ごとに自動で保存する（★ は書き換えあり）。", 15, UiKit.SubTextColor);
            pickerList = UiKit.ScrollColumn(pickerPanel, "PickerList", 4f);
            // スマホ：一覧が知らせ（「もう一度押す」など）の欄を隠すので、一覧の中にも出す
            if (UiKit.SmallScreen) pickerMessage = UiKit.Label(pickerPanel, "PickerMessage", "", 18, UiKit.WarningColor);
            var close = UiKit.Button(pickerPanel, "PickerClose", "閉じる", () => ShowPicker(false), UiKit.Pick(17, 20));
            UiKit.Height(close, UiKit.Pick(36f, 44f));
            pickerPanel.gameObject.SetActive(false);
        }

        public void ShowPicker(bool show)
        {
            if (pickerPanel == null) return;
            if (show && (Status == RunStatus.Running || Status == RunStatus.Debugging)) { messageText.text = "実行中は開けません（先に「止める」）。"; return; }
            pickerPanel.gameObject.SetActive(show);
            if (show) RefreshPicker();
        }

        private void RefreshPicker()
        {
            for (var i = pickerList.childCount - 1; i >= 0; i--) Destroy(pickerList.GetChild(i).gameObject);
            if (LessonCodes.Count == 0) { UiKit.Label(pickerList, "NoLessons", "（開ける教材のコードがありません）", 15, UiKit.WarningColor); return; }
            string room = null, lesson = null;
            foreach (var e in LessonCodes)
            {
                if (e.Room != room) { room = e.Room; UiKit.Label(pickerList, "Room", room, 17, UiKit.SectionColor); }
                var entry = e;
                var edited = progress?.Code(e.Slot) != null;
                var title = (e.Lesson != lesson ? e.LessonTitle : "　〃") + "：" + ShortLabel(e.VariantLabel) + (edited ? "　★" : "");
                lesson = e.Lesson;
                var b = UiKit.Button(pickerList, "LessonCode_" + e.Lesson + "_" + e.Variant, title, () => OpenLessonCode(entry.Lesson, entry.Variant), 15);
                var label = b.GetComponentInChildren<Text>();
                label.alignment = TextAnchor.MiddleLeft;
                label.resizeTextForBestFit = false;
                label.fontSize = UiKit.Pick(15, 20);
                UiKit.Height(b, UiKit.Pick(32f, 44f));
                if (CurrentLesson == e) UiKit.SetButtonColor(b, new Color(0.20f, 0.35f, 0.55f, 1f));
            }
        }

        /// <summary>変種の説明の、かっこの前まで（一覧を短くする）。</summary>
        private static string ShortLabel(string label)
        {
            var k = label.IndexOf('（');
            return k > 0 ? label.Substring(0, k) : label;
        }

        /// <summary>
        /// 教材のコードを開く。書き換えて保存したものがあればそれを開く。今のコードを書き換えて保存していないときは、
        /// もう一度同じものを押したときだけ開く（黙って消さない）。開けたら true。
        /// </summary>
        public bool OpenLessonCode(string lesson, string variant)
        {
            var e = LessonCodes.FirstOrDefault(x => x.Lesson == lesson && x.Variant == variant);
            if (e == null) { messageText.text = "教材 " + lesson + " の " + variant + " のコードはありません。"; return false; }
            if (CurrentLesson == e) { ShowPicker(false); return true; }
            if (!Confirm("lesson:" + lesson + "/" + variant, "今のコードは消えます。教材のコードを開くなら、もう一度「" + e.LessonTitle + "：" + ShortLabel(e.VariantLabel) + "」を押す（残すなら先に保存）。"))
            {
                if (!PickerOpen && Status != RunStatus.Running && Status != RunStatus.Debugging) ShowPicker(true);
                return false;
            }
            var saved = progress?.Code(e.Slot);
            SetCode(saved ?? e.Original);
            CurrentLesson = e;
            messageText.text = saved != null
                ? "前に書き換えた「" + e.LessonTitle + "」のコードを開いた。教材のままに戻すなら「教材のままに戻す」。"
                : "「" + e.LessonTitle + "」の C のコード（" + ShortLabel(e.VariantLabel) + "）の下に、試すための main をつないだ。書き換えたものは自動で保存する。";
            ShowPicker(false);
            ShowPane(SmallPane.Code);
            RefreshSource();
            return true;
        }

        /// <summary>教材のままに戻す。書き換えてあれば、もう一度押したときだけ戻す。</summary>
        public void ResetLesson()
        {
            if (CurrentLesson == null || Status == RunStatus.Running || Status == RunStatus.Debugging) return;
            var e = CurrentLesson;
            if (editor.text != e.Original && pendingConfirm != "reset")
            {
                pendingConfirm = "reset";
                messageText.text = "書き換えたものは消えます。教材のままに戻すなら、もう一度「教材のままに戻す」を押す。";
                return;
            }
            pendingConfirm = null;
            SetCode(e.Original);
            CurrentLesson = e;
            progress?.SetCode(e.Slot, null);
            persist?.Invoke();
            messageText.text = "教材のままに戻した。";
            RefreshSource();
        }

        /// <summary>今の教材のコードを、変種ごとの場所へ保存する（教材のままなら場所を消す）。</summary>
        private void StoreLesson()
        {
            if (CurrentLesson == null || progress == null) return;
            var text = editor.text;
            var old = progress.Code(CurrentLesson.Slot);
            var next = text == CurrentLesson.Original ? null : text;
            if (old == next) return;
            if (next != null && next.Length > Save.ProgressRecord.MaxCodeLength)
            {
                messageText.text = "コードが長すぎて保存できません（" + Save.ProgressRecord.MaxCodeLength + " 文字まで）。";
                return;
            }
            progress.SetCode(CurrentLesson.Slot, next);
            if (persist != null && !persist()) messageText.text = "書き換えた教材のコードを、保存データのファイルに書けませんでした（ゲームを終えると消えます）。";
            dirty = false;
        }

        private void RefreshSource()
        {
            if (sourceText == null) return;
            pickerButton.interactable = Status != RunStatus.Running && Status != RunStatus.Debugging && LessonCodes.Count > 0;
            resetButton.interactable = CurrentLesson != null && Status != RunStatus.Running && Status != RunStatus.Debugging;
            if (CurrentLesson == null) { sourceText.text = "開いているコード：ひな形・自由なコード"; return; }
            var edited = editor.text != CurrentLesson.Original;
            sourceText.text = "開いているコード：教材「" + CurrentLesson.LessonTitle + "」の " + ShortLabel(CurrentLesson.VariantLabel)
                              + (edited ? "（書き換えあり・自動で保存）" : "（教材のまま）");
        }

        /// <summary>行番号の左の数（その行を実行した回数＝1 歩の区切りを通った回数。Machine.LineCounts）。実行したコードと今のコードが同じときだけ出す。</summary>
        private string LineCountsText(int lines)
        {
            if (machine == null || runSource == null || editor.text != runSource) return "";
            var counts = machine.LineCounts;
            if (counts.Count == 0) return "";
            var sb = new StringBuilder();
            for (var i = 1; i <= lines; i++)
            {
                if (i > 1) sb.Append('\n');
                if (counts.TryGetValue(i, out var c) && c > 0) sb.Append(c.ToString(CultureInfo.InvariantCulture));
            }
            return sb.ToString();
        }

        /// <summary>行番号の左に出している、行 line を実行した回数（出していなければ 0）。</summary>
        public long ShownLineCount(int line)
        {
            var parts = lineCounts.text.Split('\n');
            return line >= 1 && line <= parts.Length && long.TryParse(parts[line - 1], out var v) ? v : 0;
        }
    }
}
