// Collaudo fuori dal gioco delle parti che custodiscono i dati: cronaca della galassia, carriera, battaglie, stazioni.
// Carica la DLL vera del mod e, dove serve, avvia un relay usa e getta su porte sue. Si lancia con mod/test/prova.sh.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Runtime.Loader;
using System.Text.Json;
using System.Threading;

// Una copia del mod con il suo stato statico: ognuna fa da macchina a sé.
sealed class Macchina
{
    const BindingFlags F = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    readonly Assembly mod;
    public Macchina(string dll, string gioco)
    {
        var ctx = new AssemblyLoadContext("macchina");
        ctx.Resolving += (c, n) => new[] { "core", "interop" }.Select(d => Path.Combine(gioco, "BepInEx", d, n.Name + ".dll")).Where(File.Exists).Select(c.LoadFromAssemblyPath).FirstOrDefault();
        mod = ctx.LoadFromAssemblyPath(dll);
        var log = ctx.LoadFromAssemblyPath(Path.Combine(gioco, "BepInEx/core/BepInEx.Core.dll")).GetType("BepInEx.Logging.ManualLogSource");
        Set("Plugin", "L", Activator.CreateInstance(log, F, null, new object[] { "prova" }, null));
    }
    public Type T(string n) => mod.GetType("Melchior." + n, true);
    public object Get(string t, string f) => T(t).GetField(f, F).GetValue(null);
    public void Set(string t, string f, object v) => T(t).GetField(f, F).SetValue(null, v);
    public object Call(string t, string m, params object[] a)
    {
        var mi = T(t).GetMethods(F).First(x => x.Name == m && x.GetParameters().Length == a.Length);
        try { return mi.Invoke(null, a); } catch (TargetInvocationException e) { throw new Exception(t + "." + m + ": " + e.InnerException, e.InnerException); }
    }
    public static object Campo(object o, string f) => o.GetType().GetField(f, F).GetValue(o);
    public static void Scrivi(object o, string f, object v) => o.GetType().GetField(f, F).SetValue(o, v);
}

static class Prova
{
    static int errori;
    static void Verifica(string cosa, bool ok, object visto = null) { Console.WriteLine($"  {(ok ? "ok    " : "ERRORE")} {cosa}{(ok || visto == null ? "" : $"  (visto: {visto})")}"); if (!ok) errori++; }

    static string dll, gioco, server, tmp, incontri, impronte;
    static int Main(string[] a)
    {
        (dll, gioco, server, tmp, incontri, impronte) = (a[0], a[1], a[2], a[3], a[4], a[5]);
        foreach (var (nome, prova) in new (string, Action)[] { ("Cronaca della galassia", Cronaca), ("Carriera e obiettivi", Carriera), ("Regole minori", Minori), ("Stazioni fra tre macchine", Stazioni), ("Economia, abbordaggi e incontri", Regole), ("Incontri nei file", Incontri), ("Pezzi rari e versioni", Rarita), ("Sistemi e passaggio fra partite", Sistemi) })
        {
            Console.WriteLine(nome);
            try { prova(); } catch (Exception e) { errori++; Console.WriteLine("  ERRORE " + e); }
        }
        Console.WriteLine(errori == 0 ? "PROVE SUPERATE" : $"PROVE FALLITE: {errori}");
        return errori == 0 ? 0 : 1;
    }

    // ---------------------------------------------------------------- cronaca
    const int Admin = 24580; static readonly HttpClient http = new(); static string Url(int seed) => $"http://127.0.0.1:{Admin}/api/saga?seed={seed}";
    static Process Relay()
    {
        string cfg = Path.Combine(tmp, "relay.json");
        File.WriteAllText(cfg, JsonSerializer.Serialize(new { bind = "127.0.0.1", masterPort = 24530, gamePort = 24531, adminPort = Admin, dataDir = Path.Combine(tmp, "dati") }));
        var p = Process.Start(new ProcessStartInfo("node") { ArgumentList = { server, cfg }, RedirectStandardOutput = true }); p.OutputDataReceived += (_, _) => { }; p.BeginOutputReadLine();
        for (int i = 0; i < 100; i++) { try { http.GetStringAsync($"http://127.0.0.1:{Admin}/api/health").Wait(); return p; } catch { Thread.Sleep(50); } }
        throw new Exception("il relay di prova non parte");
    }
    static void Spegni(Process p) { Process.Start("kill", $"-TERM {p.Id}").WaitForExit(); p.WaitForExit(); } // arresto pulito: salva i dati
    static JsonElement Leggi(int seed) => JsonDocument.Parse(http.GetStringAsync(Url(seed)).Result).RootElement;
    static void Semina(int seed, string stato) => http.PostAsync(Url(seed), new StringContent(stato)).Result.EnsureSuccessStatusCode();
    static bool Attendi(Macchina m, Func<bool> quando, int ms = 8000) { var t = Stopwatch.StartNew(); while (t.ElapsedMilliseconds < ms) { m.Call("Saga", "Pump"); if (quando()) return true; Thread.Sleep(20); } return false; }
    static bool Letta(Macchina m) => (bool)m.Get("Saga", "loaded");
    static object Stato(Macchina m) => m.Get("Saga", "st");
    static Macchina Host() { var m = new Macchina(dll, gioco); m.Set("Plugin", "relayAddress", "127.0.0.1"); Macchina.Scrivi(m.Get("Service", "Cfg"), "AdminPort", Admin); return m; }

