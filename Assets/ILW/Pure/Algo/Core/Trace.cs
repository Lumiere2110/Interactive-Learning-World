using System;
using System.Collections.Generic;
using System.Linq;

namespace ILW.Algo.Core
{
    /// <summary>
    /// 処理の種類（設計書 §4.2）。表示に依存しない言葉で「何が起きたか」を表す。
    /// 分野が増えたら種類を足す（既存の種類の意味は変えない）。
    /// </summary>
    public enum EventKind
    {
        /// <summary>外側の繰り返しの1回の始まり（A = 何回目か、0 から）。</summary>
        Pass,
        /// <summary>位置 A と B の値を比べた（Result：A の値が小さい -1、等しい 0、大きい 1）。</summary>
        Compare,
        /// <summary>位置 A と B の値を入れ替えた。</summary>
        Swap,
        /// <summary>位置 A の値が確定した（これ以後動かない）。</summary>
        Fix,
        /// <summary>この回に交換があったかを調べた（Result：あった 1、無かった 0）。</summary>
        CheckSwapped,
        /// <summary>処理の終わり（残りの位置もすべて確定）。</summary>
        Done,
        /// <summary>名前の付いた位置（Name）を位置 A に置く（例：選択ソートの「最小の候補」）。</summary>
        Point,
        /// <summary>位置 A に値 Result を書き込む（B は値をどこから持ってきたか。配列の外からなら -1）。</summary>
        Write,
        /// <summary>配列を変えない処理（変数の更新・条件を調べるなど）。何をしたかは説明の文と変数で表す。</summary>
        Step,
        /// <summary>関数が値を返して終わる（Result = 返す値）。並べ替えではないので位置は確定させない。</summary>
        End,
        /// <summary>位置 A のマスを空にする（取り出した・消した・free した）。</summary>
        Erase,
        /// <summary>ノード A のつながりを B にする（B = −1 は NULL）。Name は、つながりの名前（null は next、木では left・right）。</summary>
        Link,
        /// <summary>1 つの操作（関数）が値 Result を返した（データ構造の操作。記録は続く）。</summary>
        Return,
        /// <summary>関数 Name を呼んだ（呼び出しの積み重ねに 1 つ積む。A = 引数のノード、NULL は −1）。</summary>
        Call,
        /// <summary>関数から戻った（呼び出しの積み重ねから 1 つ外す。Result = 返す値）。</summary>
        Leave,
        /// <summary>名前 Name の並び（木の探索のキュー・訪れた順）の後ろに A を足す。</summary>
        Push,
        /// <summary>名前 Name の並びの先頭を外す（キューから取り出す）。</summary>
        Shift,
        /// <summary>名前 Name の並びを空にする。</summary>
        Clear,
        /// <summary>名前 Name の配列の位置 A に値 Result を書く（足りなければ 0 で伸ばす。グラフの d[]・prev[] など）。</summary>
        Assign,
        /// <summary>名前 Name の並びの最後を外す（スタックから取り出す）。</summary>
        Pop,
        /// <summary>名前 Name の配列の位置 0〜A−1 を、Result ＋ B × 位置 にする（すべて 0 に・すべて INF に・parent[i] = i など。A 以降は変えない）。</summary>
        Fill,
        /// <summary>名前 Name の配列の、Result 個ずつの組 A と B を入れ替える（クラスカル法の辺 (u, v, w) の並べ替え）。</summary>
        SwapItems,
    }

    /// <summary>呼び出しの積み重ねの 1 段：関数の名前と、引数のノード（NULL は −1）。</summary>
    public readonly struct CallFrame : IEquatable<CallFrame>
    {
        public CallFrame(string function, int node) { Function = function; Node = node; }
        public string Function { get; }
        public int Node { get; }
        public bool Equals(CallFrame o) => Function == o.Function && Node == o.Node;
        public override bool Equals(object obj) => obj is CallFrame o && Equals(o);
        public override int GetHashCode() => (Function?.GetHashCode() ?? 0) * 31 + Node;
        public override string ToString() => Function + "(" + Node + ")";
    }

