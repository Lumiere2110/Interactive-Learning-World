using System.Collections.Generic;
using System.Linq;
using ILW.Assessment;
using ILW.Experiments;
using ILW.Learning.Core;
using ILW.Models.Info.Security;
using ILW.Models.Math.Numbers;
using ILW.Plots;
using ILW.Sketches;

namespace ILW.Lessons.Info.Security
{
    /// <summary>「公開鍵暗号とデジタル署名」。鍵交換・小さい RSA・署名・証明書の連鎖。設計：docs/S8_LESSONS_DESIGN.md。</summary>
    [Lesson(IdText)]
    public sealed class PublicKeyLesson : SketchLesson
    {
        public const string IdText = "info.security.publickey";

        public PublicKeyLesson() : base(IdText, new[]
        {
            LabField.Option("mode", "setup", 4), new LabField("group", "input", 0, Groups.Length - 1, x => "p = " + Groups[x].p + "、g = " + Groups[x].g) { BigStep = 2 }, new LabField("a", "input", 1, 100, x => x.ToString()), new LabField("b", "input", 1, 100, x => x.ToString()), LabField.Option("middle", "input", 2),
            Prime("p"), Prime("q"), new LabField("e", "input", 0, Exponents.Length - 1, x => Exponents[x].ToString()) { BigStep = 2 }, new LabField("m", "input", 0, 200, x => x.ToString()) { BigStep = 10 }, LabField.Option("text", "input", 3), LabField.Option("tamper", "input", 3),
            new LabField("year", "input", 2020, 2035, x => x + " 年") { BigStep = 3 }, LabField.Option("name", "input", 2), LabField.Option("sign", "input", 2), LabField.Option("root", "input", 2),
        }) { }

        public static readonly (int p, int g)[] Groups = { (11, 2), (23, 5), (47, 5), (59, 2), (101, 2) };
        public static readonly int[] Primes = { 3, 5, 7, 11, 13, 17, 19, 23, 29, 31, 37, 41, 43, 47 }, Exponents = { 3, 5, 7, 11, 13, 17 };
        public const int MiddleSecret = 9;
        private static LabField Prime(string id) => new LabField(id, "input", 0, Primes.Length - 1, x => Primes[x].ToString()) { BigStep = 3 };

        public override bool Uses(string f, IReadOnlyDictionary<string, int> v)
        {
            if (f == "mode") return true;
            switch (v["mode"])
            {
                case 0: return f == "group" || f == "a" || f == "b" || f == "middle";
                case 1: return f == "p" || f == "q" || f == "e" || f == "m";
                case 2: return f == "p" || f == "q" || f == "e" || f == "text" || f == "tamper";
                default: return f == "year" || f == "name" || f == "sign" || f == "root";
            }
        }

        private static readonly IReadOnlyDictionary<string, int> Base = Set("mode", 0, "group", 1, "a", 6, "b", 15, "middle", 0, "p", 3, "q", 5, "e", 2, "m", 5, "text", 0, "tamper", 0, "year", 2026, "name", 0, "sign", 0, "root", 0);
        public override IReadOnlyList<LabPreset> Presets { get; } = new[]
        {
            new LabPreset("exchange", Base), new LabPreset("swapped", With(Base, "middle", 1)), new LabPreset("rsa", With(Base, "mode", 1)), new LabPreset("nokey", With(Base, "mode", 1, "p", 2, "e", 0)),
            new LabPreset("sign", With(Base, "mode", 2)), new LabPreset("forged", With(Base, "mode", 2, "tamper", 1)), new LabPreset("chain", With(Base, "mode", 3)), new LabPreset("expired", With(Base, "mode", 3, "year", 2028)),
        };

