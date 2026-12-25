using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using ILW.Assessment;
using ILW.Experiments;
using ILW.Lessons.Info.Security;
using ILW.Models.Info.Networks;
using ILW.Models.Info.Security;
using ILW.Models.Math.Numbers;
using NUnit.Framework;

namespace ILW.Tests.Pure.Learning
{
    /// <summary>ネットワークとセキュリティの計算（手計算の例：docs/content/sec-s8）と、確認問題を画面の文だけから解き直す検査。</summary>
    public class SecurityLessonTests
    {
        internal static IEnumerable<SingleChoice> Questions<T>(string kind, int seeds = 200) where T : LabLesson, new()
        {
            var l = LabLessonTests.Load<T>();
            for (var s = 0; s < seeds; s++) yield return (SingleChoice)l.CreateExercise(kind, s);
        }

        internal static string Correct(SingleChoice e) => e.Choices.Single(c => c.Id == e.Correct).Label;
        /// <summary>文に出てくる数（桁の区切りと全角のマイナスも読む）。</summary>
        internal static double[] Numbers(string s) => Regex.Matches(s.Replace('−', '-').Replace(",", ""), @"(-?\d+(?:\.\d+)?)(?:×10\^(-?\d+))?").Cast<Match>().Select(m => double.Parse(m.Groups[1].Value + (m.Groups[2].Success ? "e" + m.Groups[2].Value : ""), CultureInfo.InvariantCulture)).ToArray();
        internal static void Check(SingleChoice e, double answer, double relative = 1e-9)
        {
            var size = System.Math.Max(System.Math.Abs(answer), 1e-12);
            Assert.AreEqual(answer, Numbers(Correct(e))[0], size * relative, e.Prompt + " → " + Correct(e));
            foreach (var c in e.Choices.Where(c => c.Id != e.Correct)) Assert.Greater(System.Math.Abs(Numbers(c.Label)[0] - answer), size * relative, e.Prompt + " の間違い " + c.Label);
        }

        // ---- ネットワークの基礎 ----

        [Test]
        public void サブネットとフレームと経路は_手計算の例と同じ()
        {
            uint a = Ipv4.Address(192, 0, 2, 70), b = Ipv4.Address(192, 0, 2, 100);
            Assert.AreEqual("255.255.255.192", Ipv4.Text(Ipv4.Mask(26))); Assert.AreEqual("192.0.2.64", Ipv4.Text(Ipv4.Network(a, 26))); Assert.AreEqual("192.0.2.127", Ipv4.Text(Ipv4.Broadcast(a, 26)));
            Assert.IsTrue(Ipv4.SameNetwork(a, b, 26)); Assert.IsFalse(Ipv4.SameNetwork(a, b, 27)); Assert.AreEqual(62, Ipv4.Hosts(26)); Assert.AreEqual(30, Ipv4.Hosts(27)); Assert.AreEqual(16777214, Ipv4.Hosts(8));
            var e = new Encapsulation(3000);
            CollectionAssert.AreEqual(new[] { 1460, 1460, 80 }, e.Payloads); Assert.AreEqual(3174, e.Total); Assert.AreEqual(0.945180, e.Efficiency, 5e-7);
            Assert.AreEqual(1, new Encapsulation(1460).Frames); Assert.AreEqual(2, new Encapsulation(1461).Frames);
            Assert.AreEqual("C", Route.Choose(InternetLesson.Table, Ipv4.Address(198, 51, 100, 180)).To);
            Assert.AreEqual("D", Route.Choose(InternetLesson.Table, Ipv4.Address(198, 51, 100, 200)).To); Assert.AreEqual("A", Route.Choose(InternetLesson.Table, Ipv4.Address(203, 0, 113, 1)).To);
            Assert.IsNull(Route.Choose(InternetLesson.Table.Skip(1), Ipv4.Address(203, 0, 113, 1)));
        }

        [Test]
        public void TCPの番号は_手計算の例と同じで_どれが失われても最後は全部届く()
        {
            var x = TcpExchange.Run(1000, 5000, 1000, 2);
            CollectionAssert.AreEqual(new long[] { 1001, 2001, 2001, 4001 }, x.Where(s => !s.FromClient).Select(s => s.Ack));
            CollectionAssert.AreEqual(new long[] { 1001, 2001, 3001, 2001 }, x.Where(s => s.Flags == "DATA").Select(s => s.Seq));
            for (var lost = 0; lost <= 3; lost++) Assert.AreEqual(4001, TcpExchange.Run(1000, 5000, 1000, lost).Last().Ack);
            CollectionAssert.AreEqual(new long[] { 1001, 1001, 1001, 4001 }, TcpExchange.Run(1000, 5000, 1000, 1).Where(s => !s.FromClient).Select(s => s.Ack));
        }