    /// <summary>
    /// 処理1つ。A・B は関係する位置（使わなければ -1）。LineId は表示する C のコードの行の印（コードに対応しなければ null）。
    /// Vars は、その行を実行する時点の C の変数の値（コード表示と、C の実行との突き合わせに使う）。
    /// </summary>
    public sealed class AlgoEvent
    {
        public AlgoEvent(EventKind kind, int a = -1, int b = -1, int result = 0, string lineId = null,
            IReadOnlyDictionary<string, int> vars = null, string textKey = null, IReadOnlyDictionary<string, string> textArgs = null,
            string name = null, (int lo, int hi)? setRange = null)
        {
            SetRange = setRange;
            Kind = kind;
            A = a;
            B = b;
            Result = result;
            LineId = lineId;
            Vars = vars ?? new Dictionary<string, int>();
            TextKey = textKey;
            TextArgs = textArgs ?? new Dictionary<string, string>();
            Name = name;
        }

        /// <summary>説明の文のひな形の鍵（教材データの texts）。文そのものは教材データにある。</summary>
        public string TextKey { get; }
        /// <summary>説明の文に差し込む値（エンジンがその時点の配列から出す）。</summary>
        public IReadOnlyDictionary<string, string> TextArgs { get; }
        /// <summary>Point の位置の名前（それ以外は null）。</summary>
        public string Name { get; }
        /// <summary>この処理で「範囲」（探す範囲など、lo〜hi）を決め直すなら、その範囲（hi &lt; lo は空）。</summary>
        public (int lo, int hi)? SetRange { get; }

        public EventKind Kind { get; }
        public int A { get; }
        public int B { get; }
        public int Result { get; }
        public string LineId { get; }
        public IReadOnlyDictionary<string, int> Vars { get; }

        public override string ToString() =>
            Kind + "(" + A + "," + B + "," + Result + ")" + (LineId != null ? " @" + LineId : "") +
            (Vars.Count > 0 ? " {" + string.Join(",", Vars.Select(kv => kv.Key + "=" + kv.Value)) + "}" : "");
    }

    /// <summary>
    /// 回数（設計書 §4.3）。比較＝データの値どうしの比較（添字の比較は数えない）。交換＝入れ替えの回数。
    /// 書き込み＝配列への代入（交換は含めない）。ステップ＝処理（イベント）の数。
    /// </summary>
    public readonly struct Counters : IEquatable<Counters>
    {
        public Counters(int comparisons, int swaps, int writes, int steps)
        {
            Comparisons = comparisons; Swaps = swaps; Writes = writes; Steps = steps;
        }

        public int Comparisons { get; }
        public int Swaps { get; }
        public int Writes { get; }
        public int Steps { get; }

        public Counters After(AlgoEvent e) => new Counters(
            Comparisons + (e.Kind == EventKind.Compare ? 1 : 0),
            Swaps + (e.Kind == EventKind.Swap ? 1 : 0),
            Writes + (e.Kind == EventKind.Write ? 1 : 0),
            Steps + 1);

        public bool Equals(Counters o) => Comparisons == o.Comparisons && Swaps == o.Swaps && Writes == o.Writes && Steps == o.Steps;
        public override bool Equals(object obj) => obj is Counters o && Equals(o);
        public override int GetHashCode() => ((Comparisons * 397 ^ Swaps) * 397 ^ Writes) * 397 ^ Steps;
        public override string ToString() => "比較 " + Comparisons + "・交換 " + Swaps + "・書き込み " + Writes + "・ステップ " + Steps;
    }

    /// <summary>
    /// 配列の状態（不変）：値・確定した位置・名前の付いた位置（例：最小の候補、スタックの top）・範囲、
    /// データ構造では「使っていないマス」（Empty）と、次のノードへのつながり（Next、−1 は NULL。連結リストだけ）。
    /// </summary>
    public sealed class ArrayState
    {
        private readonly int[] values;
        private readonly bool[] fixedFlags;
        private readonly bool[] empty;
        private readonly int[] next;
        private readonly int[] left;
        private readonly int[] right;
        private readonly CallFrame[] frames;
        private readonly Dictionary<string, int[]> lists;
        private readonly Dictionary<string, int> pointers;