        protected override (object result, IReadOnlyList<CalculationStep> steps) Compute(IReadOnlyDictionary<string, int> v)
        {
            var r = new PublicKeyResult(v, k => Text("message." + k));
            var steps = new List<CalculationStep>();
            string S(int x) => x.ToString();
            switch (r.Mode)
            {
                case 0:
                    steps.Add(Step("public", "g", S(r.G), "p", S(r.P), "a", S(r.A), "b", S(r.B), "x", S(r.PublicA), "y", S(r.PublicB)));
                    if (!r.Middle) { steps.Add(Step("shared", "x", S(r.PublicA), "y", S(r.PublicB), "p", S(r.P), "a", S(r.A), "b", S(r.B), "k", S(r.KeyA))); steps.Add(Step("why", "g", S(r.G), "a", S(r.A), "b", S(r.B))); }
                    else { steps.Add(Step("swapped", "m", S(r.PublicM))); steps.Add(Step("twokeys", "k", S(r.KeyA), "l", S(r.KeyB))); }
                    break;
                case 1: case 2:
                    if (r.P == r.Q) { steps.Add(Step("sameprime")); break; }
                    steps.Add(Step("modulus", "p", S(r.P), "q", S(r.Q), "n", S(r.N), "f", S(r.Phi)));
                    if (r.D == null) { steps.Add(Step("noinverse", "e", S(r.E), "f", S(r.Phi), "g", S(Integers.Gcd(r.E, r.Phi)))); break; }
                    steps.Add(Step("private", "e", S(r.E), "f", S(r.Phi), "d", S(r.D.Value)));
                    if (r.Mode == 1)
                    {
                        if (r.M >= r.N) { steps.Add(Step("toobig", "m", S(r.M), "n", S(r.N))); break; }
                        steps.Add(Step("encrypt", "m", S(r.M), "e", S(r.E), "n", S(r.N), "c", S(r.C))); steps.Add(Step("decrypt", "m", S(r.Back), "d", S(r.D.Value), "n", S(r.N), "c", S(r.C)));
                    }
                    else
                    {
                        steps.Add(Step("sign", "h", S(r.Hash), "d", S(r.D.Value), "n", S(r.N), "s", S(r.Signature)));
                        steps.Add(Step("verify", "s", S(r.ReceivedSignature), "e", S(r.E), "n", S(r.N), "x", S(r.Opened), "h", S(r.ReceivedHash)));
                        steps.Add(Step(r.Verified ? r.Tamper == 0 ? "match" : "chance" : "mismatch", "n", S(r.N)));
                    }
                    break;
                default:
                    steps.Add(Step(r.Chain.Trusted ? "trusted" : "untrusted")); steps.Add(Step(r.Chain.GoodSignature ? "signed" : "unsigned"));
                    steps.Add(Step(r.Chain.InTime ? "intime" : "outoftime", "y", S(r.Chain.Year))); steps.Add(Step(r.Chain.SameName ? "samename" : "othername"));
                    break;
            }
            return (r, steps);
        }

        public override string ResultText(object result)
        {
            var r = (PublicKeyResult)result;
            switch (r.Mode)
            {
                case 0: return r.Middle ? Fill("result.swapped", "a", r.KeyA.ToString(), "b", r.KeyB.ToString()) : Fill("result.shared", "k", r.KeyA.ToString());
                case 1: return !r.Ready ? Text("result.nokey") : r.M >= r.N ? Text("result.toobig") : Fill("result.rsa", "n", r.N.ToString(), "e", r.E.ToString(), "d", r.D.ToString(), "c", r.C.ToString());
                case 2: return !r.Ready ? Text("result.nokey") : Fill(r.Verified ? "result.verified" : "result.rejected", "s", r.ReceivedSignature.ToString());
                default: return Text(r.Chain.Accepted ? "result.accepted" : "result.refused");
            }
        }

        public override IReadOnlyList<PlotData> Plots(object result) => new PlotData[0];

        public override void Draw(Sketch s, object result, bool answers)
        {
            var r = (PublicKeyResult)result;
            switch (r.Mode)
            {
                case 0: Exchange(s, r, answers); break;
                case 1: Rsa(s, r, answers); break;
                case 2: Sign(s, r, answers); break;
                default: Chain(s, r, answers); break;
            }
        }

        private void Person(Sketch s, double x, string name, string secret, string key, Tone tone)
        {
            s.Text(name, x, 1.35, 0.2, tone, 0, 1.4); s.Frame(x, 0.2, 1.35, 2.0, tone);
            s.Text(Text("board.secret"), x, 0.95, 0.15, Tone.Faint, 0, 1.25); s.Text(secret, x, 0.65, 0.24, Tone.Mark, 0, 1.25);
            s.Text(Text("board.key"), x, 0.05, 0.15, Tone.Faint, 0, 1.25); s.Text(key, x, -0.3, 0.28, Tone.Green, 0, 1.25);
        }

