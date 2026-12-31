// Le formule dei file di dati: conti e condizioni che si leggono a voce («1200 + 800 * livello», «fazione.civile e onore >= 6»).
// Si controllano per intero quando il file viene letto: nomi, parentesi e tipi. Un errore dice che cosa non va e in che punto,
// in italiano. Non c'è modo di scrivere cicli o di chiamare altro che i nomi del vocabolario dato (vedi EncounterWords.cs).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Melchior
{
    public sealed class FormulaError : Exception { public FormulaError(string m) : base(m) { } }

    public enum FormulaKind { Numero, Testo, Condizione }

    // Un pezzo di formula già controllato: secondo il tipo si usa una delle tre letture.
    public sealed class FormulaNode<T>
    {
        public FormulaKind kind; public string literal; public Func<T, double> num; public Func<T, string> str; public Func<T, bool> yes;
        public static FormulaNode<T> N(Func<T, double> f) => new() { kind = FormulaKind.Numero, num = f };
        public static FormulaNode<T> S(Func<T, string> f) => new() { kind = FormulaKind.Testo, str = f };
        public static FormulaNode<T> B(Func<T, bool> f) => new() { kind = FormulaKind.Condizione, yes = f };
        // Come si scrive dentro un testo: i numeri senza decimali.
        public Func<T, string> Shown => kind == FormulaKind.Testo ? str : kind == FormulaKind.Numero ? c => Formula.Int(num(c)).ToString(CultureInfo.InvariantCulture) : null;
    }

    // Il vocabolario: valori e funzioni che le formule possono nominare.
    public sealed class FormulaWords<T>
    {
        public sealed class Function { public FormulaKind[] args; public FormulaKind gives; public Func<FormulaNode<T>[], FormulaNode<T>> make; }
        public readonly Dictionary<string, FormulaNode<T>> values = new(); public readonly Dictionary<string, Function> functions = new();
        public void Num(string name, Func<T, double> f) => values[name] = FormulaNode<T>.N(f);
        public void Str(string name, Func<T, string> f) => values[name] = FormulaNode<T>.S(f);
        public void Yes(string name, Func<T, bool> f) => values[name] = FormulaNode<T>.B(f);
        public void Fun(string name, Func<FormulaNode<T>[], FormulaNode<T>> make, params FormulaKind[] args) => functions[name] = new Function { args = args, make = make };
    }

    public static class Formula
    {
        // Un numero di formula diventa intero troncando, come nel codice; ciò che non è un numero vale zero.
        public static int Int(double d) => double.IsNaN(d) || double.IsInfinity(d) ? 0 : (int)Math.Clamp(d, -1e9, 1e9);

        // Il nome più vicino a quello scritto, per i suggerimenti («forse …»).
        public static string Hint(string name, IEnumerable<string> known)
        {
            string best = null; int bd = Math.Max(2, name.Length / 3) + 1;
            foreach (var k in known) { int d = Distance(name.ToLowerInvariant(), k.ToLowerInvariant()); if (d < bd) { bd = d; best = k; } }
            return best == null ? "" : $" (forse «{best}»)";
        }
        static int Distance(string a, string b)
        {
            var p = Enumerable.Range(0, b.Length + 1).ToArray();
            for (int i = 1; i <= a.Length; i++) { int diag = p[0]; p[0] = i; for (int j = 1; j <= b.Length; j++) { int up = p[j]; p[j] = Math.Min(Math.Min(p[j], p[j - 1]) + 1, diag + (a[i - 1] == b[j - 1] ? 0 : 1)); diag = up; } }
            return p[b.Length];
        }

        public static FormulaNode<T> Parse<T>(string text, FormulaWords<T> voc, IEnumerable<string> locals, Func<string, FormulaNode<T>> local) => new Reader<T>(text, voc, locals, local).All();

        sealed class Reader<T>
        {
            readonly string s; readonly FormulaWords<T> voc; readonly HashSet<string> locals; readonly Func<string, FormulaNode<T>> local; readonly List<(string t, char k, int at)> tok = new(); int i;
            public Reader(string text, FormulaWords<T> v, IEnumerable<string> names, Func<string, FormulaNode<T>> l) { s = text; voc = v; locals = new HashSet<string>(names); local = l; Split(); }

            static string What(FormulaKind k) => k switch { FormulaKind.Numero => "un numero", FormulaKind.Testo => "un testo", _ => "una condizione" };
            FormulaError Err(string why, int at = -1) => new($"formula «{s}»{(at > 0 ? $", carattere {at + 1}" : "")}: {why}");
            void Split()
            {
                int p = 0; bool Letter(char c) => char.IsLetterOrDigit(c) || c == '_' || c == '.';
                while (p < s.Length)
                {
                    char c = s[p]; int at = p; if (char.IsWhiteSpace(c)) { p++; continue; }
                    if (char.IsDigit(c)) { while (p < s.Length && (char.IsDigit(s[p]) || s[p] == '.')) p++; tok.Add((s[at..p], 'n', at)); }
                    else if (char.IsLetter(c) || c == '_') { while (p < s.Length && Letter(s[p])) p++; tok.Add((s[at..p], 'w', at)); }
                    else if (c == '\'') { int end = s.IndexOf('\'', p + 1); if (end < 0) throw Err("manca l'apostrofo che chiude il testo", at); tok.Add((s[(p + 1)..end], 's', at)); p = end + 1; }
                    else
                    {
                        string two = p + 1 < s.Length ? s.Substring(p, 2) : ""; string op = two is "<=" or ">=" or "==" or "!=" ? two : c.ToString();
                        if (op == "=") throw Err("per confrontare si usa «==»", at); if ("+-*/(),<>".IndexOf(op[0]) < 0 && op.Length == 1) throw Err($"il segno «{c}» non si può usare", at);
                        tok.Add((op, 'o', at)); p += op.Length;
                    }
                }
                tok.Add(("", 'z', s.Length));
            }
            bool Is(string t, char k = 'o') => tok[i].k == k && tok[i].t == t;
            bool Take(string t, char k = 'o') { if (!Is(t, k)) return false; i++; return true; }
            void Need(FormulaNode<T> n, FormulaKind k, int at) { if (n.kind != k) throw Err($"qui serve {What(k)}, non {What(n.kind)}", at); }

            public FormulaNode<T> All() { if (tok.Count == 1) throw Err("è vuota"); var n = Or(); if (tok[i].k != 'z') throw Err($"non si capisce «{tok[i].t}»", tok[i].at); return n; }
            FormulaNode<T> Or() { int at = tok[i].at; var a = And(); while (Take("o", 'w')) { int bt = tok[i].at; var b = And(); Need(a, FormulaKind.Condizione, at); Need(b, FormulaKind.Condizione, bt); var (x, y) = (a.yes, b.yes); a = FormulaNode<T>.B(c => x(c) || y(c)); } return a; }
            FormulaNode<T> And() { int at = tok[i].at; var a = Not(); while (Take("e", 'w')) { int bt = tok[i].at; var b = Not(); Need(a, FormulaKind.Condizione, at); Need(b, FormulaKind.Condizione, bt); var (x, y) = (a.yes, b.yes); a = FormulaNode<T>.B(c => x(c) && y(c)); } return a; }
            FormulaNode<T> Not() { if (!Take("non", 'w')) return Compare(); int at = tok[i].at; var a = Not(); Need(a, FormulaKind.Condizione, at); var x = a.yes; return FormulaNode<T>.B(c => !x(c)); }
            FormulaNode<T> Compare()
            {
                int at = tok[i].at; var a = Sum(); if (tok[i].k != 'o' || tok[i].t is not ("<" or ">" or "<=" or ">=" or "==" or "!=")) return a;
                string op = tok[i++].t; int bt = tok[i].at; var b = Sum(); if (a.kind != b.kind) throw Err($"si confronta {What(a.kind)} con {What(b.kind)}", bt);
                if (a.kind == FormulaKind.Testo) { var (x, y) = (a.str, b.str); return op switch { "==" => FormulaNode<T>.B(c => x(c) == y(c)), "!=" => FormulaNode<T>.B(c => x(c) != y(c)), _ => throw Err("fra due testi valgono solo «==» e «!=»", at) }; }
                Need(a, FormulaKind.Numero, at); var (p, q) = (a.num, b.num);
                return op switch { "<" => FormulaNode<T>.B(c => p(c) < q(c)), ">" => FormulaNode<T>.B(c => p(c) > q(c)), "<=" => FormulaNode<T>.B(c => p(c) <= q(c)), ">=" => FormulaNode<T>.B(c => p(c) >= q(c)), "==" => FormulaNode<T>.B(c => p(c) == q(c)), _ => FormulaNode<T>.B(c => p(c) != q(c)) };
            }
            FormulaNode<T> Sum()
            {
                int at = tok[i].at; var a = Product();
                while (Is("+") || Is("-")) { bool plus = tok[i++].t == "+"; int bt = tok[i].at; var b = Product(); Need(a, FormulaKind.Numero, at); Need(b, FormulaKind.Numero, bt); var (x, y) = (a.num, b.num); a = plus ? FormulaNode<T>.N(c => x(c) + y(c)) : FormulaNode<T>.N(c => x(c) - y(c)); }
                return a;
            }
            FormulaNode<T> Product()
            {
                int at = tok[i].at; var a = Unary();
                while (Is("*") || Is("/")) { bool times = tok[i++].t == "*"; int bt = tok[i].at; var b = Unary(); Need(a, FormulaKind.Numero, at); Need(b, FormulaKind.Numero, bt); var (x, y) = (a.num, b.num); a = times ? FormulaNode<T>.N(c => x(c) * y(c)) : FormulaNode<T>.N(c => { double d = y(c); return d == 0 ? 0 : x(c) / d; }); }
                return a;
            }
            FormulaNode<T> Unary() { if (!Take("-")) return Atom(); int at = tok[i].at; var a = Unary(); Need(a, FormulaKind.Numero, at); var x = a.num; return FormulaNode<T>.N(c => -x(c)); }
            FormulaNode<T> Atom()
            {
                var (t, k, at) = tok[i++];
                if (k == 'n') { if (!double.TryParse(t, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out double d)) throw Err($"«{t}» non è un numero", at); return FormulaNode<T>.N(_ => d); }
                if (k == 's') { var lit = FormulaNode<T>.S(_ => t); lit.literal = t; return lit; }
                if (k == 'o' && t == "(") { var a = Or(); if (!Take(")")) throw Err("manca una parentesi chiusa", tok[i].at); return a; }
                if (k == 'z') throw Err("finisce a metà"); if (k != 'w') throw Err($"non ci si aspettava «{t}»", at);
                if (Take("("))
                {
                    if (!voc.functions.TryGetValue(t, out var f)) throw Err($"la funzione «{t}» non esiste{Hint(t, voc.functions.Keys)}", at);
                    var args = new List<FormulaNode<T>>(); var ats = new List<int>(); if (!Is(")")) do { ats.Add(tok[i].at); args.Add(Or()); } while (Take(",")); if (!Take(")")) throw Err("manca una parentesi chiusa", tok[i].at);
                    if (t == "se")
                    {
                        if (args.Count != 3) throw Err("«se» vuole una condizione e due valori: se(condizione, valore, altrimenti)", at); Need(args[0], FormulaKind.Condizione, ats[0]); if (args[1].kind != args[2].kind) throw Err("i due valori di «se» devono essere dello stesso tipo", at);
                        var q = args[0].yes; var (x, y) = (args[1], args[2]); return x.kind == FormulaKind.Numero ? FormulaNode<T>.N(c => q(c) ? x.num(c) : y.num(c)) : x.kind == FormulaKind.Testo ? FormulaNode<T>.S(c => q(c) ? x.str(c) : y.str(c)) : FormulaNode<T>.B(c => q(c) ? x.yes(c) : y.yes(c));
                    }
                    if (args.Count != f.args.Length) throw Err($"«{t}» vuole {f.args.Length} {(f.args.Length == 1 ? "valore" : "valori")}, non {args.Count}", at);
                    for (int j = 0; j < args.Count; j++) Need(args[j], f.args[j], ats[j]); return f.make(args.ToArray());
                }
                if (locals.Contains(t)) return local(t);
                if (voc.values.TryGetValue(t, out var v)) return v;
                if (voc.functions.ContainsKey(t)) throw Err($"«{t}» è una funzione: vuole le parentesi", at);
                throw Err($"il nome «{t}» non esiste{Hint(t, voc.values.Keys.Concat(locals))}", at);
            }
        }

        // Un testo con segnaposti: ciò che sta fra graffe è una formula, e se ne scrive il risultato.
        public static Func<T, string> Template<T>(string text, FormulaWords<T> voc, IEnumerable<string> locals, Func<string, FormulaNode<T>> local)
        {
            var parts = new List<Func<T, string>>(); int p = 0;
            while (p < text.Length)
            {
                int a = text.IndexOf('{', p), b0 = text.IndexOf('}', p); if (b0 >= 0 && (a < 0 || b0 < a)) throw new FormulaError($"nel testo «{Short(text)}» c'è una graffa chiusa senza quella aperta");
                if (a < 0) { string tail = text[p..]; parts.Add(_ => tail); break; }
                if (a > p) { string lit = text[p..a]; parts.Add(_ => lit); }
                int b = text.IndexOf('}', a); if (b < 0) throw new FormulaError($"nel testo «{Short(text)}» manca la graffa che chiude un segnaposto");
                var n = Parse(text[(a + 1)..b], voc, locals, local); parts.Add(n.Shown ?? throw new FormulaError($"il segnaposto «{text[a..(b + 1)]}» è una condizione: in un testo servono un nome o un numero")); p = b + 1;
            }
            if (parts.Count == 1) return parts[0];
            return c => { var sb = new StringBuilder(); foreach (var f in parts) sb.Append(f(c)); return sb.ToString(); };
        }
        internal static string Short(string s) => s.Length <= 40 ? s : s[..40] + "…";
    }
}