    static void Cronaca()
    {
        const string piena = "{\"onore\":57,\"jumps\":41,\"bases\":[{\"name\":\"Alfa\",\"spawned\":true,\"raidUntil\":50},{}],\"log\":[{\"t\":1,\"text\":\"a\"}]," +
            "\"campaign\":{\"f\":1,\"act\":1,\"sector\":9,\"deadline\":60,\"spawned\":true},\"threat\":{\"name\":\"x\",\"stage\":4,\"heart\":3,\"spawned\":true}," +
            "\"crisis\":{\"kind\":\"epidemia\",\"spawned\":true},\"home\":{\"sector\":5,\"spawned\":true},\"hunt\":{\"ship\":\"y\",\"accepted\":true,\"spawned\":true,\"shipId\":12}}";
        var relay = Relay(); Process altro = null;
        try
        {
            Semina(777, piena); Spegni(relay);
            var m = Host(); m.Call("Saga", "Open", 777);
            Verifica("relay spento: la cronaca non risulta letta", !Attendi(m, () => Letta(m), 3500));
            m.Call("Saga", "MarkDirty"); m.Call("Saga", "Pump");
            altro = Relay();
            Verifica("relay tornato: si legge da sola", Attendi(m, () => Letta(m), 12000));
            Verifica("la galassia è quella di prima", (int)Macchina.Campo(Stato(m), "onore") == 57 && (int)Macchina.Campo(Stato(m), "jumps") == 41, Macchina.Campo(Stato(m), "onore"));
            foreach (var f in new[] { "campaign", "threat", "crisis", "home", "hunt" }) Verifica($"battaglia da ripetere: {f}", !(bool)Macchina.Campo(Macchina.Campo(Stato(m), f), "spawned"));
            Verifica("battaglia da ripetere: bases", ((IEnumerable)Macchina.Campo(Stato(m), "bases")).Cast<object>().All(b => !(bool)Macchina.Campo(b, "spawned")));

            Macchina.Scrivi(Stato(m), "onore", 60); m.Call("Saga", "MarkDirty");
            Verifica("il salvataggio arriva", Attendi(m, () => Leggi(777).GetProperty("onore").GetInt32() == 60)); // le basi restano due
            Verifica("e non perde il resto", Leggi(777).GetProperty("bases").GetArrayLength() == 2 && Leggi(777).GetProperty("jumps").GetInt32() == 41);

            // un'altra macchina continua la stessa galassia: la prima non deve riportarla indietro
            var n = Host(); n.Call("Saga", "Open", 777); Attendi(n, () => Letta(n));
            Macchina.Scrivi(Stato(n), "onore", 70); n.Call("Saga", "MarkDirty"); Attendi(n, () => Leggi(777).GetProperty("onore").GetInt32() == 70);
            Macchina.Scrivi(Stato(m), "onore", 61); m.Call("Saga", "MarkDirty");
            Verifica("sessione superata: rilegge invece di sovrascrivere", Attendi(m, () => Letta(m) && (int)Macchina.Campo(Stato(m), "onore") == 70) && Leggi(777).GetProperty("onore").GetInt32() == 70);

            // uscita dalla partita: si salva subito, senza aspettare
            Macchina.Scrivi(Stato(m), "onore", 80); m.Call("Saga", "MarkDirty"); m.Call("Saga", "Close");
            Thread.Sleep(700); Verifica("all'uscita si salva l'ultima modifica", Leggi(777).GetProperty("onore").GetInt32() == 80 && !Letta(m));
            m.Call("Saga", "Open", 777); Verifica("al rientro si riparte da lì", Attendi(m, () => Letta(m)) && (int)Macchina.Campo(Stato(m), "onore") == 80);

            m.Call("Saga", "Open", 778); Verifica("galassia nuova: parte vuota e si salva", Attendi(m, () => Letta(m)) && (int)Macchina.Campo(Stato(m), "jumps") == 0);
            m.Call("Saga", "MarkDirty"); Verifica("galassia nuova sul relay", Attendi(m, () => Leggi(778).TryGetProperty("onore", out _)));

            // una galassia troncata nel relay: si riprende dalla copia giornaliera, non da zero
            Spegni(altro); altro = Relay(); Spegni(altro);
            string f0 = Path.Combine(tmp, "dati", "galassie", "777.json"); File.WriteAllText(f0, File.ReadAllText(f0)[..200]);
            altro = Relay(); Verifica("galassia troncata: ripresa dalla copia giornaliera, le altre intatte", Leggi(777).TryGetProperty("jumps", out var j) && j.GetInt32() == 41 && Leggi(778).TryGetProperty("onore", out _));
            Verifica("e il file rovinato resta da parte", Directory.GetFiles(Path.Combine(tmp, "dati", "galassie"), "777.json.illeggibile-*").Length == 1);
        }
        finally { if (altro is { HasExited: false }) altro.Kill(); if (!relay.HasExited) relay.Kill(); }
    }

    // ---------------------------------------------------------------- carriera
    static void Carriera()
    {
        string dir = Path.Combine(tmp, "config"), plug = Path.Combine(tmp, "plugin"); Directory.CreateDirectory(dir); Directory.CreateDirectory(Path.Combine(plug, "achievements"));
        string rk = Path.Combine(dir, "melchior.ranking.json"), sv = Path.Combine(dir, "melchior.service.json"), ac = Path.Combine(dir, "melchior.achievements.progress.json");
        File.WriteAllText(sv, "{\"Id\":\"abc\",\"Name\":\"Prova\",\"Stats\":{\"salti\":120,\"nemici\":45}}"); File.WriteAllText(ac, "{\"MEL_X\":{\"Done\":true}}");
        object Me(Macchina x) => x.Get("Service", "Me"); int N(Macchina x) => ((IDictionary)Macchina.Campo(Me(x), "Stats")).Count;
        Macchina Avvia() { var x = new Macchina(dll, gioco); x.Call("Service", "Load", dir); x.Call("Achievements", "Load", plug, dir); return x; }

        var m = Avvia(); Verifica("carriera letta", (string)Macchina.Campo(Me(m), "Id") == "abc" && N(m) == 2);
        string buona = File.ReadAllText(rk), rotta = buona.Remove(buona.IndexOf(','), 1); File.WriteAllText(rk, rotta);
        m = Avvia(); Verifica("configurazione con una virgola in meno: carriera intatta", (string)Macchina.Campo(Me(m), "Id") == "abc" && N(m) == 2);
        m.Call("Service", "Save"); Verifica("e intatta anche dopo il salvataggio", File.ReadAllText(sv).Contains("\"salti\": 120"));
        Verifica("la configurazione da correggere non viene toccata", File.ReadAllText(rk) == rotta); File.WriteAllText(rk, buona);
        Verifica("obiettivi intatti senza il file delle definizioni", ((IDictionary)m.Get("Achievements", "State")).Contains("MEL_X"));

        File.WriteAllText(sv, "{\"Id\":\"abc\",\"Sta"); File.WriteAllText(ac, "");
        m = Avvia(); Verifica("carriera troncata: ripresa dalla copia", (string)Macchina.Campo(Me(m), "Id") == "abc" && N(m) == 2);
        Verifica("obiettivi troncati: ripresi dalla copia", ((IDictionary)m.Get("Achievements", "State")).Contains("MEL_X"));
        Verifica("i file rovinati restano da parte", Directory.GetFiles(dir, "*.illeggibile-*").Length == 2);
        m.Call("Service", "Save"); Verifica("il salvataggio torna sano", File.ReadAllText(sv).Contains("\"salti\": 120") && !File.Exists(sv + ".tmp"));
    }