        /// <summary>範囲（探す範囲など、lo〜hi。無ければ null。hi &lt; lo は空の範囲）。</summary>
        public (int lo, int hi)? Range { get; }

        public ArrayState(IReadOnlyList<int> values, IReadOnlyList<bool> fixedFlags = null, IReadOnlyDictionary<string, int> pointers = null,
            (int lo, int hi)? range = null, IReadOnlyList<bool> empty = null, IReadOnlyList<int> next = null,
            IReadOnlyList<int> left = null, IReadOnlyList<int> right = null, IReadOnlyList<CallFrame> frames = null,
            IReadOnlyDictionary<string, int[]> lists = null)
        {
            if (values == null) throw new ArgumentNullException(nameof(values));
            Range = range;
            this.values = values.ToArray();
            this.fixedFlags = fixedFlags?.ToArray() ?? new bool[this.values.Length];
            this.empty = empty?.ToArray() ?? new bool[this.values.Length];
            this.next = next?.ToArray();
            this.left = left?.ToArray();
            this.right = right?.ToArray();
            if ((this.left == null) != (this.right == null)) throw new ArgumentException("left と right は両方持つか、両方持たない。");
            this.frames = frames?.ToArray() ?? new CallFrame[0];
            this.lists = lists != null ? lists.ToDictionary(kv => kv.Key, kv => kv.Value.ToArray()) : new Dictionary<string, int[]>();
            if (this.fixedFlags.Length != this.values.Length || this.empty.Length != this.values.Length || (this.next != null && this.next.Length != this.values.Length)
                || (this.left != null && (this.left.Length != this.values.Length || this.right.Length != this.values.Length)))
                throw new ArgumentException("印の数が値の数と違う。");
            this.pointers = pointers != null ? pointers.ToDictionary(kv => kv.Key, kv => kv.Value) : new Dictionary<string, int>();
        }

        /// <summary>データ構造の最初の状態：capacity 個のマスがすべて空。linked なら Next（すべて NULL）も持つ。</summary>
        public static ArrayState EmptyCells(int capacity, bool linked, IReadOnlyDictionary<string, int> pointers = null) =>
            new ArrayState(new int[capacity], null, pointers, null, Enumerable.Repeat(true, capacity).ToArray(),
                linked ? Enumerable.Repeat(-1, capacity).ToArray() : null);

        /// <summary>木の最初の状態：capacity 個のノードがすべて空で、left・right はすべて NULL。</summary>
        public static ArrayState EmptyTree(int capacity, IReadOnlyDictionary<string, int> pointers = null) =>
            new ArrayState(new int[capacity], null, pointers, null, Enumerable.Repeat(true, capacity).ToArray(), null,
                Enumerable.Repeat(-1, capacity).ToArray(), Enumerable.Repeat(-1, capacity).ToArray());

        /// <summary>名前の付いた位置（無ければ空）。値が −1 のときは NULL・どこも指していない。</summary>
        public IReadOnlyDictionary<string, int> Pointers => pointers;

        public int Count => values.Length;
        public int this[int i] => values[i];
        public IReadOnlyList<int> Values => values;
        public bool IsFixed(int i) => fixedFlags[i];
        public IReadOnlyList<bool> FixedFlags => fixedFlags;
        /// <summary>そのマスを使っていない（データ構造で、まだ入れていない・取り出した・free した）。</summary>
        public bool IsEmpty(int i) => empty[i];
        public IReadOnlyList<bool> EmptyFlags => empty;
        /// <summary>つながり（連結リストのノードの next。−1 は NULL）。つながりを持たない状態では null。</summary>
        public IReadOnlyList<int> Next => next;
        /// <summary>木のノードの左の子・右の子（−1 は NULL）。木でなければ null。</summary>
        public IReadOnlyList<int> Left => left;
        public IReadOnlyList<int> Right => right;
        /// <summary>呼び出しの積み重ね（最初が一番外側の呼び出し、最後が今実行している関数）。</summary>
        public IReadOnlyList<CallFrame> Frames => frames;
        /// <summary>名前の付いた並び（木の探索のキュー・訪れた順）。無い名前は空の並び。</summary>
        public IReadOnlyList<int> List(string name) => lists.TryGetValue(name, out var l) ? l : new int[0];
        public IEnumerable<string> ListNames => lists.Keys;