        [Test]
        public void ネットワークの確認問題は_文だけから解き直しても同じ答えになる()
        {
            uint Address(string s) { var p = s.Split('.').Select(int.Parse).ToArray(); return Ipv4.Address(p[0], p[1], p[2], p[3]); }
            // 番地を 0 から 1 つずつ区切って、どの組に入るかを数える（マスクを使わない）
            long Group(string s, int p) => (long)System.Math.Floor(Address(s) / System.Math.Pow(2, 32 - p));
            var same = 0;
            foreach (var e in Questions<InternetLesson>("subnet"))
            {
                var m = Regex.Matches(e.Prompt, @"([\d.]+)/(\d+)").Cast<Match>().ToArray();
                Assert.AreNotEqual(m[0].Groups[1].Value, m[1].Groups[1].Value);
                var p = int.Parse(m[0].Groups[2].Value);
                foreach (var x in m) { var offset = Address(x.Groups[1].Value) % System.Math.Pow(2, 32 - p); Assert.IsTrue(offset > 0 && offset < System.Math.Pow(2, 32 - p) - 1, e.Prompt); }
                var right = Group(m[0].Groups[1].Value, p) == Group(m[1].Groups[1].Value, p);
                Assert.AreEqual(right ? "同じネットワークなので、直接届ける" : "違うネットワークなので、ルータに渡す", Correct(e), e.Prompt);
                if (right) same++;
            }
            Assert.That(same, Is.InRange(60, 140));
            foreach (var e in Questions<InternetLesson>("hosts")) Check(e, System.Math.Pow(2, 32 - Numbers(e.Prompt)[0]) - 2);
            foreach (var e in Questions<InternetLesson>("total")) { var d = Numbers(e.Prompt)[0]; var n = 0; for (var rest = d; rest > 0; rest -= 1460) n++; Check(e, d + 58 * n); }
            foreach (var e in Questions<InternetLesson>("ack")) { var n = Numbers(e.Prompt); Check(e, n[0] + 1 + n[1]); }
            foreach (var e in Questions<InternetLesson>("route"))
            {
                var rows = Regex.Matches(e.Prompt, @"([\d.]+)/(\d+) → (\w)").Cast<Match>().Select(m => (net: Address(m.Groups[1].Value), p: int.Parse(m.Groups[2].Value), to: m.Groups[3].Value)).ToArray();
                var dst = Address(Regex.Match(e.Prompt, @"宛先 ([\d.]+)").Groups[1].Value);
                Assert.AreEqual(4, rows.Length);
                var best = rows.Where(r => dst >= r.net && dst < r.net + System.Math.Pow(2, 32 - r.p)).OrderBy(r => r.p).Last();
                Assert.AreEqual("出口 " + best.to, Correct(e), e.Prompt);
            }
        }

        // ---- リスク管理 ----

        [Test]
        public void リスクの値と予想損失は_手計算の例と同じ()
        {
            var before = new[] { new RiskScore(3, 5), new RiskScore(4, 3), new RiskScore(4, 4), new RiskScore(5, 2) };
            CollectionAssert.AreEqual(new[] { 15, 12, 16, 10 }, before.Select(x => x.Value)); CollectionAssert.AreEqual(new[] { 2, 1, 2, 1 }, before.Select(x => x.Level));
            var all = RiskLesson.Measures;
            Assert.AreEqual(0b1011, Countermeasure.Best(before, all, 50)); Assert.AreEqual(50, Countermeasure.CostOf(all, 0b1011));
            CollectionAssert.AreEqual(new[] { 5, 4, 16, 4 }, Countermeasure.After(before, all, 0b1011).Select(x => x.Value)); CollectionAssert.AreEqual(new[] { 5, 12, 8, 10 }, Countermeasure.After(before, all, 0b0101).Select(x => x.Value));
            Assert.AreEqual(525000, new ExpectedLoss(6000000, 0.35, 0.25).Annual, 1e-6);
            Assert.AreEqual(254167, new ExpectedLoss(2500000, 0.4, 2.0 / 3).Annual - new ExpectedLoss(2500000, 0.15, 1.0 / 6).Annual - 350000, 0.5);
            // 対策で点数が上がることはない
            foreach (var m in all) for (var l = 1; l <= 5; l++) for (var i = 1; i <= 5; i++) Assert.LessOrEqual(m.Apply(new RiskScore(l, i)).Value, l * i);
        }

        [Test]
        public void リスクの確認問題は_文だけから解き直しても同じ答えになる()
        {
            foreach (var e in Questions<RiskLesson>("ale")) { var n = Numbers(e.Prompt); Check(e, n[0] * n[2] / 100 / n[3], 0.001); }
            foreach (var e in Questions<RiskLesson>("benefit")) { var n = Numbers(e.Prompt); Check(e, n[0] - n[1] - n[2]); }
            foreach (var kind in new[] { "cia", "role", "response" })
            {
                var all = Questions<RiskLesson>(kind).ToArray();
                Assert.AreEqual(kind == "response" ? 8 : 9, all.Select(e => e.Prompt).Distinct().Count(), kind + " はすべての例文が出る");
                Assert.AreEqual(kind == "response" ? 4 : 3, all.Select(Correct).Distinct().Count());
            }
            // 例文の中の目印から判断し直す
            foreach (var e in Questions<RiskLesson>("cia")) Assert.AreEqual(Regex.IsMatch(e.Prompt, "使えなく|開かなく|入れなく") ? "可用性" : Regex.IsMatch(e.Prompt, "書き換わ|変えて|入れ替わ") ? "完全性" : "機密性", Correct(e), e.Prompt);
            foreach (var e in Questions<RiskLesson>("role")) { var t = Regex.Match(e.Prompt, "「(.+?)」").Groups[1].Value; Assert.AreEqual(Regex.IsMatch(t, "データ|サイト|記録") ? "資産" : Regex.IsMatch(t, "故障|忘れ|まちがい") ? "脅威" : "脆弱性", Correct(e), e.Prompt); }
        }