    // ---------------------------------------------------------------- stazioni
    static void Stazioni()
    {
        var h = new Macchina(dll, gioco); var a = new Macchina(dll, gioco); var b = new Macchina(dll, gioco); const int nave = 7;
        a.Set("Stations", "myActor", 2); b.Set("Stations", "myActor", 3);
        float G(Macchina m, string id) => (float)m.Call("Stations", "Get", nave, id);
        void Tocca(Macchina m, string id, float v) => m.Call("Stations", "SetQuiet", nave, id, v);
        string Modifica(Macchina m, params string[] ids) => (string)m.Call("Stations", "EncodeEdit", nave, ids);
        string Istantanea() => (string)h.Call("Stations", "Encode", nave);
        void Ricevi(Macchina m, string msg) => m.Call("Stations", "ApplyState", msg);

        Tocca(h, "core_stress", 40); Tocca(h, "dmx_weapons", 20); Ricevi(a, Istantanea()); Ricevi(b, Istantanea());
        Verifica("lo stato dell'host arriva a tutti", G(a, "core_stress") == 40 && G(b, "dmx_weapons") == 20);

        // due regolazioni nello stesso istante, mentre l'host va avanti con la simulazione
        Tocca(h, "core_stress", 55); Tocca(h, "dmx_weapons", 35); string vecchia = Istantanea();
        Tocca(a, "eng_overdrive", 70); string da = Modifica(a, "eng_overdrive"); Tocca(b, "sci_gain", 100); string db = Modifica(b, "sci_gain");
        Verifica("si manda solo il comando toccato", !da.Contains("core_stress") && !da.Contains("dmx_"), da);
        Ricevi(a, vecchia); Verifica("uno stato partito prima non annulla la modifica", G(a, "eng_overdrive") == 70 && G(a, "core_stress") == 55);
        h.Call("Stations", "ApplyEdit", da, 2, true); b.Call("Stations", "ApplyEdit", da, 2, false); h.Call("Stations", "ApplyEdit", db, 3, true); a.Call("Stations", "ApplyEdit", db, 3, false);
        Verifica("sull'host restano entrambe", G(h, "eng_overdrive") == 70 && G(h, "sci_gain") == 100);
        Verifica("e i valori dell'host non tornano indietro", G(h, "core_stress") == 55 && G(h, "dmx_weapons") == 35);
        Ricevi(a, Istantanea()); Ricevi(b, Istantanea());
        Verifica("tutti d'accordo", new[] { a, b }.All(m => G(m, "eng_overdrive") == 70 && G(m, "sci_gain") == 100 && G(m, "core_stress") == 55));

        Tocca(h, "eng_overdrive", 0); Ricevi(a, Istantanea()); Verifica("dopo la conferma vale l'host (arresto del nucleo)", G(a, "eng_overdrive") == 0);
        Tocca(a, "sci_gain", 0); string zero = Modifica(a, "sci_gain"); h.Call("Stations", "ApplyEdit", zero, 2, true); Verifica("anche lo zero viaggia", G(h, "sci_gain") == 0 && zero.Contains("sci_gain=0"), zero);
        h.Call("Stations", "ApplyEdit", $"set|{nave}|9|core_stress=NaN;dmx_weapons=Infinity;", 2, true); Verifica("valori non numerici scartati", G(h, "core_stress") == 55 && G(h, "dmx_weapons") == 35);
    }

