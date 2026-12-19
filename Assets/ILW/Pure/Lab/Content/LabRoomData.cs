using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Lab.Layout;
using ILW.Learning.Core.Data;

namespace ILW.Lab.Content
{
    /// <summary>研究室で扱う題材の、今の状態。</summary>
    public enum TopicStatus
    {
        /// <summary>予定（まだ作っていない）。</summary>
        Planned,
        /// <summary>作成中（LAB には出さない）。</summary>
        Draft,
        /// <summary>エンジンのテスト・C の検証・内容の確認が終わった（LAB に出す）。</summary>
        Verified,
    }

    /// <summary>研究室で扱う題材（アルゴリズムや機能）1つ。</summary>
    public sealed class LabTopic
    {
        public LabTopic(string title, int stage, TopicStatus status, string algorithmId, string tool = null)
        {
            Title = title;
            Stage = stage;
            Status = status;
            AlgorithmId = algorithmId;
            Tool = tool;
        }

        /// <summary>教材ではなく道具（コード実験室など）のときの名前（Tools に並べたもの）。教材なら null。</summary>
        public string Tool { get; }

        /// <summary>研究室で使える道具の名前（教材の代わりに題材に付けられる）。</summary>
        public static readonly IReadOnlyList<string> Tools = new[] { "code-lab", "lesson-code" };

        public string Title { get; }
        /// <summary>実装の段階（設計書 §10：1 基本〜6 応用。段階の無い機能は 0）。</summary>
        public int Stage { get; }
        public TopicStatus Status { get; }
        /// <summary>教材のアルゴリズム ID（教材ができたら入る。無ければ null）。</summary>
        public string AlgorithmId { get; }
    }

    /// <summary>研究室の教材データ（Resources/Lab/Rooms/&lt;id&gt;.json）。</summary>
    public sealed class LabRoomData
    {
        public LabRoomData(string id, string name, string summary, int order, LabSlot? slot, IReadOnlyList<LabTopic> topics)
        {
            Id = id; Name = name; Summary = summary; Order = order; Slot = slot; Topics = topics;
        }

        public string Id { get; }
        public string Name { get; }
        /// <summary>この研究室で何を学ぶか（不確かなことは書かない）。</summary>
        public string Summary { get; }
        /// <summary>並び順（小さい順に、入口の左手前から時計回りに置く）。</summary>
        public int Order { get; }
        public LabSlot? Slot { get; }
        public IReadOnlyList<LabTopic> Topics { get; }

        /// <summary>LAB に出せる教材がまだ1つも無い。</summary>
        public bool IsPreparing => Topics.All(t => t.Status != TopicStatus.Verified);

        public LabRoomSpec ToSpec() => new LabRoomSpec(Id, Name, Slot);
    }

    /// <summary>教材データの不備（すべて並べる）。</summary>
    public sealed class LabContentException : Exception
    {
        public LabContentException(IEnumerable<string> problems) : base(string.Join("\n", problems)) => Problems = problems.ToList();
        public IReadOnlyList<string> Problems { get; }
    }

    /// <summary>
    /// 研究室の教材データを読む。形式：
    /// { "format": 1, "id": "sorting", "name": "ソート研究室", "order": 2, "slot": "West1"（省略可）,
    ///   "summary": "…", "topics": [ { "title": "バブルソート", "stage": 2, "status": "planned", "algorithm": "sort.bubble"（省略可） } ] }
    /// 知らないキー・足りない項目・型の違いは、1つで止まらずすべて集めて <see cref="LabContentException"/> にする。
    /// </summary>
    public static class LabRoomParser
    {
        public const int Format = 1;