        private void Exchange(Sketch s, PublicKeyResult r, bool answers)
        {
            s.Text(Text("board.everyone") + "  p = " + r.P + "、g = " + r.G, 0, 1.75, 0.18, Tone.Faint, 0, 5);
            string K(int k) => answers ? k.ToString() : "?";
            Person(s, -1.95, Text("board.left"), "a = " + r.A, K(r.KeyA), Tone.Sky); Person(s, 1.95, Text("board.right"), "b = " + r.B, K(r.KeyB), Tone.Orange);
            if (!r.Middle)
            {
                s.Arrow(-1.2, 0.75, 1.2, 0.75, Tone.Sky); s.Text("A = " + r.PublicA, 0, 0.95, 0.2, Tone.Sky); s.Arrow(1.2, 0.15, -1.2, 0.15, Tone.Orange); s.Text("B = " + r.PublicB, 0, 0.35, 0.2, Tone.Orange);
                s.Text(Text("board.eaves"), 0, -0.35, 0.16, Tone.Faint, 0, 2.4);
            }
            else
            {
                Person(s, 0, Text("board.middle"), "m = " + MiddleSecret, answers ? r.KeyA + " / " + r.KeyB : "?", Tone.Red);
                s.Arrow(-1.24, 0.8, -0.71, 0.8, Tone.Sky); s.Arrow(-0.71, 0.2, -1.24, 0.2, Tone.Red); s.Arrow(1.24, 0.8, 0.71, 0.8, Tone.Orange); s.Arrow(0.71, 0.2, 1.24, 0.2, Tone.Red);
                s.Text(r.PublicA.ToString(), -0.98, 0.97, 0.17, Tone.Sky, 0, 0.5); s.Text(r.PublicM.ToString(), -0.98, 0.37, 0.17, Tone.Red, 0, 0.5); s.Text(r.PublicB.ToString(), 0.98, 0.97, 0.17, Tone.Orange, 0, 0.5); s.Text(r.PublicM.ToString(), 0.98, 0.37, 0.17, Tone.Red, 0, 0.5);
            }
            s.Text(!answers ? "?" : Text(r.Middle ? "board.notsame" : "board.samekey"), 0, -1.35, 0.22, r.Middle && answers ? Tone.Red : Tone.Green, 0, 5.2, "Verdict");
        }

        private bool NoKey(Sketch s, PublicKeyResult r, bool answers)
        {
            s.Text("p = " + r.P + "、q = " + r.Q + "、e = " + r.E, 0, 1.75, 0.2, Tone.Faint, 0, 5);
            if (r.Ready) return false;
            s.Frame(0, 0.3, 4.4, 1.2, Tone.Red); s.Text(answers ? Text("result.nokey") : "?", 0, 0.3, 0.22, Tone.Red, 0, 4.2); s.Text("φ(n) = " + r.Phi, 0, -0.8, 0.2, Tone.Faint, 0, 4); s.Text("gcd(e, φ(n)) = " + (answers ? Integers.Gcd(r.E, r.Phi).ToString() : "?"), 0, -1.15, 0.2, Tone.Faint, 0, 4); s.Line(-2.2, -1.4, 2.2, -1.4, Tone.Faint);
            return true;
        }

        private static void Station(Sketch s, double x, double y, string title, string value, Tone tone, double w = 1.45)
        {
            s.Text(title, x, y + 0.42, 0.16, Tone.Faint, 0, w + 0.2); s.Frame(x, y, w, 0.55, tone); s.Text(value, x, y, 0.26, tone, 0, w - 0.1);
        }