    // ---------------------------------------------------------------- regole di gioco
    static void Regole()
    {
        var m = new Macchina(dll, gioco); var n = new Macchina(dll, gioco);
        Verifica("codice delle scritte uguale su ogni macchina", (int)m.Call("Stable", "Hash", "medicinali") == (int)n.Call("Stable", "Hash", "medicinali") && (int)m.Call("Stable", "Hash", "a") == 0x640C292C, m.Call("Stable", "Hash", "a"));

        // comprare e rivendere nello stesso porto, a ogni prezzo, scorta e bonus
        int P(double b, int sat) => (int)m.Call("Market", "AtSat", b, Math.Clamp(sat, -12, 15)); string perdita = null;
        foreach (double b in new[] { 5.0, 7, 18, 40, 133, 610, 2400 }) foreach (double bonus in new[] { 0.8, 1.0, 1.3, 2.5 }) for (int s0 = -12; s0 <= 15; s0++) foreach (int q in new[] { 1, 5, 20 })
        {
            int speso = 0, preso = 0, s = s0;
            for (int i = 0; i < q; i++) { speso += (int)m.Call("Market", "Ask", P(b, s)); s = Math.Min(15, s + 1); }
            for (int i = 0; i < q; i++) { preso += (int)m.Call("Market", "Bid", P(b, s - 1), bonus); s = Math.Max(-12, s - 1); }
            if (preso > speso) perdita ??= $"base {b}, scorta {s0}, quantità {q}, bonus {bonus}: speso {speso}, preso {preso}";
        }
        Verifica("comprare e rivendere nello stesso porto non rende mai", perdita == null, perdita);

        bool Dentro(int persona, int nave) => (bool)m.Call("Boarding", "IsIn", persona, nave);
        const int nostra = unchecked((int)0x80000001);
        Verifica("interni: la nostra nave non si confonde con la prima incontrata", Dentro(nostra, nostra) && Dentro(1, 1) && !Dentro(1, nostra) && !Dentro(nostra, 1));
        Verifica("interni: una nave senza interno non ha nessuno a bordo", !Dentro(0, 0) && !Dentro(nostra, 0));
        bool Cade(float aria, float vel, bool terra) => (bool)m.Call("SafetyNet", "Falling", aria, vel, terra);
        Verifica("rete: salto, gradino e jetpack non sono cadute", !Cade(0.3f, -5f, false) && !Cade(2f, 1f, false) && !Cade(2f, -5f, true));
        Verifica("rete: nel vuoto e in discesa è una caduta", Cade(0.6f, -5f, false));
        bool Ultimo(bool noto, bool stesso, float da) => (bool)m.Call("SafetyNet", "UseLastSafe", noto, stesso, da);
        Verifica("rete: ultimo punto sicuro solo nella stessa nave e se non si è appena ricaduti", Ultimo(true, true, 100f) && !Ultimo(true, true, 3f) && !Ultimo(true, false, 100f) && !Ultimo(false, true, 100f));
        bool Presa(int[] a, params int[] r) => (bool)m.Call("Boarding", "OnlyRaiders", a, new List<int>(r));
        Verifica("nave presa solo se a bordo restano i soli assalitori", Presa(new[] { 9, 9 }, 9) && !Presa(new[] { 9, 1 }, 9) && !Presa(new[] { 9, 5 }, 9) && !Presa(new int[0], 9));
        bool Vinta(int k, int need, float t) => (bool)m.Call("Boarding", "Won", k, need, t);
        Verifica("cattura: equipaggio abbattuto, o nave vuota tenuta mezzo minuto", Vinta(3, 3, 0) && !Vinta(2, 3, 999) && !Vinta(0, 0, 10) && Vinta(0, 0, 30));

        int D(int? auto, params (bool, bool, bool, bool)[] c) => (int)m.Call("Encounters", "Default", c, auto); var libera = (false, false, false, true); var chiusa = (true, false, false, false); var costosa = (false, true, false, true); var cattiva = (false, false, true, true);
        Verifica("senza risposta: mai crediti, cattive azioni o scelte non ammesse", D(null, libera, costosa, cattiva, chiusa) == 0, D(null, libera, costosa, cattiva, chiusa));
        Verifica("nessuna scelta possibile: l'incontro si chiude", D(null, costosa, cattiva, chiusa) == -1); Verifica("l'incontro può indicare la sua", D(1, libera, libera, libera) == 1 && D(-1, libera) == -1);

        bool Puo(string r, int c) => (bool)m.Call("Stations", "Allowed", r, c);
        Verifica("richieste: la propria stazione o il capitano", Puo("mercato", 1) && Puo("mercato", 0) && !Puo("mercato", 3) && !Puo("incontro", 2) && !Puo("bacheca", -1) && Puo("talenti", 4));

        // scafo: i punti veri stanno nel componente, il totale delle statistiche il gioco lo riscrive (HullPoints.cs)
        int Punti(float ora, float voluti) => (int)m.Call("HullPoints", "Amount", ora, voluti);
        Verifica("scafo: un danno non distrugge mai la nave", Punti(1760, -88) == -88 && Punti(50, -88) == -49 && Punti(1, -88) == 0 && Punti(0.4f, -88) == 0);
        Verifica("scafo: punti interi, e mai zero se qualcosa cambia", Punti(1000, 26.4f) == 26 && Punti(1000, 0.2f) == 1 && Punti(1000, -0.2f) == -1 && Punti(1000, 0) == 0 && Punti(1000, float.NaN) == 0);
        // scudi: stesso discorso (ShieldPoints.cs), e il messaggio che li porta agli altri giocatori
        float Scudi(float ora, float max, float voluti) => (float)m.Call("ShieldPoints", "Target", ora, max, voluti);
        Verifica("scudi: restano fra zero e il massimo", Scudi(550, 550, -55) == 495 && Scudi(30, 550, -55) == 0 && Scudi(500, 550, 550) == 550 && Scudi(500, 550, float.NaN) == 500);
        object[] Letto(string s) { var x = new object[] { s, 0, 0f, 0f }; return (bool)m.T("ShieldPoints").GetMethod("Decode", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, x) ? x : null; }
        var andata = Letto((string)m.Call("ShieldPoints", "Encode", 32, 494.56f, 3f));
        Verifica("scudi: il messaggio si rilegge uguale, e uno sbagliato si scarta", andata != null && (int)andata[1] == 32 && Math.Abs((float)andata[2] - 494.56f) < 0.01f && (float)andata[3] == 3f && Letto("scudi|32|-5|0") == null && Letto("scudi|32|NaN|0") == null && Letto("scudi|32|5") == null && Letto("scudi|x|5|0") == null);
        var scrive = Directory.GetFiles(Path.Combine(incontri, "../Melchior.Core"), "*.cs").Where(f => Path.GetFileName(f) is not ("HullPoints.cs" or "ShieldPoints.cs")).SelectMany(f => File.ReadLines(f).Where(r => System.Text.RegularExpressions.Regex.IsMatch(r, @"(Hull|Shields)Current\s*([-+*/]?=)[^=]") && !r.Contains("HullPoints")).Select(r => Path.GetFileName(f) + ": " + r.Trim())).ToList();
        Verifica("scafo e scudi: nessuno scrive più nel totale, che non ha effetto", scrive.Count == 0, string.Join(" | ", scrive));

        // ricariche condivise
        const int nave = 7; m.Call("Stations", "SetQuiet", nave, "cd_vent", 3f); n.Call("Stations", "ApplyState", (string)m.Call("Stations", "Encode", nave));
        Verifica("una ricarica vale per tutti gli schermi", (float)n.Call("Stations", "Cool", nave, "vent") == 3f);
        for (int i = 0; i < 3; i++) m.Call("Stations", "TickCooldowns"); Verifica("e finisce da sola", (float)m.Call("Stations", "Cool", nave, "vent") == 0f);
        m.Call("Stations", "ApplyEdit", $"set|{nave}|1|dmx_weapons=5000;cd_ping=-4;core_stress=1e30;", 2, true);
        Verifica("valori fuori limite riportati nei limiti", (float)m.Call("Stations", "Get", nave, "dmx_weapons") == 100f && (float)m.Call("Stations", "Get", nave, "core_stress") == 100f && (float)m.Call("Stations", "Get", nave, "cd_ping") == 0f);
    }