        // ---- 共通鍵暗号とハッシュ関数 ----

        [Test]
        public void 学習用の暗号は_どの鍵でも1対1で_どちらのモードも元に戻せる()
        {
            for (var key = 0; key < 256; key++)
            {
                Assert.AreEqual(256, Enumerable.Range(0, 256).Select(x => ToyCipher.Encrypt(key, x)).Distinct().Count(), "鍵 " + key);
                for (var x = 0; x < 256; x += 5) Assert.AreEqual(x, ToyCipher.Decrypt(key, ToyCipher.Encrypt(key, x)));
                var plain = SymmetricLesson.Plain(key % 4);
                CollectionAssert.AreEqual(plain, ToyCipher.CbcDecrypt(key, 77, ToyCipher.Cbc(key, 77, plain)));
                CollectionAssert.AreEqual(plain, ToyCipher.Ecb(key, plain).Select(c => ToyCipher.Decrypt(key, c)));
            }
        }

        [Test]
        public void SHA256とHMACは_標準の実装と同じ()
        {
            Assert.AreEqual("ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad", Sha256.Hex(Sha256.Hash("abc")), "FIPS 180-4 の例");
            using (var h = System.Security.Cryptography.SHA256.Create())
                for (var n = 0; n < 200; n++) { var d = Enumerable.Range(0, n).Select(i => (byte)(i * 37 + n)).ToArray(); CollectionAssert.AreEqual(h.ComputeHash(d), Sha256.Hash(d), n.ToString()); }
            foreach (var n in new[] { 0, 8, 64, 65, 131 })
            {
                var key = Enumerable.Range(0, n).Select(i => (byte)(i + 1)).ToArray();
                using (var h = new System.Security.Cryptography.HMACSHA256(key)) CollectionAssert.AreEqual(h.ComputeHash(new byte[] { 1, 2, 3 }), Sha256.Hmac(key, new byte[] { 1, 2, 3 }), n.ToString());
            }
            Assert.AreEqual(8, Sha256.Distance(new byte[] { 0xA3, 0x5C }, new byte[] { 0x6D, 0x19 }));
        }

        [Test]
        public void 偶然の一致の確率は_手計算の例と同じで_式と積の計算がつながる()
        {
            Assert.AreEqual(0.0385314, Birthday.Collision(8, 5), 1e-7); Assert.AreEqual(301.417, Birthday.Half(16), 1e-3); Assert.AreEqual(77162.7, Birthday.Half(32), 0.1);
            Assert.AreEqual(1, Birthday.Collision(8, 257)); Assert.AreEqual(0, Birthday.Collision(8, 1));
            foreach (var bits in new[] { 20, 26, 32 }) foreach (var k in new long[] { 2001, 5000, 50000, 200000 })
            {
                double log = 0, n = System.Math.Pow(2, bits);
                for (long i = 1; i < k; i++) log += System.Math.Log(1 - i / n);
                Assert.AreEqual(1 - System.Math.Exp(log), Birthday.Collision(bits, k), 1e-5, bits + " " + k);
            }
        }

        [Test]
        public void 書き換えに気づくのは_途中の人が正しい値を作れないときだけ()
        {
            var l = LabLessonTests.Load<SymmetricLesson>();
            foreach (var (check, tamper, found) in new[] { (0, 0, false), (0, 1, true), (0, 2, false), (0, 3, false), (1, 0, false), (1, 1, true), (1, 2, true), (1, 3, false) })
            {
                var v = l.Presets[0].Values.ToDictionary(x => x.Key, x => x.Value); v["mode"] = 2; v["check"] = check; v["tamper"] = tamper;
                Assert.IsTrue(l.TrySetAll(v).Accepted); Assert.AreEqual(found, ((SymmetricResult)l.CurrentSnapshot.Result).Found, check + " " + tamper);
            }
        }

