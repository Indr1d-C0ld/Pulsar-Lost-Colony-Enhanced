// Gli incontri scritti nei file JSON: lettura, controllo e montaggio nel catalogo.
// - Di serie: BepInEx/plugins/Melchior/incontri (nel progetto mod/incontri); se la cartella manca vale la copia dentro la DLL.
// - Dei giocatori: BepInEx/config/melchior.incontri, che gli aggiornamenti non toccano. Un file con lo stesso id sostituisce quello di serie.
// Ogni file si controlla per intero prima di usarlo; un incontro con errori si scarta da solo, gli altri restano. Gli errori finiscono nel
// registro e in melchior.incontri/errori.txt. La guida per chi scrive è mod/incontri/GUIDA.md, il vocabolario è in EncounterWords.cs.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Melchior
{
    public static partial class Encounters
    {
        // Lo stato della lettura sta in una classe a parte: non appartiene alla partita e non si azzera con lei (Session).
        static class Files
        {
            public static string Stock = "", Mine = ""; public static readonly List<string> Errors = new(), Warnings = new(), Added = new(), Replaced = new(), Off = new(); public static int StockErrors; public static bool Told;
        }
        public static IReadOnlyList<string> FileErrors => Files.Errors;
        static readonly string[] PlaceIds = { "relitto", "rovine", "giacimento", "anomalia", "cimitero", "faro", "deposito" };

        // Legge le due cartelle e rimonta il catalogo. Si può chiamare di nuovo a partita in corso: l'incontro aperto resta com'è.
        public static void Load(string stock, string mine)
        {
            Files.Stock = stock; Files.Mine = mine; Files.Errors.Clear(); Files.Warnings.Clear(); Files.Added.Clear(); Files.Replaced.Clear(); Files.Off.Clear(); Files.Told = false; Defs.RemoveAll(d => d.file != null);
            var code = Defs.Select(d => d.id).ToHashSet(); var all = StockFiles(stock);
            var mineDefs = new Dictionary<string, Def>(); var stockDefs = new Dictionary<string, Def>();
            foreach (var (name, text) in all.Where(x => IsEncounter(x.name))) ReadFile(name, text, code, stockDefs);
            Files.StockErrors = Files.Errors.Count;
            if (mine.Length > 0)
            {
                Prepare(mine, all);
                foreach (var (name, text) in FromDisk(mine).Where(x => IsEncounter(x.name))) ReadFile(name, text, code, mineDefs);
            }
            foreach (var (id, d) in mineDefs) { if (d.off) { if (stockDefs.Remove(id)) Files.Off.Add(id); else Files.Warnings.Add($"{d.file}: «{id}» non è un incontro di serie: non c'è niente da disattivare"); } else if (stockDefs.ContainsKey(id)) { stockDefs[id] = d; Files.Replaced.Add(id); } else { stockDefs[id] = d; Files.Added.Add(id); } }
            Defs.AddRange(stockDefs.Values.Where(d => !d.off));
            foreach (var d in stockDefs.Values) foreach (var id in d.leadsTo.Where(id => !Defs.Any(x => x.id == id)).Distinct()) Files.Warnings.Add($"{d.file}, incontro «{d.id}»: porta all'incontro «{id}», che non c'è{Formula.Hint(id, Defs.Select(x => x.id))}");
            foreach (var e in Files.Errors) Plugin.L.LogError("Incontri: " + e); foreach (var e in Files.Warnings) Plugin.L.LogWarning("Incontri: " + e);
            Plugin.L.LogInfo("Incontri: " + Summary()); if (mine.Length > 0) Report(mine);
        }
        public static string Reload() { Load(Files.Stock, Files.Mine); return Problems(); }
        public static string Problems() => Summary() + string.Concat(Files.Errors.Concat(Files.Warnings).Select(x => "\n      " + x));
        public static string Summary()
        {
            string L(string what, List<string> l) => l.Count == 0 ? "" : $", {l.Count} {what} ({string.Join(", ", l)})"; int f = Defs.Count(d => d.file != null);
            return $"{Defs.Count} in catalogo, {f} dai file e {Defs.Count - f} nel codice" + L("aggiunti", Files.Added) + L("modificati", Files.Replaced) + L("disattivati", Files.Off) + (Files.Errors.Count > 0 ? $", {Files.Errors.Count} errori" : "");
        }

        // ---- cartelle
        static bool IsEncounter(string name) => name.EndsWith(".json", StringComparison.OrdinalIgnoreCase) && !name.StartsWith("esempi/");
        static List<(string name, string text)> FromDisk(string dir)
        {
            var l = new List<(string, string)>(); if (!Directory.Exists(dir)) return l;
            foreach (var f in Directory.GetFiles(dir, "*", SearchOption.AllDirectories).Where(f => f.EndsWith(".json", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".md")).OrderBy(f => f, StringComparer.Ordinal))
            {
                string name = Path.GetRelativePath(dir, f).Replace('\\', '/');
                try { l.Add((name, File.ReadAllText(f))); } catch (Exception e) { Files.Errors.Add($"{name}: non si riesce a leggere il file ({e.Message})"); }
            }
            return l;
        }
        static List<(string name, string text)> StockFiles(string dir)
        {
            var l = FromDisk(dir); if (l.Any(x => IsEncounter(x.name))) return l; l.Clear();
            const string pre = "incontri/"; var asm = typeof(Encounters).Assembly;
            foreach (var r in asm.GetManifestResourceNames().Where(r => r.StartsWith(pre)).OrderBy(r => r, StringComparer.Ordinal)) { using var s = new StreamReader(asm.GetManifestResourceStream(r)); l.Add((r[pre.Length..], s.ReadToEnd())); }
            if (l.Count > 0) Plugin.L.LogWarning($"Incontri: {dir} non c'è o è vuota, uso la copia dentro la DLL."); else Files.Errors.Add($"nessun incontro di serie: manca la cartella {dir}");
            return l;
        }
        // La cartella dei giocatori nasce con la guida e gli esempi, e li tiene aggiornati.
        static void Prepare(string mine, List<(string name, string text)> all)
        {
            try
            {
                Directory.CreateDirectory(Path.Combine(mine, "esempi"));
                foreach (var (name, text) in all.Where(x => x.name == "GUIDA.md" || x.name.StartsWith("esempi/"))) { string f = Path.Combine(mine, name); if (!File.Exists(f) || File.ReadAllText(f) != text) SafeFile.Write(f, text); }
            }
            catch (Exception e) { Plugin.L.LogWarning($"Incontri: la cartella {mine} non si può preparare: {e.Message}"); }
        }
        static void Report(string mine)
        {
            string f = Path.Combine(mine, "errori.txt");
            try
            {
                if (Files.Errors.Count + Files.Warnings.Count == 0) { File.Delete(f); return; }
                SafeFile.Write(f, "Che cosa non va negli incontri. Un incontro con errori viene scartato, gli altri funzionano.\n\n" + string.Join("\n", Files.Errors.Select(x => "ERRORE  " + x).Concat(Files.Warnings.Select(x => "AVVISO  " + x))) + "\n");
            }
            catch (Exception e) { Plugin.L.LogWarning($"Incontri: errori.txt non scritto: {e.Message}"); }
        }
        // Al primo giro di una partita: se un file dei giocatori ha errori lo si dice sullo schermo di chi la guida.
        static void TellErrors()
        {
            if (Files.Told) return; Files.Told = true; int n = Files.Errors.Count - Files.StockErrors;
            if (n > 0) Stations.ShowNotice("INCONTRI", $"{(n == 1 ? "C'è un errore" : $"Ci sono {n} errori")} negli incontri aggiunti: l'elenco è in BepInEx/config/melchior.incontri/errori.txt.");
        }

        // ---- un file: un incontro o un elenco di incontri
        static void ReadFile(string name, string text, HashSet<string> code, Dictionary<string, Def> into)
        {
            JsonDocument doc;
            try { doc = JsonDocument.Parse(text, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true }); }
            catch (JsonException e) { Files.Errors.Add($"{name}, riga {(e.LineNumber ?? 0) + 1}, colonna {(e.BytePositionInLine ?? 0) + 1}: il file non si legge. Di solito manca una virgola, una virgoletta o una parentesi, qui o subito prima"); return; }
            using (doc)
            {
                var root = doc.RootElement; var items = root.ValueKind == JsonValueKind.Array ? root.EnumerateArray().ToList() : new List<JsonElement> { root }; int n = 0;
                foreach (var e in items)
                {
                    n++; string where = items.Count > 1 ? $"{name}, incontro n. {n}" : name;
                    if (e.ValueKind != JsonValueKind.Object) { Files.Errors.Add($"{where}: un incontro si scrive fra graffe"); continue; }
                    var r = new Reading(); Def d;
                    try { d = r.Encounter(e, code); } catch (Exception x) { r.Err("", "non si riesce a leggere: " + x.Message); d = null; }
                    if (r.id.Length > 0) where = $"{name}, incontro «{r.id}»";
                    if (r.errors.Count == 0 && into.TryGetValue(d.id, out var twin)) r.Err("", $"c'è già in {twin.file}: ogni incontro ha un id suo");
                    if (r.errors.Count > 0) { Files.Errors.AddRange(r.errors.Select(x => where + x)); continue; }
                    d.file = name; into[d.id] = d;
                }
            }
        }

        // ---- lettura e controllo di un incontro: gli errori si raccolgono tutti, ognuno con il punto in cui sta
        sealed class Reading
        {
            public readonly List<string> errors = new(); public string id = ""; readonly HashSet<string> names = new(); public readonly List<string> leads = new();
            static readonly Regex Name = new("^[a-z][a-z0-9_]*$");
            public void Err(string at, string why) => errors.Add($"{(at.Length > 0 ? ", " + at : "")}: {why}");

            // Le chiavi ammesse in un oggetto; quelle che cominciano con _ sono appunti di chi scrive.
            void Keys(JsonElement e, string at, params string[] known)
            {
                var seen = new HashSet<string>();
                foreach (var p in e.EnumerateObject()) { if (p.Name.StartsWith("_")) continue; if (!seen.Add(p.Name)) Err(at, $"«{p.Name}» è scritto due volte"); else if (Array.IndexOf(known, p.Name) < 0) Err(at, $"la voce «{p.Name}» non esiste{Formula.Hint(p.Name, known)}"); }
            }
            static string Type(JsonElement e) => e.ValueKind switch { JsonValueKind.String => "un testo", JsonValueKind.Number => "un numero", JsonValueKind.True or JsonValueKind.False => "un vero/falso", JsonValueKind.Array => "un elenco", JsonValueKind.Object => "un oggetto", _ => "niente" };
            FormulaNode<Ctx> Local(string n) => FormulaNode<Ctx>.S(c => c.v.TryGetValue(n, out var x) ? x : "");

            FormulaNode<Ctx> Parse(string s, string at) { try { return Formula.Parse(s, Words, names, Local); } catch (FormulaError e) { Err(at, e.Message); return null; } }
            public Func<Ctx, double> Number(JsonElement e, string at)
            {
                if (e.ValueKind == JsonValueKind.Number) { double d = e.GetDouble(); return _ => d; }
                if (e.ValueKind != JsonValueKind.String) { Err(at, $"serve un numero o una formula, non {Type(e)}"); return _ => 0; }
                var n = Parse(e.GetString(), at); if (n != null && n.kind != FormulaKind.Numero) { Err(at, $"la formula «{e.GetString()}» non dà un numero"); return _ => 0; }
                return n?.num ?? (_ => 0);
            }
            public Func<Ctx, bool> Condition(JsonElement e, string at)
            {
                if (e.ValueKind != JsonValueKind.String) { Err(at, $"serve una condizione fra virgolette, non {Type(e)}"); return _ => false; }
                var n = Parse(e.GetString(), at); if (n != null && n.kind != FormulaKind.Condizione) { Err(at, $"la formula «{e.GetString()}» non è una condizione: serve un confronto, per esempio «onore >= 3»"); return _ => false; }
                return n?.yes ?? (_ => false);
            }
            // Un testo: una frase, oppure un elenco di pezzi di cui alcuni compaiono solo a una condizione.
            public Func<Ctx, string> Text(JsonElement e, string at)
            {
                switch (e.ValueKind)
                {
                    case JsonValueKind.String: try { return Formula.Template(e.GetString(), Words, names, Local); } catch (FormulaError x) { Err(at, x.Message); return _ => ""; }
                    case JsonValueKind.Array: var parts = e.EnumerateArray().Select(x => Text(x, at)).ToArray(); return c => string.Concat(parts.Select(p => p(c)));
                    case JsonValueKind.Object:
                        Keys(e, at, "se", "testo", "altrimenti"); if (!e.TryGetProperty("se", out var q) || !e.TryGetProperty("testo", out var t)) { Err(at, "un pezzo di testo condizionato vuole «se» e «testo»"); return _ => ""; }
                        var (yes, a) = (Condition(q, at), Text(t, at)); var b = e.TryGetProperty("altrimenti", out var o) ? Text(o, at) : _ => ""; return c => yes(c) ? a(c) : b(c);
                    default: Err(at, $"serve un testo, non {Type(e)}"); return _ => "";
                }
            }
            string Str(JsonElement e, string key, string at, string or, string[] allowed = null)
            {
                if (!e.TryGetProperty(key, out var x)) return or; if (x.ValueKind != JsonValueKind.String) { Err(at, $"«{key}» vuole un testo, non {Type(x)}"); return or; }
                string s = x.GetString(); if (allowed != null && Array.IndexOf(allowed, s) < 0) { Err(at, $"«{key}» non può valere «{s}»{Formula.Hint(s, allowed)}. Valgono: {string.Join(", ", allowed)}"); return or; } return s;
            }
            bool Bool(JsonElement e, string key, string at, bool or) { if (!e.TryGetProperty(key, out var x)) return or; if (x.ValueKind is JsonValueKind.True or JsonValueKind.False) return x.GetBoolean(); Err(at, $"«{key}» vuole true o false, non {Type(x)}"); return or; }
            List<JsonElement> List(JsonElement e, string key, string at, bool must)
            {
                if (!e.TryGetProperty(key, out var x)) { if (must) Err(at, $"manca «{key}»"); return new(); }
                if (x.ValueKind != JsonValueKind.Array) { Err(at, $"«{key}» vuole un elenco fra parentesi quadre, non {Type(x)}"); return new(); } return x.EnumerateArray().ToList();
            }

            public Def Encounter(JsonElement e, HashSet<string> code)
            {
                id = Str(e, "id", "", ""); if (id.Length == 0) Err("", "manca «id», il nome dell'incontro"); else if (!Name.IsMatch(id)) Err("", $"l'id «{id}» non va: lettere minuscole, cifre e _, cominciando da una lettera"); else if (code.Contains(id)) Err("", "questo incontro è legato a un altro sistema del mod e resta nel codice: scegliere un altro id");
                var d = new Def { id = id }; if (Bool(e, "disattivato", "", false)) { Keys(e, "", "id", "disattivato"); d.off = true; return d; }
                Keys(e, "", "id", "titolo", "dove", "peso", "stagioni", "quando", "specie", "variabili", "testo", "scelte", "senza_risposta", "si_ripresenta", "disattivato");
                d.title = Str(e, "titolo", "", ""); if (d.title.Length == 0) Err("", "manca «titolo»");
                string at = Str(e, "dove", "", "spazio", new[] { "spazio", "porto", "bordo" }); d.portOnly = at == "porto"; d.onboard = at == "bordo"; d.follow = Bool(e, "si_ripresenta", "", false);
                string place = id.StartsWith("luogo_") ? id[6..] : null; if (place != null && Array.IndexOf(PlaceIds, place) < 0) Err("", $"i luoghi da esplorare sono solo: {string.Join(", ", PlaceIds.Select(x => "luogo_" + x))}"); d.weight = place != null ? 0 : 1;

                // nomi usabili nelle formule: le variabili e ciò che gli effetti mettono in memoria
                var vars = new List<(string name, JsonElement value)>();
                if (e.TryGetProperty("variabili", out var vs)) { if (vs.ValueKind != JsonValueKind.Object) Err("variabili", $"serve un oggetto fra graffe, non {Type(vs)}"); else foreach (var p in vs.EnumerateObject()) { Declare(p.Name, "variabili"); vars.Add((p.Name, p.Value)); } }
                if (e.TryGetProperty("scelte", out var all)) Remembered(all);

                if (e.TryGetProperty("peso", out var w)) { var f = Number(w, "peso"); if (w.ValueKind == JsonValueKind.Number) { d.weight = w.GetDouble(); if (d.weight < 0) Err("peso", "non può essere negativo"); } else d.varying = f; }
                if (e.TryGetProperty("stagioni", out var ss)) { if (ss.ValueKind != JsonValueKind.Object) Err("stagioni", $"serve un oggetto fra graffe, non {Type(ss)}"); else foreach (var p in ss.EnumerateObject()) { if (Array.IndexOf(SeasonIds, p.Name) < 0) Err("stagioni", $"la stagione «{p.Name}» non esiste. Valgono: {string.Join(", ", SeasonIds)}"); else if (p.Value.ValueKind != JsonValueKind.Number) Err("stagioni", $"«{p.Name}» vuole un numero"); else d.seasons.Add((p.Name, p.Value.GetDouble())); } }

                var when = e.TryGetProperty("quando", out var q) ? Condition(q, "quando") : _ => true; string kind = Str(e, "specie", "", null, new[] { "sconosciuta", "tranquilla", "ostile" }); bool port = d.portOnly;
                d.when = c => (!port || c.port) && (place == null || c.poi == place) && (kind == null || PickSpecies(kind) != null) && when(c);
                var made = vars.Select(v => (v.name, run: Variable(v.value, $"variabile «{v.name}»"))).ToArray();
                d.setup = c => { if (kind != null) c.species = PickSpecies(kind)?.id; foreach (var (n, run) in made) c.v[n] = run(c); };
                if (e.TryGetProperty("testo", out var tx)) d.text = Text(tx, "testo"); else Err("", "manca «testo»");

                var choices = new List<(Func<Ctx, bool> show, Func<Ctx, Choice> make)>(); int k = 0, open = 0;
                foreach (var x in List(e, "scelte", "", true)) { k++; if (x.ValueKind != JsonValueKind.Object) { Err($"scelta {k}", "si scrive fra graffe"); continue; } if (!x.TryGetProperty("se", out _)) open++; choices.Add(OneChoice(x, $"scelta {k}")); }
                if (k == 0 && e.TryGetProperty("scelte", out _)) Err("", "«scelte» è vuoto: ne serve almeno una"); if (open > 4) Err("", $"le scelte sempre visibili sono {open}: sul pannello ce ne stanno quattro");
                d.choices = c => choices.Where(x => x.show(c)).Select(x => x.make(c)).ToArray();

                if (e.TryGetProperty("senza_risposta", out var sr))
                {
                    if (sr.ValueKind == JsonValueKind.String && sr.GetString() == "nessuna") d.auto = _ => -1; else if (sr.ValueKind == JsonValueKind.Number && sr.TryGetInt32(out int n) && n >= 1 && n <= Math.Max(1, k)) d.auto = _ => n - 1;
                    else Err("senza_risposta", "serve il numero di una scelta (1 è la prima) oppure «nessuna»");
                }
                d.leadsTo = leads; return d;
            }
            static Species.Def PickSpecies(string kind) => kind switch { "sconosciuta" => Species.Unmet(), "tranquilla" => Species.Met(s => !s.accord && s.attitude > -30), _ => Species.Met(s => !s.accord && s.attitude <= -30) };
            void Declare(string n, string at)
            {
                if (!Name.IsMatch(n)) Err(at, $"il nome «{n}» non va: lettere minuscole, cifre e _, cominciando da una lettera");
                else if (Words.values.ContainsKey(n) || Words.functions.ContainsKey(n) || n is "e" or "o" or "non" or "arg" or "argf") Err(at, $"il nome «{n}» è già preso dal vocabolario: sceglierne un altro"); else names.Add(n);
            }
            void Remembered(JsonElement e)
            {
                if (e.ValueKind == JsonValueKind.Array) foreach (var x in e.EnumerateArray()) Remembered(x);
                else if (e.ValueKind == JsonValueKind.Object) foreach (var p in e.EnumerateObject())
                    if (p.Name == "in_memoria" || (Effects.TryGetValue(p.Name, out var f) && f.kind == 'm')) { if (p.Value.ValueKind == JsonValueKind.String && !names.Contains(p.Value.GetString())) Declare(p.Value.GetString(), $"effetto «{p.Name}»"); } else Remembered(p.Value);
            }
            Func<Ctx, string> Variable(JsonElement e, string at)
            {
                if (e.ValueKind != JsonValueKind.Array) return Text(e, at); var l = e.EnumerateArray().Select(x => Text(x, at)).ToArray(); if (l.Length == 0) { Err(at, "l'elenco è vuoto"); return _ => ""; }
                return c => l[rng.Next(l.Length)](c);
            }

            (Func<Ctx, bool>, Func<Ctx, Choice>) OneChoice(JsonElement e, string at)
            {
                Keys(e, at, "testo", "richiede", "costo", "addebito", "tono", "se", "non_disponibile", "esiti"); Func<Ctx, string> label = _ => "", no = null; Func<Ctx, double> cost = null;
                if (e.TryGetProperty("testo", out var t)) label = Text(t, at); else Err(at, "manca «testo»"); if (e.TryGetProperty("costo", out var k)) cost = Number(k, at + ", costo"); if (e.TryGetProperty("non_disponibile", out var nd)) no = Text(nd, at);
                string req = Str(e, "richiede", at, ""), tone = Str(e, "tono", at, "", new[] { "", "onore", "infamia" }); var show = e.TryGetProperty("se", out var q) ? Condition(q, at) : _ => true; bool pay = Bool(e, "addebito", at, true); var known = new[] { "scienza", "armi", "ingegneria", "pilota", "alleati", "onore", "infamia" };
                if (req.Length > 0) foreach (var r in req.Split('+')) if (Array.IndexOf(known, r) < 0) Err(at, $"«richiede» non conosce «{r}»{Formula.Hint(r, known)}. Valgono: {string.Join(", ", known)}, anche uniti con il +"); if (e.TryGetProperty("addebito", out _) && cost == null) Err(at, "«addebito» ha senso solo con «costo»");
                var outs = new List<(double w, Func<Ctx, string> run)>(); int n = 0; foreach (var x in List(e, "esiti", at, no == null)) { n++; string where = $"{at}, esito {n}"; if (x.ValueKind != JsonValueKind.Object) Err(where, "si scrive fra graffe"); else outs.Add(Outcome(x, where)); } if (n == 0 && e.TryGetProperty("esiti", out _)) Err(at, "«esiti» è vuoto: ne serve almeno uno");
                return (show, c =>
                {
                    int price = cost == null ? 0 : Math.Max(0, Formula.Int(cost(c)));
                    return new Choice { label = label(c), tone = tone, cost = price, req = no != null ? "nulla" : req.Length > 0 ? req : cost != null ? "crediti" : "", hint = no?.Invoke(c) ?? "", outs = outs.Select(o => new Out { w = o.w, run = x => { if (pay && price > 0) Cr(x, -price); return o.run(x); } }).ToArray() };
                });
            }
            (double, Func<Ctx, string>) Outcome(JsonElement e, string at)
            {
                Keys(e, at, "peso", "effetti", "testo"); double w = 1; if (e.TryGetProperty("peso", out var p)) { if (p.ValueKind != JsonValueKind.Number) Err(at, "«peso» vuole un numero"); else if ((w = p.GetDouble()) <= 0) Err(at, "«peso» deve essere più di zero"); }
                var run = Many(List(e, "effetti", at, false), at); Func<Ctx, string> text = _ => ""; if (e.TryGetProperty("testo", out var t)) text = Text(t, at); else Err(at, "manca «testo»: che cosa si racconta dopo la scelta");
                return (w, c => { run(c); return text(c); });
            }
            // Un effetto che non riesce si salta, con una riga nel registro: gli altri e il racconto restano.
            Action<Ctx> Many(List<JsonElement> l, string at)
            {
                var all = l.Select((x, i) => (at: $"{at}, effetto {i + 1}", x)).Select(x => (x.at, run: One(x.x, x.at))).ToArray(); string who = id;
                return c => { foreach (var (where, run) in all) try { run(c); } catch (Exception e) { Plugin.L.LogWarning($"Incontro «{who}», {where}: {e.Message}"); } };
            }
            Action<Ctx> One(JsonElement e, string at)
            {
                Action<Ctx> none = _ => { }; if (e.ValueKind != JsonValueKind.Object) { Err(at, $"un effetto si scrive fra graffe, non come {Type(e)}"); return none; }
                Func<Ctx, bool> yes = e.TryGetProperty("se", out var q) ? Condition(q, at) : null;
                if (e.TryGetProperty("effetti", out _)) { Keys(e, at, "se", "effetti", "altrimenti"); if (yes == null) { Err(at, "un gruppo di effetti vuole un «se»"); return none; } var (a, b) = (Many(List(e, "effetti", at, true), at), Many(List(e, "altrimenti", at, false), at + ", altrimenti")); return c => { if (yes(c)) a(c); else b(c); }; }
                var keys = e.EnumerateObject().Select(p => p.Name).Where(k => k != "se" && !k.StartsWith("_")).ToList(); var mine = keys.Where(Effects.ContainsKey).ToList();
                if (mine.Count == 0) { Err(at, keys.Count == 0 ? "è vuoto" : $"l'effetto «{keys[0]}» non esiste{Formula.Hint(keys[0], Effects.Keys)}"); return none; }
                bool Fits(string k) => keys.All(x => x == k || Effects[k].extra.Any(y => y.name == x)); string name = mine.FirstOrDefault(Fits) ?? mine[0]; var ef = Effects[name]; int before = errors.Count;
                if (mine.Count > 1 && !Fits(name)) { Err(at, $"qui ci sono più effetti insieme ({string.Join(", ", mine)}): ognuno vuole le sue graffe"); return none; }
                Keys(e, $"{at} ({name})", ef.extra.Select(x => x.name).Append(name).Append("se").ToArray()); foreach (var x in ef.extra.Where(x => x.must && !keys.Contains(x.name))) Err($"{at} ({name})", $"manca «{x.name}»");
                if (ef.kind == 'v' && e.GetProperty(name).ValueKind != JsonValueKind.True) Err($"{at} ({name})", "si scrive true; per non averlo si toglie");
                if (errors.Count > before) return none;
                var run = ef.make(new Args(this, e, name, $"{at} ({name})")); return yes == null ? run : c => { if (yes(c)) run(c); };
            }
        }

        // I valori di un effetto, chiesti dal vocabolario con il tipo che serve. Senza nome si intende il valore principale.
        sealed class Args
        {
            readonly Reading r; readonly JsonElement e; readonly string main, at;
            public Args(Reading r, JsonElement e, string main, string at) { this.r = r; this.e = e; this.main = main; this.at = at; }
            string At(string key) => key == null ? at : $"{at}, {key}";
            public bool Has(string key) => e.TryGetProperty(key, out _);
            public Func<Ctx, double> Real(string key = null) => r.Number(e.GetProperty(key ?? main), At(key));
            public Func<Ctx, int> Num(string key = null, int or = 0) { if (key != null && !Has(key)) return _ => or; var f = Real(key); return c => Formula.Int(f(c)); }
            public Func<Ctx, string> Text(string key = null) => key != null && !Has(key) ? null : r.Text(e.GetProperty(key ?? main), At(key));
            public bool Yes(string key) { if (!Has(key)) return false; var x = e.GetProperty(key); if (x.ValueKind is JsonValueKind.True or JsonValueKind.False) return x.GetBoolean(); r.Err(At(key), "vuole true o false"); return false; }
            public string Raw(string key = null) { var x = e.GetProperty(key ?? main); if (x.ValueKind == JsonValueKind.String && x.GetString().Length > 0) return x.GetString(); r.Err(At(key), "vuole un testo"); return ""; }
            public string Word(string key, string[] allowed, string or) { if (key != null && !Has(key)) return or; string s = Raw(key); if (s.Length > 0 && Array.IndexOf(allowed, s) < 0) r.Err(At(key), $"non conosce «{s}»{Formula.Hint(s, allowed)}. Valgono: {string.Join(", ", allowed)}"); return s; }
            public string Name(string key = null) => key != null && !Has(key) ? null : Raw(key); // il nome è già stato dichiarato e controllato
            public string Encounter() { string s = Raw(); r.leads.Add(s); return s; }
            public (int, int) Range(int min, int max, string key = null)
            {
                var x = e.GetProperty(key ?? main); var l = x.ValueKind == JsonValueKind.Array ? x.EnumerateArray().ToList() : null;
                if (l == null || l.Count != 2 || !l.All(y => y.ValueKind == JsonValueKind.Number && y.TryGetInt32(out _))) { r.Err(At(key), "vuole due numeri interi: [da, a]"); return (min, min); }
                int a = l[0].GetInt32(), b = l[1].GetInt32(); if (a > b || a < min || b > max) r.Err(At(key), $"l'intervallo [{a}, {b}] non va: da {min} a {max}, prima il più piccolo"); return (a, b);
            }
        }
    }
}