    // ---------------------------------------------------------------- regole minori
    static void Minori()
    {
        var m = new Macchina(dll, gioco); const int nave = 7;
        float M(string stat) { var d = (IReadOnlyDictionary<string, float>)m.Call("Stations", "Multipliers", nave); return d.TryGetValue(stat, out var v) ? v : 1f; }
        void Tocca(string id, float v) => m.Call("Stations", "SetQuiet", nave, id, v);

        // effetti delle regolazioni, conservati finché non cambia nulla
        Verifica("nave senza regolazioni: nessun effetto", ((IReadOnlyDictionary<string, float>)m.Call("Stations", "Multipliers", 99)).Count == 0);
        Tocca("dmx_weapons", 50); object primo = m.Call("Stations", "Multipliers", nave); float d50 = M("TurretDamageFactor");
        Verifica("lo stesso stato non si ricalcola", ReferenceEquals(primo, m.Call("Stations", "Multipliers", nave)) && d50 < 1f, d50);
        Tocca("dmx_weapons", 100); Verifica("una regolazione nuova vale subito", M("TurretDamageFactor") < d50); Tocca("dmx_weapons", 0); Verifica("e tolta torna normale", M("TurretDamageFactor") == 1f, M("TurretDamageFactor"));
        Tocca("dmx_weapons", 50); m.Call("Stations", "ApplyState", nave + "|dmx_shields=80;"); Verifica("anche quando lo stato arriva dall'host", M("TurretDamageFactor") == 1f && M("ShieldsMax") * M("ShieldsChargeRateMax") < 1f);

        // l'ordine di una persona resta: gli ufficiali automatici non lo cambiano
        bool Mano(string id) => (bool)m.Call("Stations", "ByHand", nave, id);
        m.Set("StationBots", "Acting", true); m.Call("Stations", "NoteHand", nave, "eps_warp"); Verifica("ordine a mano riconosciuto", Mano("eps_warp") && !Mano("eps_life")); m.Set("StationBots", "Acting", false);
        m.Call("Stations", "ApplyEdit", $"set|{nave}|3|wpx_aim=2;", 2, true); Verifica("anche se arriva da un altro giocatore", Mano("wpx_aim"));

        // comandi nuovi in un file di configurazione vecchio
        object cfg = Activator.CreateInstance(m.T("StationsConfig")); var tutti = (Array)Macchina.Campo(cfg, "Controls"); int n = tutti.Length;
        Array Taglia(int quanti) { var a = Array.CreateInstance(m.T("StationControl"), quanti); Array.Copy(tutti, a, quanti); return a; }
        var senza = Taglia(n - 1); Array.Copy(tutti, 4, senza, 3, n - 4); Macchina.Scrivi(cfg, "Controls", senza); int Conta() => ((Array)Macchina.Campo(cfg, "Controls")).Length;
        Verifica("i comandi aggiunti dopo entrano nel file vecchio", (bool)m.Call("Stations", "AddNewControls", cfg) && Conta() == n && ReferenceEquals(((Array)Macchina.Campo(cfg, "Controls")).GetValue(4), tutti.GetValue(4)) && !(bool)m.Call("Stations", "AddNewControls", cfg), Conta());
        Macchina.Scrivi(cfg, "Controls", Taglia(n - 1)); Verifica("uno tolto a mano non torna", !(bool)m.Call("Stations", "AddNewControls", cfg) && Conta() == n - 1, Conta());

        // assetti e nucleo bloccato
        object ass = Activator.CreateInstance(m.T("StationPreset")); ((IDictionary<string, float>)Macchina.Campo(ass, "Values"))["eng_overdrive"] = 80;
        object sovra = m.Call("Stations", "Find", "eng_overdrive");
        Verifica("un assetto non rimette il carico su un nucleo in arresto", (float)m.Call("Stations", "PresetValue", ass, sovra, true) == 0f && (float)m.Call("Stations", "PresetValue", ass, sovra, false) == 80f);

        // indice di allineamento: con lo stress che cambia avanza senza salti
        double fase = 0, salto = 0; for (int i = 0; i < 400; i++) { double dopo = (double)m.Call("Panels", "AlignStep", fase, 0.1, i % 2 == 0 ? 10f : 90f); double passo = dopo - fase; if (passo < 0) passo += 2; salto = Math.Max(salto, passo); fase = dopo; }
        Verifica("l'indice di allineamento non salta", salto < 0.11, salto);

        // contratti
        int Scade(int off, int ora, int dist, int marg) => (int)m.Call("Contracts", "Due", off, ora, dist, marg);
        Verifica("il tempo della consegna si conta dalla firma", Scade(12, 11, 5, 3) == 19 && Scade(30, 11, 5, 3) == 30 && Scade(12, 11, 99, 3) == 12);

        // guerra: conta quanto si è fatto
        (int rep, bool won) Quota(int p) => ((int, bool))m.Call("Crises", "WarShare", p);
        Verifica("un solo abbattimento non vince una guerra", Quota(0) == (0, false) && Quota(6) == (1, false) && Quota(40) == (10, true) && Quota(100) == (15, true), Quota(6));

        // il soprannome cambia, taglie e covi seguono il personaggio
        object st = Activator.CreateInstance(m.T("SagaState")), f = Activator.CreateInstance(m.T("Figure")), o = Activator.CreateInstance(m.T("ContractOffer")), altra = Activator.CreateInstance(m.T("ContractOffer")), covo = Activator.CreateInstance(m.T("Lair"));
        Macchina.Scrivi(f, "first", "Jax"); Macchina.Scrivi(f, "nick", "Lama"); Macchina.Scrivi(f, "last", "Vane"); const string prima = "Jax «Lama» Vane", ora = "Jax «Fenice» Vane";
        foreach (var x in new[] { o, altra }) { Macchina.Scrivi(x, "kind", "taglia"); Macchina.Scrivi(x, "title", "Taglia: " + prima); } Macchina.Scrivi(o, "target", prima); Macchina.Scrivi(altra, "target", "Mara «Gelo» Kell"); Macchina.Scrivi(covo, "owner", prima); Macchina.Scrivi(st, "captive", prima);
        ((IList)Macchina.Campo(st, "board")).Add(altra); Macchina.Scrivi(st, "contract", o); ((IList)Macchina.Campo(st, "lairs")).Add(covo);
        m.Call("Nemesis", "Rename", f, "Fenice", st);
        Verifica("taglie, covi e prigionieri seguono chi cambia soprannome", (string)Macchina.Campo(o, "target") == ora && ((string)Macchina.Campo(o, "title")).EndsWith(ora) && (string)Macchina.Campo(covo, "owner") == ora && (string)Macchina.Campo(st, "captive") == ora && (string)Macchina.Campo(altra, "target") == "Mara «Gelo» Kell");

        Verifica("una nave fuggita non è una nave abbattuta", (bool)m.Call("EnemyAI", "Down", true, false) && !(bool)m.Call("EnemyAI", "Down", true, true) && !(bool)m.Call("EnemyAI", "Down", false, false));
        Verifica("un ferito grave non va a combattere, salvo il caso disperato", (bool)m.Call("CrewMind", "TooHurt", 0.2f, 0.5f, 2) && !(bool)m.Call("CrewMind", "TooHurt", 0.4f, 0.5f, 2) && !(bool)m.Call("CrewMind", "TooHurt", 0.2f, 0.5f, 4));
        int Prime(int t, float d) => (int)m.Call("Traffic", "FirstWave", t, d);
        Verifica("le navi già sul posto seguono la densità scelta", Prime(9, 1f) == 6 && Prime(9, 0f) == 0 && Prime(9, 0.5f) == 2 && Prime(1, 1f) == 1 && Prime(9, 2f) == 12);
        (string, bool) Riga(string t, int i) => ((string, bool))m.Call("HudRows", "Parse", t, i);
        Verifica("oggetti in mano: nome, tasto e quello attivo", Riga("<color=#FFFFFF><size=18>Fucile 2</size></color>", 1) == ("2   Fucile", true) && Riga("Torcia 3", 1) == ("3   Torcia", false) && Riga("<b>Mani</b>", 4) == ("4   Mani", false), Riga("Torcia 3", 1));
    }