        [Test]
        public void 共通鍵暗号の確認問題は_文だけから解き直しても同じ答えになる()
        {
            foreach (var e in Questions<SymmetricLesson>("cbc"))
            {
                var m = Regex.Matches(e.Prompt, "[01]{4}").Cast<Match>().Select(x => x.Value).ToArray();
                Assert.AreEqual(string.Concat(m[0].Zip(m[1], (a, b) => a == b ? '0' : '1')), Correct(e), e.Prompt);
            }
            foreach (var e in Questions<SymmetricLesson>("hamming"))
            {
                var m = Regex.Match(e.Prompt, "進数 ([0-9A-F]{4}) と ([0-9A-F]{4})");
                int a = System.Convert.ToInt32(m.Groups[1].Value, 16), b = System.Convert.ToInt32(m.Groups[2].Value, 16);
                Check(e, Enumerable.Range(0, 16).Count(i => (a >> i & 1) != (b >> i & 1)));
            }
            foreach (var e in Questions<SymmetricLesson>("birthday"))
            {
                var bits = (int)Numbers(e.Prompt)[0];
                if (bits <= 40) Assert.That(1 - System.Math.Exp(-System.Math.Pow(Numbers(Correct(e))[0], 2) / 2 / System.Math.Pow(2, bits)), Is.InRange(0.45, 0.55), e.Prompt);
                foreach (var c in e.Choices.Where(c => c.Id != e.Correct)) Assert.That(1 - System.Math.Exp(-System.Math.Pow(Numbers(c.Label)[0], 2) / 2 / System.Math.Pow(2, bits)), Is.Not.InRange(0.3, 0.7), e.Prompt);
            }
            foreach (var e in Questions<SymmetricLesson>("tamper")) Assert.AreEqual(Regex.IsMatch(e.Prompt, "それに合う|作り直した") ? "気づけない" : "気づく", Correct(e), e.Prompt);
            foreach (var e in Questions<SymmetricLesson>("purpose")) Assert.AreEqual(Regex.IsMatch(e.Prompt, "中身を隠し|読まれない|中身を見られず") ? "認証つき暗号を使う" : e.Prompt.Contains("鍵を共有する") ? "MAC を付ける" : "ハッシュ値を比べる", Correct(e), e.Prompt);
        }

        // ---- 公開鍵暗号とデジタル署名 ----

        [Test]
        public void 鍵交換とRSAと署名は_手計算の例と同じ()
        {
            Assert.AreEqual((8, 19, 2, 2), (Integers.Power(5, 6, 23), Integers.Power(5, 15, 23), Integers.Power(19, 6, 23), Integers.Power(8, 15, 23)));
            var l = LabLessonTests.Load<PublicKeyLesson>();
            PublicKeyResult Set(params (string, int)[] x) { var v = l.Presets[0].Values.ToDictionary(p => p.Key, p => p.Value); foreach (var (k, n) in x) v[k] = n; Assert.IsTrue(l.TrySetAll(v).Accepted); return (PublicKeyResult)l.CurrentSnapshot.Result; }
            var r = Set(("mode", 1));
            Assert.AreEqual((187, 160, 23, 146, 5), (r.N, r.Phi, r.D.Value, r.C, r.Back));
            Assert.AreEqual(177, Integers.Power(12, 23, 187)); Assert.AreEqual(12, Integers.Power(177, 7, 187));
            // どの組でも、鍵が作れれば復号で元に戻り、署名が確かめられる
            for (var p = 0; p < 14; p++) for (var q = 0; q < 14; q++) for (var e = 0; e < 6; e++)
            {
                r = Set(("mode", 1), ("p", p), ("q", q), ("e", e), ("m", 14));
                Assert.AreEqual(p != q && Integers.Gcd(r.E, r.Phi) == 1, r.Ready);
                if (!r.Ready) continue;
                Assert.AreEqual(1, r.E * r.D.Value % r.Phi); if (r.M < r.N) Assert.AreEqual(14, r.Back); Assert.AreEqual(r.Hash, Integers.Power(r.Signature, r.E, r.N));
            }
            // すりかえが無ければ鍵は一致し、あれば途中の人の鍵とそれぞれ一致する
            for (var g = 0; g < PublicKeyLesson.Groups.Length; g++) for (var a = 1; a <= 100; a += 7) for (var b = 1; b <= 100; b += 9)
            {
                r = Set(("group", g), ("a", a), ("b", b)); Assert.AreEqual(r.KeyA, r.KeyB);
                r = Set(("group", g), ("a", a), ("b", b), ("middle", 1)); Assert.AreEqual(Integers.Power(r.PublicA, PublicKeyLesson.MiddleSecret, r.P), r.KeyA); Assert.AreEqual(Integers.Power(r.PublicB, PublicKeyLesson.MiddleSecret, r.P), r.KeyB);
            }
            foreach (var (p, g) in PublicKeyLesson.Groups) Assert.AreEqual(p - 1, Integers.Powers(g, p, p - 1).Distinct().Count(), g + " は p = " + p + " のすべての余りを作る");
        }

        [Test]
        public void 証明書は_4つの点がすべてそろったときだけ受け入れる()
        {
            Assert.IsTrue(new CertificateChain(2026, true, true, true).Accepted); Assert.IsTrue(new CertificateChain(2027, true, true, true).Accepted);
            foreach (var y in new[] { 2020, 2025, 2028, 2035 }) Assert.IsFalse(new CertificateChain(y, true, true, true).Accepted);
            Assert.IsFalse(new CertificateChain(2026, false, true, true).Accepted); Assert.IsFalse(new CertificateChain(2026, true, false, true).Accepted); Assert.IsFalse(new CertificateChain(2026, true, true, false).Accepted);
        }