        public static LabRoomData Parse(string json, string source)
        {
            if (json == null) throw new ArgumentNullException(nameof(json));
            var p = new List<string>();
            JsonValue root;
            try { root = JsonValue.Parse(json); }
            catch (JsonFormatException e) { throw new LabContentException(new[] { source + "：JSON の書き方が正しくない：" + e.Message }); }
            if (root.Kind != JsonKind.Object) throw new LabContentException(new[] { source + "：一番外側はオブジェクトであること。" });

            var known = new[] { "format", "id", "name", "order", "slot", "summary", "topics" };
            foreach (var m in root.Members)
                if (!known.Contains(m.Key)) p.Add(source + "：" + m.Key + " は知らないキー。");

            var format = root["format"];
            if (format == null || format.Kind != JsonKind.Number || format.AsNumber != Format) p.Add(source + "：format は " + Format + " であること。");
            var id = Text(root, "id", source, p);
            if (id != null && (id.Length == 0 || id.Any(c => !(c >= 'a' && c <= 'z') && c != '-')))
                p.Add(source + "：id は英小文字とハイフンだけ（" + id + "）。");
            var name = Text(root, "name", source, p);
            var summary = Text(root, "summary", source, p);
            var order = 0;
            var o = root["order"];
            if (o == null || o.Kind != JsonKind.Number || Math.Floor(o.AsNumber) != o.AsNumber) p.Add(source + "：order は整数であること。");
            else order = (int)o.AsNumber;

            LabSlot? slot = null;
            var s = root["slot"];
            if (s != null)
            {
                if (s.Kind != JsonKind.String || s.AsString.Length == 0 || char.IsDigit(s.AsString[0]) || !LabLayout.TryParseSlot(s.AsString, out var parsed))
                    p.Add(source + "：slot は " + string.Join("・", LabLayout.Order) + " のどれか。");
                else slot = parsed;
            }

            var topics = new List<LabTopic>();
            var t = root["topics"];
            if (t == null || t.Kind != JsonKind.Array) p.Add(source + "：topics は配列であること。");
            else
                for (var i = 0; i < t.Items.Count; i++)
                {
                    var item = t.Items[i];
                    var path = source + "：topics[" + i + "]";
                    if (item.Kind != JsonKind.Object) { p.Add(path + " はオブジェクトであること。"); continue; }
                    foreach (var m in item.Members)
                        if (m.Key != "title" && m.Key != "stage" && m.Key != "status" && m.Key != "algorithm" && m.Key != "tool") p.Add(path + "." + m.Key + " は知らないキー。");
                    var title = Text(item, "title", path, p);
                    var st = item["stage"];
                    var stage = 0;
                    if (st == null || st.Kind != JsonKind.Number || Math.Floor(st.AsNumber) != st.AsNumber || st.AsNumber < 0 || st.AsNumber > 6)
                        p.Add(path + ".stage は 0〜6 の整数であること。");
                    else stage = (int)st.AsNumber;
                    var statusText = Text(item, "status", path, p);
                    var status = TopicStatus.Planned;
                    if (statusText != null && !TryStatus(statusText, out status)) p.Add(path + ".status は planned・draft・verified のどれか。");
                    string algorithm = null;
                    var a = item["algorithm"];
                    if (a != null)
                    {
                        if (a.Kind != JsonKind.String || a.AsString.Length == 0) p.Add(path + ".algorithm は文字列であること。");
                        else algorithm = a.AsString;
                    }
                    string tool = null;
                    var tv = item["tool"];
                    if (tv != null)
                    {
                        if (tv.Kind != JsonKind.String || !LabTopic.Tools.Contains(tv.AsString)) p.Add(path + ".tool は " + string.Join("・", LabTopic.Tools) + " のどれか。");
                        else tool = tv.AsString;
                    }
                    if (tool != null && algorithm != null) p.Add(path + "：algorithm と tool は片方だけ書く。");
                    if (status == TopicStatus.Verified && algorithm == null && tool == null) p.Add(path + "：verified の題材には algorithm（教材の ID）か tool（道具の名前）が必要。");
                    topics.Add(new LabTopic(title, stage, status, algorithm, tool));
                }

            if (p.Count > 0) throw new LabContentException(p);
            return new LabRoomData(id, name, summary, order, slot, topics);
        }

        private static bool TryStatus(string text, out TopicStatus status)
        {
            switch (text)
            {
                case "planned": status = TopicStatus.Planned; return true;
                case "draft": status = TopicStatus.Draft; return true;
                case "verified": status = TopicStatus.Verified; return true;
                default: status = TopicStatus.Planned; return false;
            }
        }

        private static string Text(JsonValue obj, string key, string path, List<string> p)
        {
            var v = obj[key];
            if (v == null || v.Kind != JsonKind.String || string.IsNullOrWhiteSpace(v.AsString)) { p.Add(path + "：" + key + " は空でない文字列であること。"); return null; }
            return v.AsString;
        }

        /// <summary>複数の研究室を読み、ID の重複・並び順の重複も調べる。並び順に並べて返す。</summary>
        public static IReadOnlyList<LabRoomData> ParseAll(IEnumerable<(string fileName, string text)> files)
        {
            var p = new List<string>();
            var rooms = new List<LabRoomData>();
            foreach (var (fileName, text) in files)
            {
                try
                {
                    var r = Parse(text, fileName);
                    if (r.Id + ".json" != fileName && r.Id != fileName) p.Add(fileName + "：ファイル名と id（" + r.Id + "）が違う。");
                    rooms.Add(r);
                }
                catch (LabContentException e) { p.AddRange(e.Problems); }
            }
            foreach (var g in rooms.GroupBy(r => r.Id).Where(g => g.Count() > 1)) p.Add("研究室 " + g.Key + " が2つある。");
            foreach (var g in rooms.GroupBy(r => r.Order).Where(g => g.Count() > 1)) p.Add("order " + g.Key + " が重なっている：" + string.Join("・", g.Select(r => r.Id)));
            if (p.Count > 0) throw new LabContentException(p);
            return rooms.OrderBy(r => r.Order).ToList();
        }
    }
}