    // ---------------------------------------------------------------- rarità
    static void Rarita()
    {
        string d1 = Path.Combine(tmp, "r1"), d2 = Path.Combine(tmp, "r2"); Directory.CreateDirectory(d1); Directory.CreateDirectory(d2);
        var a = new Macchina(dll, gioco); a.Call("Rarity", "Load", d1);
        var nodo = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(Path.Combine(d1, "melchior.rarity.json")));
        foreach (var k in new[] { "Affixes", "Legendaries" }) { var l = nodo[k].AsArray().Select(x => x.ToJsonString()).Reverse().ToArray(); nodo[k] = new System.Text.Json.Nodes.JsonArray(l.Select(x => System.Text.Json.Nodes.JsonNode.Parse(x)).ToArray()); }
        File.WriteAllText(Path.Combine(d2, "melchior.rarity.json"), nodo.ToJsonString());
        var b = new Macchina(dll, gioco); b.Call("Rarity", "Load", d2);
        string Nomi(Macchina m, string k) => string.Join(";", ((IEnumerable)Macchina.Campo(m.Get("Rarity", "Cfg"), k)).Cast<object>().Select(x => Macchina.Campo(x, "Name")));
        Verifica("elenco dei leggendari e degli affissi nello stesso ordine, anche se il file è rimescolato", Nomi(a, "Legendaries") == Nomi(b, "Legendaries") && Nomi(a, "Affixes") == Nomi(b, "Affixes"));
        var c = new Macchina(dll, gioco); c.Call("Rarity", "Canonical", c.Get("Rarity", "Cfg")); Verifica("e l'ordine è quello di sempre", Nomi(c, "Legendaries") == Nomi(new Macchina(dll, gioco), "Legendaries") && Nomi(c, "Affixes") == Nomi(new Macchina(dll, gioco), "Affixes"));