        private void Rsa(Sketch s, PublicKeyResult r, bool answers)
        {
            if (NoKey(s, r, answers)) return;
            s.Frame(-1.3, 1.1, 2.4, 0.7, Tone.Sky); s.Text(Text("board.publickey"), -1.3, 1.3, 0.16, Tone.Faint, 0, 2.2); s.Text("n = " + r.N + "、e = " + r.E, -1.3, 1.0, 0.2, Tone.Sky, 0, 2.2);
            s.Frame(1.3, 1.1, 2.4, 0.7, Tone.Mark); s.Text(Text("board.privatekey"), 1.3, 1.3, 0.16, Tone.Faint, 0, 2.2); s.Text("d = " + (answers ? r.D.ToString() : "?"), 1.3, 1.0, 0.2, Tone.Mark, 0, 2.2);
            var ok = r.M < r.N;
            Station(s, -1.9, -0.1, Text("board.plain"), r.M.ToString(), Tone.Ink); Station(s, 0, -0.1, Text("board.cipher"), !ok ? "×" : answers ? r.C.ToString() : "?", Tone.Orange); Station(s, 1.9, -0.1, Text("board.back"), !ok ? "×" : answers ? r.Back.ToString() : "?", Tone.Green);
            s.Arrow(-1.15, -0.1, -0.76, -0.1, Tone.Sky); s.Arrow(0.75, -0.1, 1.14, -0.1, Tone.Mark);
            s.Text("m^e mod n", -0.95, -0.6, 0.17, Tone.Sky, 0, 1.6); s.Text("c^d mod n", 0.95, -0.6, 0.17, Tone.Mark, 0, 1.6);
            s.Text(ok ? Text("board.toy") : Text("result.toobig"), 0, -1.35, 0.18, ok ? Tone.Faint : Tone.Red, 0, 5.2);
        }

        private void Sign(Sketch s, PublicKeyResult r, bool answers)
        {
            if (NoKey(s, r, answers)) return;
            s.Text(Text("board.signer"), -2.6, 1.4, 0.17, Tone.Sky, -1, 2.5); s.Text("「" + r.Text + "」", -2.6, 1.12, 0.18, Tone.Ink, -1, 3.4);
            Station(s, -1.85, 0.35, Text("board.hash"), r.Hash.ToString(), Tone.Ink); Station(s, 0.2, 0.35, Text("board.signature"), r.Signature.ToString(), Tone.Mark); s.Arrow(-1.1, 0.35, -0.55, 0.35, Tone.Mark); s.Text(Text("board.byprivate"), -0.83, 0.12, 0.13, Tone.Mark, 0, 0.9);
            s.Line(-2.6, -0.12, 2.6, -0.12, Tone.Faint);
            s.Text(Text("board.verifier"), -2.6, -0.32, 0.17, Tone.Orange, -1, 1.6); s.Text("「" + r.ReceivedText + "」", -0.9, -0.32, 0.18, r.Tamper == 1 ? Tone.Red : Tone.Ink, -1, 3.4);
            Station(s, -1.85, -1.15, Text("board.hashagain"), answers ? r.ReceivedHash.ToString() : "?", Tone.Ink); Station(s, 0.2, -1.15, Text("board.opened"), answers ? r.Opened.ToString() : "?", Tone.Sky);
            Station(s, 2.05, -1.15, Text("board.signature"), r.ReceivedSignature.ToString(), r.Tamper == 2 ? Tone.Red : Tone.Mark, 1.1); s.Arrow(1.49, -1.15, 0.94, -1.15, Tone.Sky);
            s.Text(!answers ? "?" : r.Verified ? "=" : "≠", -0.83, -1.15, 0.3, r.Verified ? Tone.Green : Tone.Red);
            s.Text(!answers ? "?" : Text(r.Verified ? "board.verified" : "board.rejected"), 0, -1.75, 0.21, answers && !r.Verified ? Tone.Red : Tone.Green, 0, 5.2, "Verdict");
        }