        private ArrayState With(int[] v = null, bool[] f = null, Dictionary<string, int> p = null, bool[] em = null, int[] nx = null,
            (int lo, int hi)? range = null, bool setRange = false, int[] lf = null, int[] rt = null, CallFrame[] fr = null,
            Dictionary<string, int[]> ls = null) =>
            new ArrayState(v ?? values, f ?? fixedFlags, p ?? pointers, setRange ? range : Range, em ?? empty, nx ?? next,
                lf ?? left, rt ?? right, fr ?? frames, ls ?? lists);

        /// <summary>イベントを当てた次の状態（イベントで状態を進める唯一の場所。巻き戻しは前の状態を使う）。</summary>
        public ArrayState Apply(AlgoEvent e)
        {
            var after = ApplyKind(e);
            return e.SetRange == null ? after : after.With(range: e.SetRange, setRange: true);
        }

        private ArrayState ApplyKind(AlgoEvent e)
        {
            switch (e.Kind)
            {
                case EventKind.Swap:
                {
                    var v = values.ToArray();
                    (v[e.A], v[e.B]) = (v[e.B], v[e.A]);
                    return With(v: v);
                }
                case EventKind.Fix:
                {
                    var f = fixedFlags.ToArray();
                    f[e.A] = true;
                    return With(f: f);
                }
                case EventKind.Write:
                {
                    // 書き込んだマスは使っているマスになる
                    var v = values.ToArray();
                    v[e.A] = e.Result;
                    var em = empty.ToArray();
                    em[e.A] = false;
                    return With(v: v, em: em);
                }
                case EventKind.Erase:
                {
                    var em = empty.ToArray();
                    em[e.A] = true;
                    var nx = next?.ToArray();
                    if (nx != null) nx[e.A] = -1;
                    var lf = left?.ToArray();
                    var rt = right?.ToArray();
                    if (lf != null) { lf[e.A] = -1; rt[e.A] = -1; }
                    return With(em: em, nx: nx, lf: lf, rt: rt);
                }
                case EventKind.Link:
                {
                    if (e.Name == "left" || e.Name == "right")
                    {
                        if (left == null) throw new InvalidOperationException("木でない状態に left・right の Link は使えない。");
                        var lr = (e.Name == "left" ? left : right).ToArray();
                        lr[e.A] = e.B;
                        return e.Name == "left" ? With(lf: lr) : With(rt: lr);
                    }
                    if (e.Name != null) throw new InvalidOperationException("つながりの名前 " + e.Name + " は無い。");
                    if (next == null) throw new InvalidOperationException("つながりを持たない状態に Link は使えない。");
                    var nx = next.ToArray();
                    nx[e.A] = e.B;
                    return With(nx: nx);
                }
                case EventKind.Call:
                    return With(fr: frames.Append(new CallFrame(e.Name, e.A)).ToArray());
                case EventKind.Leave:
                    if (frames.Length == 0) throw new InvalidOperationException("呼び出していないのに戻った（記録の誤り）。");
                    return With(fr: frames.Take(frames.Length - 1).ToArray());
                case EventKind.Assign:
                {
                    if (e.A < 0) throw new InvalidOperationException("配列 " + e.Name + " の位置が負（記録の誤り）。");
                    var ls = new Dictionary<string, int[]>(lists);
                    var cur = List(e.Name).ToList();
                    while (cur.Count <= e.A) cur.Add(0);
                    cur[e.A] = e.Result;
                    ls[e.Name] = cur.ToArray();
                    return With(ls: ls);
                }
                case EventKind.Fill:
                {
                    var ls = new Dictionary<string, int[]>(lists);
                    var cur = List(e.Name).ToList();
                    while (cur.Count < e.A) cur.Add(0);
                    for (var i = 0; i < e.A; i++) cur[i] = e.Result + e.B * i;
                    ls[e.Name] = cur.ToArray();
                    return With(ls: ls);
                }
                case EventKind.SwapItems:
                {
                    var size = e.Result;
                    var cur = List(e.Name).ToList();
                    while (cur.Count < (System.Math.Max(e.A, e.B) + 1) * size) cur.Add(0);
                    for (var k = 0; k < size; k++) (cur[e.A * size + k], cur[e.B * size + k]) = (cur[e.B * size + k], cur[e.A * size + k]);
                    var ls = new Dictionary<string, int[]>(lists) { [e.Name] = cur.ToArray() };
                    return With(ls: ls);
                }
                case EventKind.Pop:
                {
                    var cur = List(e.Name);
                    if (cur.Count == 0) throw new InvalidOperationException("空の並び " + e.Name + " から取り出した（記録の誤り）。");
                    var ls = new Dictionary<string, int[]>(lists) { [e.Name] = cur.Take(cur.Count - 1).ToArray() };
                    return With(ls: ls);
                }
                case EventKind.Push:
                case EventKind.Shift:
                case EventKind.Clear:
                {
                    var ls = new Dictionary<string, int[]>(lists);
                    var cur = List(e.Name);
                    if (e.Kind == EventKind.Shift && cur.Count == 0) throw new InvalidOperationException("空の並び " + e.Name + " から取り出した（記録の誤り）。");
                    ls[e.Name] = e.Kind == EventKind.Push ? cur.Append(e.A).ToArray() : e.Kind == EventKind.Shift ? cur.Skip(1).ToArray() : new int[0];
                    return With(ls: ls);
                }
                case EventKind.Point:
                {
                    var p = new Dictionary<string, int>(pointers) { [e.Name] = e.A };
                    return With(p: p);
                }
                case EventKind.Done:
                    // 終わったら名前の付いた位置は消す（すべて確定）
                    return new ArrayState(values, Enumerable.Repeat(true, values.Length).ToArray(), null, Range, empty, next, left, right, frames, lists);
                default:
                    return this; // 比較・繰り返しの始まり・調べるだけの処理・返す処理は状態を変えない
            }
        }