        [Test]
        public void 公開鍵暗号の確認問題は_文だけから解き直しても同じ答えになる()
        {
            int Slow(int x, int n, int p) { var y = 1; for (var i = 0; i < n; i++) y = y * x % p; return y; }
            foreach (var kind in new[] { "public", "shared" }) foreach (var e in Questions<PublicKeyLesson>(kind)) { var n = Numbers(e.Prompt).Select(x => (int)x).ToArray(); Check(e, Slow(n[1], n[2], n[0])); }
            foreach (var e in Questions<PublicKeyLesson>("private"))
            {
                var n = Numbers(e.Prompt).Select(x => (int)x).ToArray(); var f = (n[0] - 1) * (n[1] - 1);
                Check(e, Enumerable.Range(1, f - 1).Single(d => d * n[2] % f == 1));
                foreach (var c in e.Choices.Where(c => c.Id != e.Correct)) Assert.AreNotEqual(1, (long)Numbers(c.Label)[0] * n[2] % f, e.Prompt);
            }
            foreach (var e in Questions<PublicKeyLesson>("certificate"))
            {
                var t = e.Prompt; var year = int.Parse(Regex.Match(t, @"(\d{4}) 年につなぐ").Groups[1].Value);
                var bad = new List<string>();
                if (year < 2026 || year > 2027) bad.Add("期限の外"); if (t.Contains("証明書と違う")) bad.Add("名前が違う"); if (t.Contains("合わない")) bad.Add("署名が合わない"); if (t.Contains("一覧に無い")) bad.Add("信頼する一覧に無い");
                Assert.LessOrEqual(bad.Count, 1); Assert.AreEqual(bad.Count == 0 ? "問題は無い" : bad[0], Correct(e), t);
            }
            foreach (var e in Questions<PublicKeyLesson>("which")) Assert.AreEqual((e.Prompt.Contains("署名") ? "送る人の" : "受け取る人の") + (e.Prompt.Contains("元に戻す") || e.Prompt.Contains("署名を作る") ? "秘密鍵" : "公開鍵"), Correct(e), e.Prompt);
        }

        // ---- 認証とアクセス制御 ----

        [Test]
        public void パスワードの時間と権限の数は_手計算の例と同じ()
        {
            Assert.AreEqual(50, PasswordSearch.AverageSeconds(10, 8, 1e6), 1e-9); Assert.AreEqual(1.09170e8, PasswordSearch.AverageSeconds(62, 8, 1e6), 1e3); Assert.AreEqual(15445.8, PasswordSearch.AverageSeconds(26, 6, 1e4), 0.05);
            Assert.AreEqual(437.066, PasswordSearch.Count(26, 12) / PasswordSearch.Count(62, 8), 1e-3);
            Assert.AreEqual("3.46 年", AccessLesson.Time(PasswordSearch.AverageSeconds(62, 8, 1e6))); Assert.AreEqual("4.29 時間", AccessLesson.Time(15445.8)); Assert.AreEqual("50 秒", AccessLesson.Time(50));
            Assert.AreEqual((0, 0), (Permissions.Extra(AccessLesson.Roles[0], AccessLesson.Duties[0]), Permissions.Missing(AccessLesson.Roles[0], AccessLesson.Duties[0])));
            CollectionAssert.AreEqual(new[] { 4, 6, 8 }, AccessLesson.Roles.Select(Permissions.Count)); CollectionAssert.AreEqual(new[] { 0, 2, 4 }, AccessLesson.Roles.Select(r => Permissions.Extra(r, AccessLesson.Duties[0])));
        }

        [Test]
        public void ソルトが無いときだけ_同じパスワードの保存値が同じになる()
        {
            var l = LabLessonTests.Load<AccessLesson>();
            foreach (var (same, salt, kinds) in new[] { (0, 0, 4), (1, 0, 3), (2, 0, 1), (0, 1, 4), (1, 1, 4), (2, 1, 4) })
            {
                var v = l.Presets[0].Values.ToDictionary(p => p.Key, p => p.Value); v["mode"] = 1; v["same"] = same; v["salt"] = salt;
                Assert.IsTrue(l.TrySetAll(v).Accepted); Assert.AreEqual(kinds, ((AccessResult)l.CurrentSnapshot.Result).Stored.Distinct().Count());
            }
        }

        [Test]
        public void 認証の確認問題は_文だけから解き直しても同じ答えになる()
        {
            foreach (var e in Questions<AccessLesson>("average"))
            {
                var n = Numbers(e.Prompt); double all = 1; for (var i = 0; i < n[1]; i++) all *= n[0];
                Assert.AreEqual(1, n[2]); Check(e, all / 2 / n[3], 0.001);
            }
            foreach (var e in Questions<AccessLesson>("longer")) { var n = Numbers(e.Prompt); double x = 1; for (var i = n[1]; i < n[2]; i++) x *= n[0]; Check(e, x); }
            foreach (var e in Questions<AccessLesson>("excess")) { var m = Regex.Matches(e.Prompt, "「(.+?)」").Cast<Match>().Select(x => x.Groups[1].Value.Split('、')).ToArray(); Check(e, m[0].Except(m[1]).Count()); }
            foreach (var e in Questions<AccessLesson>("factors"))
            {
                var t = e.Prompt; var n = (Regex.IsMatch(t, "パスワード|暗証番号") ? 1 : 0) + (Regex.IsMatch(t, "認証アプリ|IC カード") ? 1 : 0) + (Regex.IsMatch(t, "指紋|顔") ? 1 : 0);
                Assert.AreEqual(n + " 種類", Correct(e), t);
            }
            foreach (var e in Questions<AccessLesson>("concept")) Assert.AreEqual(Regex.IsMatch(e.Prompt, "確かめた") ? "認証" : Regex.IsMatch(e.Prompt, "見てよいか|開けない") ? "認可" : Regex.IsMatch(e.Prompt, "別々|全員に") ? "ソルト" : "遅いハッシュ", Correct(e), e.Prompt);
        }