        private void Chain(Sketch s, PublicKeyResult r, bool answers)
        {
            var c = r.Chain;
            var list = new[] { (Text("board.root"), CertificateChain.Root), (Text("board.inter"), CertificateChain.Middle), ("lab.game.example", CertificateChain.Server) };
            for (var i = 0; i < 3; i++)
            {
                var x = -1.8 + 1.8 * i;
                var time = c.Valid(list[i].Item2);
                s.Frame(x, 1.0, 1.6, 1.3, i == 0 && !c.Trusted ? Tone.Red : Tone.Sky); s.Text(list[i].Item1, x, 1.35, 0.17, Tone.Ink, 0, 1.5);
                s.Text(list[i].Item2.from + "〜" + list[i].Item2.to, x, 0.95, 0.17, time ? Tone.Faint : Tone.Red, 0, 1.5); s.Text(Text(i == 0 ? c.Trusted ? "board.known" : "board.unknown" : i == 2 && !c.GoodSignature ? "board.badsign" : "board.goodsign"), x, 0.6, 0.15, i == 0 && !c.Trusted || i == 2 && !c.GoodSignature ? Tone.Red : Tone.Faint, 0, 1.5);
                if (i < 2) s.Arrow(x + 0.81, 1.0, x + 0.99, 1.0, Tone.Mark);
            }
            s.Text(Text("board.connect") + "  " + (c.SameName ? "lab.game.example" : "shop.game.example") + "　" + c.Year + " 年", 0, 0.05, 0.19, Tone.Orange, 0, 5.2);
            var checks = new[] { ("board.check.root", c.Trusted), ("board.check.sign", c.GoodSignature), ("board.check.time", c.InTime), ("board.check.name", c.SameName) };
            for (var i = 0; i < 4; i++)
            {
                var y = -0.35 - 0.3 * i;
                s.Text(Text(checks[i].Item1), -1.6, y, 0.18, Tone.Ink, -1, 3.2); s.Text(!answers ? "?" : checks[i].Item2 ? "○" : "×", 1.9, y, 0.2, answers && !checks[i].Item2 ? Tone.Red : Tone.Green);
            }
            s.Text(!answers ? "?" : ResultText(r), 0, -1.75, 0.22, answers && !c.Accepted ? Tone.Red : Tone.Green, 0, 5.2, "Verdict");
        }

        protected override string Keys => @"step.public:g,p,a,b,x,y step.shared:x,y,p,a,b,k step.why:g,a,b step.swapped:m step.twokeys:k,l step.sameprime step.modulus:p,q,n,f step.noinverse:e,f,g step.private:e,f,d step.toobig:m,n step.encrypt:m,e,n,c step.decrypt:m,d,n,c
            step.sign:h,d,n,s step.verify:s,e,n,x,h step.match step.chance:n step.mismatch step.trusted step.untrusted step.signed step.unsigned step.intime:y step.outoftime:y step.samename step.othername
            result.swapped:a,b result.shared:k result.nokey result.toobig result.rsa:n,e,d,c result.verified:s result.rejected:s result.accepted result.refused message.0 message.1 message.2 message.3
            board.secret board.key board.everyone board.left board.right board.eaves board.middle board.notsame board.samekey board.publickey board.privatekey board.plain board.cipher board.back board.toy board.signer board.hash board.signature board.byprivate board.verifier board.hashagain board.opened board.verified board.rejected
            board.root board.inter board.known board.unknown board.badsign board.goodsign board.connect board.check.root board.check.sign board.check.time board.check.name
            choice.samekey choice.otherkey choice.changed choice.same choice.okay choice.refuse choice.verified choice.rejected choice.receiverpublic choice.receiverprivate choice.senderpublic choice.senderprivate choice.accept choice.name choice.time choice.signature choice.root fact.key:a,b fact.n:x
            case.0 case.1 case.2 case.3 cert.all:year,name,sign,root cert.same cert.other cert.good cert.bad cert.known cert.unknown";

        private static PublicKeyResult R(object r) => (PublicKeyResult)r;
        protected override IReadOnlyList<Change> ChangeList
        {
            get
            {
                string Keys2(object r) => R(r).KeyA == R(r).KeyB ? "samekey" : "otherkey";
                string Ok(object r) => R(r).Chain.Accepted ? "okay" : "refuse";
                return new[]
                {
                    new Change("secret", v => With(v, "middle", 0, "a", v["a"] % 20 + 3), r => 0, _ => Text("board.key"), Mode(0), new[] { "samekey", "otherkey" }, (a, b) => Keys2(b)),
                    new Change("middle", v => With(v, "middle", 1), r => 0, _ => Text("board.key"), v => v["mode"] == 0 && v["middle"] == 0 && Keys2(ResultOf(With(v, "middle", 1))) == "otherkey", new[] { "samekey", "otherkey" }, (a, b) => Keys2(b)),
                    new Change("exponent", v => With(v, "e", (v["e"] + 1) % Exponents.Length), r => R(r).N, x => "n = " + Num.Plain(x), Mode(1), new[] { "same", "changed" }, (a, b) => R(a).N == R(b).N ? "same" : "changed"),
                    new Change("repeat", v => With(v, "m", v["m"] < 100 ? v["m"] + 1 : 2), r => R(r).N, x => "n = " + Num.Plain(x), v => v["mode"] == 1 && R(ResultOf(v)).Ready, new[] { "same", "changed" }, (a, b) => R(a).D == R(b).D ? "same" : "changed"),
                    new Change("rewrite", v => With(v, "tamper", v["tamper"] == 1 ? 0 : 1), r => R(r).Verified ? 1 : 0, _ => Text("board.verifier"), v => v["mode"] == 2 && R(ResultOf(v)).Ready, new[] { "verified", "rejected" }, (a, b) => R(b).Verified ? "verified" : "rejected"),
                    new Change("later", v => With(v, "year", v["year"] == 2028 ? 2027 : 2028), r => 0, _ => Text("board.connect"), Mode(3), new[] { "okay", "refuse" }, (a, b) => Ok(b)),
                    new Change("rename", v => With(v, "name", 1 - v["name"]), r => 0, _ => Text("board.connect"), Mode(3), new[] { "okay", "refuse" }, (a, b) => Ok(b)),
                };
            }
        }