        public override string ToString() => "[" + string.Join(", ", values) + "]";
    }

    /// <summary>
    /// 記録（トレース）：最初の状態・処理の列・各処理の後の状態と回数（設計書 §4.1）。不変。
    /// 表示・コード・テスト・比較はすべてこれを読む。
    /// </summary>
    public sealed class Trace
    {
        public Trace(ArrayState initial, IReadOnlyList<AlgoEvent> events, IEnumerable<string> notes = null)
        {
            Initial = initial ?? throw new ArgumentNullException(nameof(initial));
            Events = events?.ToList() ?? throw new ArgumentNullException(nameof(events));
            var states = new List<ArrayState>(Events.Count);
            var counters = new List<Counters>(Events.Count);
            var s = initial;
            var c = default(Counters);
            foreach (var e in Events)
            {
                s = s.Apply(e);
                c = c.After(e);
                states.Add(s);
                counters.Add(c);
            }
            StatesAfter = states;
            CountersAfter = counters;
            Notes = (notes ?? Enumerable.Empty<string>()).ToList();
        }

        public ArrayState Initial { get; }
        public IReadOnlyList<AlgoEvent> Events { get; }
        /// <summary>StatesAfter[k] は Events[k] の後の状態。</summary>
        public IReadOnlyList<ArrayState> StatesAfter { get; }
        public IReadOnlyList<Counters> CountersAfter { get; }
        /// <summary>制限や打ち切りなどのお知らせ（隠さずに表示する）。</summary>
        public IReadOnlyList<string> Notes { get; }