        // ---- ネットワーク防御と通信の保護 ----

        [Test]
        public void ファイアウォールの判定は_手計算の例と同じ()
        {
            bool[] Run(params int[] rows) { var t = rows.Select(i => FirewallLesson.Rules[i]).ToArray(); return FirewallLesson.Tests.Select(x => FirewallRule.Allowed(t, x.traffic)).ToArray(); }
            CollectionAssert.AreEqual(new[] { true, false, false, true }, Run(1, 2, 3)); CollectionAssert.AreEqual(new[] { false, false, false, true }, Run(3, 1, 2)); CollectionAssert.AreEqual(new[] { false, false, false, false }, Run(0));
            CollectionAssert.AreEqual(new[] { true, true, true, true }, Run(5, 3)); Assert.IsTrue(FirewallRule.Hidden(new[] { FirewallLesson.Rules[3], FirewallLesson.Rules[1] }, 1)); Assert.IsFalse(FirewallRule.Hidden(new[] { FirewallLesson.Rules[1], FirewallLesson.Rules[3] }, 1));
        }

        [Test]
        public void 隠れた行は_どんな通信でも使われない()
        {
            var every = (from a in new[] { Zone.Outside, Zone.Dmz, Zone.Inside } from b in new[] { Zone.Outside, Zone.Dmz, Zone.Inside } from p in new[] { 22, 443, 53 } select new Traffic(a, b, p)).ToArray();
            for (var a = 0; a < 7; a++) for (var b = 0; b < 7; b++) for (var c = 1; c < 7; c++)
            {
                var t = new[] { FirewallLesson.Rules[a], FirewallLesson.Rules[b], FirewallLesson.Rules[c] };
                if (FirewallRule.Hidden(t, 2)) Assert.IsFalse(every.Any(x => FirewallRule.First(t, x) == 2), a + " " + b + " " + c);
            }
        }

        [Test]
        public void 通信の中身が見えるのは_保護が無いか_確かめずになりすまされたときだけ()
        {
            var l = LabLessonTests.Load<FirewallLesson>();
            foreach (var (tls, middle, seen) in new[] { (0, 0, true), (0, 1, true), (1, 0, false), (1, 1, false), (2, 0, false), (2, 1, true) })
            {
                var v = l.Presets[0].Values.ToDictionary(p => p.Key, p => p.Value); v["mode"] = 3; v["tls"] = tls; v["middle"] = middle;
                Assert.IsTrue(l.TrySetAll(v).Accepted); Assert.AreEqual(seen, ((FirewallResult)l.CurrentSnapshot.Result).ContentSeen, tls + " " + middle);
            }
        }

        [Test]
        public void 防御の確認問題は_文だけから解き直しても同じ答えになる()
        {
            var none = 0;
            foreach (var e in Questions<FirewallLesson>("first"))
            {
                var p = Regex.Match(e.Prompt, @"通信「(\S+) → (\S+)：(\d+)」");
                var answer = "どの行にも合わず、拒否";
                foreach (Match m in Regex.Matches(e.Prompt, @"(\d)：(\S+) → (\S+)：(\d+|全部) (許可|拒否)").Cast<Match>().Reverse())
                    if ((m.Groups[2].Value == "どこでも" || m.Groups[2].Value == p.Groups[1].Value) && (m.Groups[3].Value == "どこでも" || m.Groups[3].Value == p.Groups[2].Value) && (m.Groups[4].Value == "全部" || m.Groups[4].Value == p.Groups[3].Value)) answer = m.Groups[1].Value + " 行目で" + m.Groups[5].Value;
                Assert.AreEqual(answer, Correct(e), e.Prompt); if (answer[0] == 'ど') none++;
            }
            Assert.AreEqual(50, none);
            foreach (var e in Questions<FirewallLesson>("back")) { var n = Numbers(e.Prompt); CollectionAssert.AreEqual(new[] { n[1], n[0] }, Numbers(Correct(e))); }
            foreach (var e in Questions<FirewallLesson>("reach")) { var n = Numbers(e.Prompt); Check(e, n[0] * n[1] - n[2]); }
            foreach (var e in Questions<FirewallLesson>("handshake")) Check(e, 2 * Numbers(e.Prompt)[1]);
            foreach (var e in Questions<FirewallLesson>("visible")) Assert.IsTrue(Regex.IsMatch(Correct(e), "番地|ポート|大きさ") && e.Choices.Count(c => Regex.IsMatch(c.Label, "番地|ポート|大きさ")) == 1, Correct(e));
        }

        // ---- Web アプリケーションの防御原理 ----