        string cfg = (string)a.Call("Handshake", "get_Config"), v = (string)a.Get("Plugin", "Version");
        Verifica("stessa configurazione, stessa impronta", cfg == (string)b.Call("Handshake", "get_Config") && (string)a.Call("Handshake", "Compare", v, cfg) == "");
        Verifica("versione o configurazione diverse: lo si dice", ((string)a.Call("Handshake", "Compare", "0.1.0", cfg)).Contains("0.1.0") && ((string)a.Call("Handshake", "Compare", v, "0")).Contains("configurazione"));
    }

    // ---------------------------------------------------------------- incontri nei file JSON
    static void Incontri()
    {
        // prima e dopo: testi, pesi, requisiti, scelte ed effetti di ogni incontro, in dodici situazioni (mod/test/incontri)
        Dictionary<string, string> Leggi(string f) => File.ReadAllLines(f).Select(x => x.Split(' ')).ToDictionary(x => x[0], x => x[1]);
        var (prima, oggi) = (Leggi(impronte), Leggi(Path.Combine(tmp, "impronte.txt"))); var diversi = prima.Where(x => !oggi.TryGetValue(x.Key, out var y) || y != x.Value).Select(x => x.Key).ToList();
        Verifica($"i {prima.Count} incontri fanno le stesse cose dell'ultima registrazione", prima.Count == 114 && diversi.Count == 0, string.Join(", ", diversi));

        // il prezzo scritto sul pulsante è quello che si paga, qualunque sia l'esito (la situazione 5 non conta: in cassa ci sono solo 500 crediti)
        var prezzi = new Dictionary<string, int>(); var sbagliati = new SortedSet<string>(); string quale = "";
        var pulsante = new System.Text.RegularExpressions.Regex(@"^\[(\d+\.\d+)\] «.*» richiede \[.*?\] costo (\d+)"); var esito = new System.Text.RegularExpressions.Regex(@"^\[((\d+)\.\d+)\.(\d+)/\d+\] .* \|\| crediti (\d+);");
        foreach (var r in File.ReadLines(Path.Combine(tmp, "traccia.txt")))
        {
            if (r.StartsWith("# ")) { quale = r[2..]; prezzi.Clear(); continue; }
            if (pulsante.Match(r) is { Success: true } p1) { prezzi[p1.Groups[1].Value] = int.Parse(p1.Groups[2].Value); continue; }
            if (esito.Match(r) is { Success: true } e1 && e1.Groups[2].Value != "5" && prezzi[e1.Groups[1].Value] is > 0 and var chiesto && 20000 - int.Parse(e1.Groups[4].Value) != chiesto) sbagliati.Add($"{quale} {e1.Groups[1].Value.Split('.')[1]}.{e1.Groups[3].Value}");
        }
        sbagliati.ExceptWith(new[] { "ispezione_carico 1.1", "prestito 0.0", "prestito 1.0" }); // la multa dopo la mancia fallita; il prestito, che toglie i crediti in Lives.cs
        Verifica("incontri: si paga il prezzo scritto sul pulsante", sbagliati.Count == 0, string.Join(", ", sbagliati));

        string mia = Path.Combine(tmp, "miei"); List<string> Elenco(Macchina x, string f) => ((IEnumerable)Macchina.Campo(x.Get("Encounters", "Defs"), "_items") ?? Array.Empty<object>()).Cast<object>().Where(d => d != null).Select(d => (string)Macchina.Campo(d, f)).ToList();
        string[] Voci(Macchina x, string f) => ((IEnumerable<string>)x.T("Encounters").GetNestedType("Files", BindingFlags.NonPublic).GetField(f).GetValue(null)).ToArray();
        string Tutti(Macchina x) => string.Join("\n", Voci(x, "Errors").Concat(Voci(x, "Warnings")));
        var m = new Macchina(dll, gioco); void Carica(string serie = null) => m.Call("Encounters", "Load", serie ?? incontri, mia);
        void Scrivi(string nome, string testo) { Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(mia, nome))); File.WriteAllText(Path.Combine(mia, nome), testo); }
        void Vuota() { foreach (var f in Directory.GetFiles(mia, "*.json")) File.Delete(f); }

        string Impronta(Macchina x) { x.Set("Handshake", "config", null); return (string)x.Call("Handshake", "get_Config"); } string impronta = Impronta(m); Carica(); var serie = Elenco(m, "id"); int nel = Elenco(m, "file").Count(x => x == null);
        Verifica("quelli di serie si caricano tutti, senza errori né avvisi", serie.Count == 114 && nel == 37 && Tutti(m) == "", Tutti(m) + " " + serie.Count);
        Verifica("la cartella dei giocatori nasce con guida ed esempi, che non entrano in gioco", File.Exists(Path.Combine(mia, "GUIDA.md")) && Directory.GetFiles(Path.Combine(mia, "esempi")).Length == 4 && !serie.Any(x => x.StartsWith("esempio_")) && !File.Exists(Path.Combine(mia, "errori.txt")));

        // un solo file in più
        const string buono = "{ \"id\": \"mio\", \"titolo\": \"Prova\", \"testo\": \"Siamo a {settore}.\", \"scelte\": [{ \"testo\": \"Bene\", \"esiti\": [{ \"effetti\": [{ \"crediti\": \"100 * livello\" }], \"testo\": \"Fatto.\" }] }] }";
        Scrivi("mio.json", buono); Carica(); Verifica("un incontro aggiunto con un solo file viene caricato", Elenco(m, "id").Contains("mio") && Elenco(m, "id").Count == 115 && Voci(m, "Added").SequenceEqual(new[] { "mio" }) && Tutti(m) == "", Tutti(m));
        Verifica("e non cambia l'impronta della configurazione: gli incontri girano solo sull'host", Impronta(m) == impronta && Impronta(new Macchina(dll, gioco)) == impronta);
        Carica(); Verifica("ricaricare non raddoppia niente", Elenco(m, "id").Count == 115);

        // gli errori: si scarta solo quello sbagliato, e si dice perché
        void Sbaglia(string cosa, string testo, params string[] attesi)
        {
            Scrivi("rotto.json", testo); Carica(); string e = string.Join("\n", Voci(m, "Errors")), f = Path.Combine(mia, "errori.txt");
            Verifica("errore spiegato: " + cosa, attesi.All(e.Contains) && Elenco(m, "id").Contains("mio") && Elenco(m, "id").Count == 115 && File.Exists(f) && attesi.All(File.ReadAllText(f).Contains), e);
        }
        string Con(string da, string a) { string t = buono.Replace("\"mio\"", "\"rotto\""); if (!t.Contains(da)) throw new Exception("prova da rivedere: " + da); return t.Replace(da, a); }
        Sbaglia("una virgola in meno", "{\n  \"id\": \"rotto\"\n  \"titolo\": \"x\"\n}", "rotto.json, riga 3, colonna 3", "manca una virgola");
        Sbaglia("una voce che non esiste", Con("\"titolo\"", "\"titlo\""), "incontro «rotto»", "«titlo»", "forse «titolo»", "manca «titolo»");
        Sbaglia("un effetto che non esiste", Con("\"crediti\"", "\"credito\""), "scelta 1, esito 1, effetto 1: l'effetto «credito» non esiste (forse «crediti»)");
        Sbaglia("una formula sbagliata", Con("100 * livello", "100 * livelo"), "carattere 7", "«livelo»", "forse «livello»");
        Sbaglia("un testo dove serve un numero", Con("100 * livello", "settore"), "non dà un numero");
        Sbaglia("un segnaposto che non esiste", Con("{settore}", "{setore}"), "testo", "«setore»", "forse «settore»");
        Sbaglia("un id già usato nel codice", Con("\"rotto\"", "\"banca\""), "«banca»", "resta nel codice");
        Sbaglia("due incontri con lo stesso id", buono, "c'è già in mio.json");
        Sbaglia("una scelta senza esiti", Con("\"esiti\"", "\"_esiti\""), "manca «esiti»");
        Scrivi("rotto.json", $"[{Con("\"titolo\"", "\"titlo\"")}, {buono.Replace("\"mio\"", "\"sano\"")}]"); Carica(); Verifica("in un elenco si scarta solo l'incontro sbagliato", Elenco(m, "id").Contains("sano") && !Elenco(m, "id").Contains("rotto") && Tutti(m).Contains("incontro «rotto»"), Tutti(m));

        // sostituire e togliere quelli di serie
        Vuota(); Scrivi("miei/torneo.json", buono.Replace("\"mio\"", "\"torneo\"")); Carica(); Verifica("un file con lo stesso id sostituisce quello di serie", Elenco(m, "id").Count == 114 && Elenco(m, "file").Contains("miei/torneo.json") && Voci(m, "Replaced").SequenceEqual(new[] { "torneo" }) && !File.Exists(Path.Combine(mia, "errori.txt")), Tutti(m));
        Scrivi("miei/torneo.json", buono.Replace("\"mio\"", "\"torneo\"").Replace("crediti", "credito")); Carica(); Verifica("ma se è sbagliato resta quello di serie", Elenco(m, "file").Contains("bordo/torneo.json") && Voci(m, "Errors").Length == 1);
        Scrivi("miei/torneo.json", "{ \"id\": \"torneo\", \"disattivato\": true }"); Carica(); Verifica("e si può togliere", !Elenco(m, "id").Contains("torneo") && Elenco(m, "id").Count == 113 && Tutti(m) == "", Tutti(m));
        Scrivi("miei/torneo.json", "{ \"id\": \"seguito_profughi\", \"disattivato\": true }"); Carica(); Verifica("se altri lo chiamano lo si segnala", Voci(m, "Errors").Length == 0 && Voci(m, "Warnings").Any(x => x.Contains("«profughi»") && x.Contains("«seguito_profughi»")), Tutti(m));
        File.Delete(Path.Combine(mia, "miei/torneo.json"));

        // esempi e guida
        foreach (var f in Directory.GetFiles(Path.Combine(incontri, "esempi"))) File.Copy(f, Path.Combine(mia, Path.GetFileName(f))); Carica();
        Verifica("gli esempi, copiati, funzionano", Tutti(m) == "" && Voci(m, "Added").OrderBy(x => x).SequenceEqual(new[] { "esempio_boa", "esempio_dadi", "esempio_medico_1", "esempio_medico_2" }) && Voci(m, "Off").SequenceEqual(new[] { "torneo" }), Tutti(m)); Vuota();
        string guida = File.ReadAllText(Path.Combine(incontri, "GUIDA.md")); var parole = m.Get("Encounters", "Words"); IEnumerable<string> Chiavi(object d) => ((IDictionary)d).Keys.Cast<string>();
        var mute = Chiavi(Macchina.Campo(parole, "values")).Where(x => !guida.Contains($"`{x}`")).Concat(Chiavi(Macchina.Campo(parole, "functions")).Where(x => !guida.Contains($"`{x}(") && !guida.Contains($", `{x}("))).Concat(Chiavi(m.Get("Encounters", "Effects")).Where(x => !guida.Contains($"{{ \"{x}\": "))).ToList();
        Verifica("la guida spiega ogni valore, funzione ed effetto", mute.Count == 0, string.Join(", ", mute));
        var codice = Elenco(new Macchina(dll, gioco), "id"); // prima di leggere i file ci sono solo loro
        Verifica("e nomina gli incontri rimasti nel codice", codice.Count == 37 && codice.All(x => guida.Contains($"`{x}`")), string.Join(", ", codice.Where(x => !guida.Contains($"`{x}`"))));
        int n = 0; foreach (System.Text.RegularExpressions.Match b in System.Text.RegularExpressions.Regex.Matches(guida, "```json\n\\{\n  \"id\".*?```", System.Text.RegularExpressions.RegexOptions.Singleline)) Scrivi($"guida{n++}.json", b.Value[8..^3]); Carica(); Verifica("l'incontro scritto nella guida funziona", n == 1 && Tutti(m) == "" && Elenco(m, "id").Contains("la_mia_boa"), Tutti(m)); Vuota();

        // senza la cartella di serie vale la copia dentro la DLL
        Carica(Path.Combine(tmp, "non-esiste")); Verifica("senza la cartella di serie si usa la copia dentro la DLL", Elenco(m, "id").Count == 114 && Voci(m, "Errors").Length == 0, Tutti(m));
    }

    // ---------------------------------------------------------------- sistemi
    static void Sistemi()
    {
        var m = new Macchina(dll, gioco); int giri = 0; Action guasto = () => { giri++; throw new Exception("guasto di prova"); };
        for (int i = 0; i < 10; i++) m.Call("Systems", "Run", "Prova", guasto);
        Verifica("un sistema guasto viene sospeso, senza fermare gli altri", giri == 3 && (bool)m.Call("Systems", "Run", "Altro", (Action)(() => { })), giri);

        m.Call("Session", "Capture"); var nomi = ((IEnumerable<string>)m.Call("Session", "get_Names")).ToList(); Console.WriteLine($"         {nomi.Count} campi della partita");
        if (Environment.GetEnvironmentVariable("ELENCO") != null) Console.WriteLine("         " + string.Join(" ", nomi));
        var prima = m.Get("Contracts", "lastJumps"); m.Set("Contracts", "lastJumps", 42); m.Set("Traffic", "escortId", 9); ((Dictionary<int, int>)m.Get("Boarding", "coffers"))[3] = 100; m.Set("Traffic", "Density", 0.5f);
        m.Call("Session", "Reset");
        Verifica("fra una partita e l'altra lo stato torna quello iniziale", Equals(m.Get("Contracts", "lastJumps"), prima) && (int)m.Get("Traffic", "escortId") == -1 && ((Dictionary<int, int>)m.Get("Boarding", "coffers")).Count == 0);
        Verifica("le impostazioni restano", (float)m.Get("Traffic", "Density") == 0.5f);

        // cronaca legata al salvataggio
        m.Set("SaveLink", "Dir", Path.Combine(tmp, "cronache")); object st = Activator.CreateInstance(m.T("SagaState")); Macchina.Scrivi(st, "onore", 17);
        m.Call("SaveLink", "Saved", "C:\\giochi\\Partita.plsave", 555, st); long quando = (long)Macchina.Campo(st, "lastPlayed");
        object Riprendi(string file, int seme, long relay) { m.Call("SaveLink", "Loaded", file); return m.Call("SaveLink", "Take", seme, relay); }
        var r = Riprendi("/altrove/partita.plsave", 555, quando + 1000); Verifica("salvataggio ricaricato: la cronaca torna a quel momento", r != null && (int)Macchina.Campo(r, "onore") == 17);
        Verifica("ma solo una volta", m.Call("SaveLink", "Take", 555, quando + 1000) == null);
        Verifica("e non se la galassia è un'altra, se il relay non è andato oltre o se la copia manca", Riprendi("partita.plsave", 556, quando + 1000) == null && Riprendi("partita.plsave", 555, quando) == null && Riprendi("vecchia.plsave", 555, quando + 1000) == null);
    }
}