        public int Length => Events.Count;
        public ArrayState Final => Length == 0 ? Initial : StatesAfter[Length - 1];
        public Counters Totals => Length == 0 ? default : CountersAfter[Length - 1];

        /// <summary>再生位置 k（0〜Length）の状態：k 個の処理を終えた後。</summary>
        public ArrayState StateAt(int k) => k <= 0 ? Initial : StatesAfter[Math.Min(k, Length) - 1];
        public Counters CountersAt(int k) => k <= 0 ? default : CountersAfter[Math.Min(k, Length) - 1];
        /// <summary>位置 k に来るときに起きた処理（k = 0 なら null）。</summary>
        public AlgoEvent EventAt(int k) => k <= 0 || k > Length ? null : Events[k - 1];
    }

    /// <summary>
    /// 再生の位置と速さ（設計書 §5）。位置 k は 0〜Length。進む・戻る・飛ぶ・再生・一時停止・速さ。
    /// 時間は外から渡す（Tick）ので、テストで決まった時間で動かせる。
    /// </summary>
    public sealed class TracePlayer
    {
        public const float MinSpeed = 0.25f;
        public const float MaxSpeed = 4f;
        /// <summary>速さ 1 のときの、1 処理あたりの秒数。</summary>
        public const float BaseInterval = 0.8f;

        private float elapsed;

        public TracePlayer(Trace trace) => Trace = trace ?? throw new ArgumentNullException(nameof(trace));

        public Trace Trace { get; private set; }
        public int Position { get; private set; }
        public bool IsPlaying { get; private set; }
        public float Speed { get; private set; } = 1f;
        public bool AtEnd => Position >= Trace.Length;

        /// <summary>位置が変わった（前の位置, 新しい位置）。1 つ進んだときだけ表示側は動きを付ける。</summary>
        public event Action<int, int> Moved;

        public ArrayState State => Trace.StateAt(Position);
        public Counters Counters => Trace.CountersAt(Position);
        public AlgoEvent LastEvent => Trace.EventAt(Position);
        /// <summary>次に起きる処理（終わりなら null）。</summary>
        public AlgoEvent NextEvent => Trace.EventAt(Position + 1);

        /// <summary>新しい記録に差し替えて最初から（実験の条件を変えたとき）。</summary>
        public void Load(Trace trace)
        {
            Trace = trace ?? throw new ArgumentNullException(nameof(trace));
            IsPlaying = false;
            elapsed = 0f;
            JumpTo(0);
        }

        public bool StepForward()
        {
            if (AtEnd) return false;
            JumpTo(Position + 1);
            return true;
        }

        public bool StepBack()
        {
            if (Position <= 0) return false;
            JumpTo(Position - 1);
            return true;
        }

        public void Reset()
        {
            IsPlaying = false;
            elapsed = 0f;
            JumpTo(0);
        }

        public void JumpTo(int k)
        {
            k = Math.Max(0, Math.Min(Trace.Length, k));
            var from = Position;
            Position = k;
            if (from != k) Moved?.Invoke(from, k);
        }

        public void Play()
        {
            if (AtEnd) JumpTo(0); // 終わりで再生したら最初から
            IsPlaying = true;
            elapsed = 0f;
        }

        public void Pause() => IsPlaying = false;

        /// <summary>速さ（0.25〜4 倍）。範囲外は端にする。</summary>
        public void SetSpeed(float speed)
        {
            if (float.IsNaN(speed)) throw new ArgumentException("数ではない速さ。", nameof(speed));
            Speed = Math.Max(MinSpeed, Math.Min(MaxSpeed, speed));
        }

        public float Interval => BaseInterval / Speed;

        /// <summary>時間を進める（再生中だけ）。終わりに着いたら止まる。</summary>
        public void Tick(float seconds)
        {
            if (!IsPlaying) return;
            elapsed += seconds;
            while (elapsed >= Interval && IsPlaying)
            {
                elapsed -= Interval;
                if (!StepForward()) IsPlaying = false;
            }
            if (AtEnd) IsPlaying = false;
        }
    }
}