        [Test]
        public void エスケープと問い合わせは_手計算の例と同じ()
        {
            const string x = "A&B <\"C\"> 'D'";
            Assert.AreEqual("A&amp;B &lt;&quot;C&quot;&gt; &#39;D&#39;", HtmlText.Escape(x)); Assert.AreEqual(x.Length + 4 + 3 + 3 + 5 * 2 + 4 * 2, HtmlText.Escape(x).Length); Assert.AreEqual(HtmlText.Escape(x).Length + 4 * 6, HtmlText.WrongOrder(x).Length);
            Assert.AreEqual(x, System.Net.WebUtility.HtmlDecode(HtmlText.Escape(x)));
            CollectionAssert.AreEqual(new[] { "タナカ" }, RosterQuery.Concatenate("タナカ").Found); Assert.IsTrue(RosterQuery.Concatenate("オ'ハラ").Broken); CollectionAssert.AreEqual(new[] { "オ'ハラ" }, RosterQuery.Placeholder("オ'ハラ").Found);
            CollectionAssert.AreEqual(new[] { "タナカ", "サトウ" }, RosterQuery.Concatenate(WebLesson.Inputs[2]).Found); Assert.AreEqual(0, RosterQuery.Placeholder(WebLesson.Inputs[2]).Found.Count);
        }

        [Test]
        public void 書きかえた文は_どこに出しても構造にならず_元に戻せる()
        {
            var rng = new SeededRandom(5); const string marks = "&<>\"' ab/;#";
            for (var n = 0; n < 2000; n++)
            {
                var x = new string(Enumerable.Range(0, rng.Next(0, 12)).Select(_ => marks[rng.Next(0, marks.Length)]).ToArray()); var y = HtmlText.Escape(x);
                Assert.IsFalse(HtmlText.BreaksOut(y, false) || HtmlText.BreaksOut(y, true), x); Assert.AreEqual(x, System.Net.WebUtility.HtmlDecode(y)); Assert.AreEqual(1, RosterQuery.Placeholder(x).Names.Count);
            }
        }

        [Test]
        public void 変更の要求は_すべての確認を通ったときだけ受けつける()
        {
            Assert.IsTrue(new ChangeRequest(false, SameSite.Lax, true, true).Accepted); Assert.IsFalse(new ChangeRequest(true, SameSite.None, true, true).Accepted); Assert.IsFalse(new ChangeRequest(true, SameSite.Lax, false, true).Accepted); Assert.IsFalse(new ChangeRequest(false, SameSite.Strict, true, false).Accepted);
            Assert.IsTrue(new ChangeRequest(true, SameSite.None, false, true).Accepted);
        }

        [Test]
        public void Webの確認問題は_文だけから解き直しても同じ答えになる()
        {
            foreach (var e in Questions<WebLesson>("tree"))
            {
                var x = e.Prompt.Split('\n').Last().Substring("入力：".Length); var quotes = x.Count(c => c == '\'');
                Assert.AreEqual(e.Prompt.Contains("プレースホルダ") || quotes == 0 ? "条件は 1 つのまま" : quotes == 1 ? "文として読めない" : "条件が増える", Correct(e), e.Prompt);
            }
            foreach (var e in Questions<WebLesson>("output")) { var x = e.Prompt.Split('\n').Last(); Assert.AreEqual(x, System.Net.WebUtility.HtmlDecode(Correct(e))); Assert.AreEqual(System.Net.WebUtility.HtmlEncode(x), Correct(e)); }
            foreach (var e in Questions<WebLesson>("length")) { var n = Numbers(e.Prompt); Check(e, n[0] + 4 * n[1] + 3 * n[2]); }
            foreach (var e in Questions<WebLesson>("request"))
            {
                var p = e.Prompt; var other = p.Contains("送り元：別");
                Assert.AreEqual(other && !p.Contains("= None") ? "Cookie が届かず、止まる" : other && p.Contains("合言葉：確かめる") ? "合言葉が合わず、止まる" : p.Contains("権限：ない") ? "権限が無く、止まる" : "受けつける", Correct(e), p);
            }
        }

        // ---- ソフトウェアとメモリの安全設計 ----

        [Test]
        public void メモリの計算は_手計算の例と同じ()
        {
            Assert.AreEqual((0, 0), (new BufferWrite(8, 10, true).Written, new BufferWrite(8, 10, true).Over)); Assert.AreEqual(2, new BufferWrite(8, 10, false).Over); Assert.AreEqual(8, new BufferWrite(8, 8, true).Written);
            Assert.AreEqual(-106, new FixedInteger(8, true).Wrap(150)); Assert.AreEqual(-30536, new FixedInteger(16, true).Wrap(35000)); Assert.AreEqual(44, new FixedInteger(8, false).Wrap(300));
            var z = new SizeCheck(16385, 4, 1024, false); Assert.AreEqual((65540L, 4L, true, 256), (z.Real, z.Computed, z.Fooled, z.Limit)); Assert.IsFalse(new SizeCheck(16385, 4, 1024, true).Passes);
            CollectionAssert.AreEqual(new[] { 0, 1, 3 }, Dependencies.Affected(MemoryLesson.Parts, 3)); Assert.AreEqual(5, Dependencies.Affected(MemoryLesson.Parts, 4).Count);
        }

