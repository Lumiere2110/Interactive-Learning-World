using System;
using System.Collections.Generic;
using System.Linq;

namespace ILW.Models.Eng.Circuits
{
    public enum ElementKind { Resistor, VoltageSource }

    /// <summary>
    /// 回路の素子（不変）。抵抗は From–To の間に R（> 0）。
    /// 電圧源は From が −極、To が ＋極で、電位(To) − 電位(From) = 値（起電力）。
    /// </summary>
    public sealed class Element
    {
        private Element(string name, ElementKind kind, int from, int to, Rational value)
        {
            Name = name ?? throw new ArgumentNullException(nameof(name));
            Kind = kind;
            From = from;
            To = to;
            Value = value;
        }

        public static Element Resistor(string name, int a, int b, Rational ohms)
        {
            if (ohms <= Rational.Zero) throw new ArgumentException("抵抗値は正であること（" + name + " = " + ohms + "）。", nameof(ohms));
            return new Element(name, ElementKind.Resistor, a, b, ohms);
        }

        /// <summary>電圧源。minus が −極、plus が ＋極。</summary>
        public static Element Source(string name, int minus, int plus, Rational volts) =>
            new Element(name, ElementKind.VoltageSource, minus, plus, volts);

        public string Name { get; }
        public ElementKind Kind { get; }
        public int From { get; }
        public int To { get; }
        /// <summary>抵抗なら Ω、電圧源なら V。</summary>
        public Rational Value { get; }
        public override string ToString() => Name + "(" + From + "-" + To + ", " + Value + ")";
    }

    /// <summary>回路（不変）。節点は 0〜n−1 で、節点 0 を電位の基準（0 V）とする。</summary>
    public sealed class Circuit
    {
        public Circuit(IReadOnlyList<string> nodeLabels, IEnumerable<Element> elements)
        {
            if (nodeLabels == null) throw new ArgumentNullException(nameof(nodeLabels));
            if (nodeLabels.Count < 2) throw new ArgumentException("節点は2つ以上必要。", nameof(nodeLabels));
            NodeLabels = nodeLabels.ToList().AsReadOnly();
            Elements = (elements ?? throw new ArgumentNullException(nameof(elements))).ToList().AsReadOnly();
            var names = new HashSet<string>();
            foreach (var e in Elements)
            {
                if (e.From < 0 || e.From >= NodeCount || e.To < 0 || e.To >= NodeCount)
                    throw new ArgumentException("素子 " + e.Name + " の端が節点の範囲外。", nameof(elements));
                if (e.From == e.To) throw new ArgumentException("素子 " + e.Name + " の両端が同じ節点。", nameof(elements));
                if (!names.Add(e.Name)) throw new ArgumentException("素子の名前 " + e.Name + " が重なっている。", nameof(elements));
            }
        }

        public int NodeCount => NodeLabels.Count;
        public IReadOnlyList<string> NodeLabels { get; }
        public IReadOnlyList<Element> Elements { get; }
        public Element this[string name] => Elements.FirstOrDefault(e => e.Name == name) ?? throw new KeyNotFoundException("素子 " + name + " は無い。");
        public IEnumerable<Element> Resistors => Elements.Where(e => e.Kind == ElementKind.Resistor);
        public IEnumerable<Element> Sources => Elements.Where(e => e.Kind == ElementKind.VoltageSource);
    }
}