        protected override IReadOnlyList<(string id, string prompt, string mistakes)> ExerciseList { get; } = new[]
        {
            ("public", "p,g,a", "product,swap,less"), ("shared", "p,b,a", "times,plus,less"), ("private", "p,q,e", "modn,negative,noone"), ("which", "case", "side,role"), ("certificate", "case", "okay,missed"),
        };

        protected override IExercise Make(string kind, int seed, SeededRandom rng)
        {
            string S(double x) => Num.Plain(x);
            switch (kind)
            {
                case "public": case "shared":
                {
                    int p, g, a, x;
                    do
                    {
                        (p, g) = Groups[rng.Next(0, 4)]; a = rng.Next(3, 9);
                        if (kind == "shared") g = Integers.Power(g, rng.Next(2, p - 2), p);
                        x = Integers.Power(g, a, p);
                    } while (g < 2 || new[] { x, g * a % p, Integers.Power(g, a - 1, p), Integers.Power(a, g, p), (g + a) % p }.Distinct().Count() < 5);
                    var squares = Integers.PowerSteps(g, a, p).Select(q => g + "^" + (1 << q.Bit) + " ≡ " + q.Square);
                    if (kind == "public") return ValueQuestion(kind, seed, rng, Fill("exercise.public.prompt", "p", S(p), "g", S(g), "a", S(a)), null, x, S, new[] { ("product", (double)(g * a % p)), ("swap", (double)Integers.Power(a, g, p)), ("less", (double)Integers.Power(g, a - 1, p)) }, squares);
                    return ValueQuestion(kind, seed, rng, Fill("exercise.shared.prompt", "p", S(p), "b", S(g), "a", S(a)), null, x, S, new[] { ("times", (double)(g * a % p)), ("plus", (double)((g + a) % p)), ("less", (double)Integers.Power(g, a - 1, p)) }, squares);
                }
                case "private":
                {
                    int p, q, e, f, d; int? inverse, modn;
                    do
                    {
                        p = Primes[rng.Next(0, 7)]; q = Primes[rng.Next(0, 7)]; e = Exponents[rng.Next(0, 6)]; f = (p - 1) * (q - 1);
                        inverse = p == q || Integers.Gcd(e, f) != 1 || e >= f ? null : Integers.Inverse(e, f); modn = Integers.Inverse(e, p * q);
                        d = inverse ?? 0;
                    } while (inverse == null || d == e || new[] { d, modn ?? -1, f - d, f - e }.Distinct().Count() < 4);
                    var wrong = new List<(string, double)> { ("negative", f - d), ("noone", f - e) };
                    if (modn != null) wrong.Insert(0, ("modn", modn.Value));
                    return ValueQuestion(kind, seed, rng, Fill("exercise.private.prompt", "p", S(p), "q", S(q), "e", S(e)), null, d, S, wrong, new[] { "φ(n) = " + (p - 1) + " × " + (q - 1) + " = " + f, e + " × " + d + " = " + e * d + " = " + f + " × " + (e * d / f) + " + 1" });
                }
                case "which":
                {
                    var ids = new[] { "receiverpublic", "receiverprivate", "senderprivate", "senderpublic" };
                    var k = rng.Next(0, 4);
                    return ChoiceQuestion(kind, seed, Fill("exercise.which.prompt", "case", Text("case." + k)), null, ids, ids[k], new[] { Text("exercise.which.hint3") }, ids.Where(x => x != ids[k]).ToDictionary(x => x, x => (x.StartsWith("sender")) == (k >= 2) ? "side" : "role"));
                }
                default:
                {
                    // 0：問題なし、1〜4：1 か所だけ問題がある
                    var k = rng.Next(0, 5);
                    var ids = new[] { "accept", "name", "time", "signature", "root" };
                    var year = k == 2 ? rng.Next(2028, 2031) : rng.Next(2026, 2028);
                    var text = Fill("cert.all", "year", S(year), "name", Text(k == 1 ? "cert.other" : "cert.same"), "sign", Text(k == 3 ? "cert.bad" : "cert.good"), "root", Text(k == 4 ? "cert.unknown" : "cert.known"));
                    return ChoiceQuestion(kind, seed, Fill("exercise.certificate.prompt", "case", text), null, ids, ids[k], new[] { Text("exercise.certificate.hint1") }, ids.Where(x => x != ids[k]).ToDictionary(x => x, x => x == "accept" ? "missed" : "okay"));
                }
            }
        }
    }