        [Test]
        public void 折り返しは_Cシャープの型変換と同じで_割り算の確認は決してだまされない()
        {
            for (var x = -70000; x <= 70000; x += 7)
            {
                Assert.AreEqual(unchecked((byte)x), new FixedInteger(8, false).Wrap(x)); Assert.AreEqual(unchecked((sbyte)x), new FixedInteger(8, true).Wrap(x)); Assert.AreEqual(unchecked((ushort)x), new FixedInteger(16, false).Wrap(x)); Assert.AreEqual(unchecked((short)x), new FixedInteger(16, true).Wrap(x));
            }
            foreach (var e in MemoryLesson.Sizes) for (var c = 1; c <= 40000; c++) { var z = new SizeCheck(c, e, 1024, true); if (z.Fooled || z.Passes != (z.Real <= 1024)) Assert.Fail(c + " " + e); }
        }

        [Test]
        public void メモリの確認問題は_文だけから解き直しても同じ答えになる()
        {
            foreach (var e in Questions<MemoryLesson>("over")) { var n = Numbers(e.Prompt); Check(e, Enumerable.Range((int)n[2], (int)n[3]).Count(i => i >= n[0])); }
            foreach (var e in Questions<MemoryLesson>("unsigned")) { var n = Numbers(e.Prompt); Check(e, unchecked((byte)(int)(n[1] + n[2]))); }
            foreach (var e in Questions<MemoryLesson>("signed")) { var n = Numbers(e.Prompt); Check(e, unchecked((sbyte)(int)(n[1] + n[2]))); }
            foreach (var e in Questions<MemoryLesson>("limit")) { var n = Numbers(e.Prompt); var k = 0; while ((k + 1) * n[2] <= n[0]) k++; Check(e, k); }
            foreach (var e in Questions<MemoryLesson>("impact"))
            {
                var uses = e.Prompt.Split('\n').Select(l => Regex.Match(l, "^([A-E]) は (.+) を使う$")).Where(m => m.Success).ToDictionary(m => m.Groups[1].Value, m => Regex.Matches(m.Groups[2].Value, "[A-E]").Cast<Match>().Select(q => q.Value).ToArray());
                var x = Regex.Match(e.Prompt, "部品 ([A-E]) に").Groups[1].Value;
                bool Reach(string a) => uses.TryGetValue(a, out var next) && next.Any(b => b == x || Reach(b));
                Check(e, "ABCDE".Count(c => c.ToString() != x && Reach(c.ToString())));
            }
        }

        // ---- インシデント対応とログ分析 ----

        [Test]
        public void ログと復旧の計算は_手計算の例と同じ()
        {
            Assert.AreEqual(12, IncidentLesson.Log.Count); CollectionAssert.AreEqual(new[] { "EXT-99" }, LogLine.Suspicious(IncidentLesson.Log, 3)); Assert.AreEqual(5, IncidentLesson.Log.Count(l => !l.Success));
            Assert.AreEqual((13, 29, 60), (Spread.Affected(60, 4, 3), Spread.Affected(60, 4, 7), Spread.Affected(60, 10, 24)));
            Assert.AreEqual((false, true), (new RecoveryPlan(24, 4, 12, 6).MeetsPoint, new RecoveryPlan(24, 4, 12, 6).MeetsTime)); Assert.IsTrue(new RecoveryPlan(6, 5, 12, 6).MeetsPoint);
            var c = new CopyPlan(3, 2, 1, 1); Assert.IsTrue(c.ThreeTwoOne); Assert.AreEqual((2, 1, 1), (c.Left(Disaster.DiskFailure), c.Left(Disaster.Fire), c.Left(Disaster.ConnectedRewrite))); Assert.AreEqual(0, new CopyPlan(4, 3, 1, 0).Left(Disaster.ConnectedRewrite)); Assert.AreEqual(0, new CopyPlan(1, 3, 1, 1).Left(Disaster.Fire));
        }

        [Test]
        public void インシデントの確認問題は_文だけから解き直しても同じ答えになる()
        {
            foreach (var e in Questions<IncidentLesson>("log"))
            {
                var rows = Regex.Matches(e.Prompt, "(PC-.)　ログイン　(成功|失敗)").Cast<Match>().GroupBy(m => m.Groups[1].Value).Where(g => string.Concat(g.Select(m => m.Groups[2].Value)).Contains("失敗失敗失敗成功")).ToArray();
                Assert.AreEqual(1, rows.Length); Assert.AreEqual(rows[0].Key, Correct(e));
            }
            foreach (var e in Questions<IncidentLesson>("clock")) { var t = Regex.Matches(e.Prompt, @"(\d+):(\d+)").Cast<Match>().Select(m => int.Parse(m.Groups[1].Value) * 60 + int.Parse(m.Groups[2].Value)).ToArray(); Check(e, t[1] - t[0] + int.Parse(Regex.Match(e.Prompt, @"(\d+) 分進んで").Groups[1].Value)); }
            foreach (var e in Questions<IncidentLesson>("spread")) { var n = Numbers(e.Prompt); double now = n[0]; for (var h = 0; h < n[3] + n[4]; h++) now += n[2]; Check(e, now); }
            foreach (var e in Questions<IncidentLesson>("loss")) { var n = Numbers(e.Prompt); double last = 0; while (last + n[1] <= n[2]) last += n[1]; Check(e, n[2] - last); }
        }
    }
}