    /// <summary>「公開鍵暗号とデジタル署名」の計算結果。</summary>
    public sealed class PublicKeyResult
    {
        public PublicKeyResult(IReadOnlyDictionary<string, int> v, System.Func<int, string> message)
        {
            Mode = v["mode"];
            Chain = new CertificateChain(v["year"], v["name"] == 0, v["sign"] == 0, v["root"] == 0);
            if (Mode == 0)
            {
                (P, G) = PublicKeyLesson.Groups[v["group"]]; A = v["a"]; B = v["b"]; Middle = v["middle"] == 1;
                PublicA = Integers.Power(G, A, P); PublicB = Integers.Power(G, B, P); PublicM = Integers.Power(G, PublicKeyLesson.MiddleSecret, P);
                KeyA = Integers.Power(Middle ? PublicM : PublicB, A, P); KeyB = Integers.Power(Middle ? PublicM : PublicA, B, P);
                return;
            }
            P = PublicKeyLesson.Primes[v["p"]]; Q = PublicKeyLesson.Primes[v["q"]]; E = PublicKeyLesson.Exponents[v["e"]]; N = P * Q; Phi = (P - 1) * (Q - 1); M = v["m"]; Tamper = v["tamper"];
            D = P == Q ? null : Integers.Inverse(E, Phi);
            if (D == null) return;
            if (M < N) { C = Integers.Power(M, E, N); Back = Integers.Power(C, D.Value, N); }
            Text = message(v["text"]); ReceivedText = Tamper == 1 ? message(3) : Text;
            // 小さい n に合わせて、SHA-256 の先頭 4 バイトを n で割った余りをハッシュ値の代わりにする
            int H(string t) { var h = Sha256.Hash(t); return (int)(((uint)h[0] << 24 | (uint)h[1] << 16 | (uint)h[2] << 8 | h[3]) % (uint)N); }
            Hash = H(Text); ReceivedHash = H(ReceivedText); Signature = Integers.Power(Hash, D.Value, N);
            ReceivedSignature = Tamper == 2 ? (Signature + 1) % N : Signature; Opened = Integers.Power(ReceivedSignature, E, N);
        }

        public int Mode { get; }
        public int P { get; }
        public int G { get; }
        public int A { get; }
        public int B { get; }
        public bool Middle { get; }
        public int PublicA { get; }
        public int PublicB { get; }
        public int PublicM { get; }
        public int KeyA { get; }
        public int KeyB { get; }
        public int Q { get; }
        public int E { get; }
        public int N { get; }
        public int Phi { get; }
        /// <summary>秘密鍵（作れないときは null）。</summary>
        public int? D { get; }
        public bool Ready => D != null;
        public int M { get; }
        public int C { get; }
        public int Back { get; }
        public int Tamper { get; }
        public string Text { get; }
        public string ReceivedText { get; }
        public int Hash { get; }
        public int ReceivedHash { get; }
        public int Signature { get; }
        public int ReceivedSignature { get; }
        /// <summary>署名を公開鍵で開いた値。</summary>
        public int Opened { get; }
        public bool Verified => Ready && Opened == ReceivedHash;
        public CertificateChain Chain { get; }
    }
}
