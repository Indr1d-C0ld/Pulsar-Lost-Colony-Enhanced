// Come girano i sistemi del mod: uno per uno, senza che il guasto di uno fermi gli altri.
// - Systems: elenco dei Tick e riquadri dell'interfaccia; chi continua a sbagliare viene sospeso per un po' e poi riprovato.
// - Errors: registro delle eccezioni, comprese quelle che il codice ignora di proposito (comando «errori» della console di sviluppo).
// - Session: lo stato in memoria di ogni sistema torna quello iniziale quando si lascia una partita o si cambia galassia.
// - Stable: codice di una scritta uguale su ogni macchina e a ogni avvio (string.GetHashCode cambia ogni volta).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;

namespace Melchior
{
    public static class Stable
    {
        public static int Hash(string s) // FNV-1a, sempre positivo
        {
            uint h = 2166136261; foreach (char c in s ?? "") { h ^= c; h *= 16777619; }
            return (int)(h & 0x7fffffff);
        }
    }

    public static class Systems
    {
        sealed class State { public int fails, total; public long until; public string last = ""; }
        static readonly Dictionary<string, State> states = new();
        static readonly Stopwatch clock = Stopwatch.StartNew();
        const int Tolerance = 3; const long PauseMs = 30000;

        static readonly (string name, Action tick)[] All =
        {
            ("SelfTest", SelfTest.Tick), ("DevConsole", DevConsole.Tick), ("Ui", Ui.Tick), ("Obiettivi", MelchiorHud.Tick), ("Console", StationConsole.Tick),
            ("Stations", Stations.Tick), ("Director", Director.Tick), ("Rivals", RivalForce.Tick), ("Missions", Missions.Tick), ("Saga", Saga.Tick), ("Handshake", Handshake.Tick),
            ("Obscured", Obscured.Tick), ("Loot", Loot.Tick), ("Contracts", Contracts.Tick), ("News", News.Tick), ("GalaxyWar", GalaxyWar.Tick), ("Fleets", Fleets.Tick),
            ("Factions", Factions.Tick), ("Nemesis", Nemesis.Tick), ("Crises", Crises.Tick), ("Encounters", Encounters.Tick), ("Exploration", Exploration.Tick),
            ("Morale", Morale.Tick), ("Officers", Officers.Tick), ("Environments", Environments.Tick), ("ShieldPoints", ShieldPoints.Tick), ("Competitors", Competitors.Tick), ("Logbook", Logbook.Tick),
            ("Threat", Threat.Tick), ("Calling", Calling.Tick), ("Campaigns", Campaigns.Tick), ("Shipyard", Shipyard.Tick), ("Codex", Codex.Tick), ("Home", Home.Tick),
            ("Lairs", Lairs.Tick), ("Challenge", Challenge.Tick), ("Wanted", Wanted.Tick), ("Legacy", Legacy.Tick), ("Wonders", Wonders.Tick), ("Mole", Mole.Tick),
            ("Bases", Bases.Tick), ("EnemyAI", EnemyAI.Tick), ("Traffic", Traffic.Tick), ("Market", Market.Tick), ("Logistics", Logistics.Tick), ("Research", Research.Tick),
            ("Boarding", Boarding.Tick), ("SafetyNet", SafetyNet.Tick), ("Talents", Talents.Tick), ("Ports", Ports.Tick), ("Models", Models.Tick), ("Feats", Feats.Tick), ("Crowds", Crowds.Tick),
            ("Lives", Lives.Tick), ("Lives.Hunt", Lives.HuntTick), ("CrewLives", CrewLives.Tick), ("Leaders", Leaders.Tick), ("Derelicts", Derelicts.Tick), ("Janitor", Janitor.LosTick),
            ("CrewMind", CrewMind.Tick), ("CrewMind.Talent", CrewMind.TalentTick), ("Mysteries", Mysteries.Tick), ("Passengers", Passengers.Tick), ("PassengersWalk", PassengersWalk.Tick),
            ("Wear", Wear.Tick), ("Voices", Voices.Tick), ("Fabrication", Fabrication.Tick), ("Probes", Probes.Tick), ("GalaxyView", GalaxyView.Tick), ("Panels", Panels.Tick),
            ("StationBots", StationBots.Tick), ("Service", Service.Tick), ("ServicePanel", ServicePanel.Tick),
        };
        public static void Tick() { foreach (var (name, tick) in All) Run(name, tick); }

        // Esegue un passo di un sistema (o disegna un riquadro). Dopo tre errori di fila lo sospende per mezzo minuto.
        public static bool Run(string name, Action step)
        {
            states.TryGetValue(name, out var s); long now = clock.ElapsedMilliseconds;
            if (s != null && now < s.until) return false;
            try
            {
                if (Timing.On) { long t0 = Stopwatch.GetTimestamp(); step(); Timing.Add(name, Stopwatch.GetTimestamp() - t0); } else step();
                if (s != null) s.fails = 0; return true;
            }
            catch (Exception e)
            {
                if (s == null) states[name] = s = new State();
                s.total++; s.last = e.GetType().Name + ": " + e.Message;
                if (s.total <= 3) Plugin.L.LogError($"[sistemi] {name}: {e}");
                if (++s.fails >= Tolerance) { s.fails = Tolerance - 1; s.until = now + PauseMs; Plugin.L.LogWarning($"[sistemi] {name} sospeso per {PauseMs / 1000} s ({s.total} errori, l'ultimo: {s.last})"); }
                return false;
            }
        }
        public static string Describe()
        {
            var bad = states.Where(x => x.Value.total > 0).Select(x => $"\n      {x.Key}: {x.Value.total} errori{(clock.ElapsedMilliseconds < x.Value.until ? ", sospeso" : "")} — {x.Value.last}").ToList();
            return $"{All.Length} sistemi" + (bad.Count == 0 ? ", nessun errore" : string.Concat(bad));
        }
    }

    // Molti punti del mod ignorano le eccezioni di proposito (oggetti del gioco che possono mancare). Qui se ne tiene comunque il conto:
    // il primo caso di ogni punto finisce nel registro, gli altri si contano. Al massimo venti esami al secondo, per non pesare.
    public static class Errors
    {
        static readonly Dictionary<string, long> counts = new(); static long total, skipped, second; static int budget;
        [ThreadStatic] static bool inside;
        public static bool Enabled = true;
        public static void Install() => AppDomain.CurrentDomain.FirstChanceException += (_, e) => Note(e.Exception);
        static void Note(Exception ex)
        {
            if (inside || !Enabled) return; inside = true;
            try
            {
                string key = null; bool first = false; long sec = Environment.TickCount64 / 1000;
                lock (counts) { total++; if (sec != second) { second = sec; budget = 20; } if (budget-- <= 0) { skipped++; return; } }
                foreach (var f in new StackTrace(false).GetFrames())
                {
                    var m = f.GetMethod(); var t = m?.DeclaringType; if (t == null || t.Assembly != typeof(Errors).Assembly || t == typeof(Errors) || t.DeclaringType == typeof(Errors)) continue;
                    key = $"{t.FullName.Replace("Melchior.", "")}.{m.Name}: {ex.GetType().Name}"; break;
                }
                if (key == null) return;
                lock (counts) { first = !counts.TryGetValue(key, out long n); counts[key] = n + 1; }
                if (first) Plugin.L?.LogInfo($"[errori] {key}: {ex.Message.Split('\n')[0]}");
            }
            catch { }
            finally { inside = false; }
        }
        public static string Describe(int n = 20) { lock (counts) return $"{total} eccezioni, {counts.Count} punti ({skipped} non esaminate)" + string.Concat(counts.OrderByDescending(x => x.Value).Take(n).Select(x => $"\n      {x.Value,7}  {x.Key}")); }
    }

    // I sistemi tengono in memoria navi, timer e battaglie della partita in corso. All'avvio se ne annota il valore iniziale;
    // quando la partita finisce o cambia galassia si rimette, così niente passa da una partita all'altra. Restano fuori le
    // regolazioni, i dati caricati dai file, le risorse grafiche e ciò che appartiene al processo e non alla partita.
    public static class Session
    {
        static readonly Type[] Types =
        {
            typeof(Bases), typeof(Boarding), typeof(Campaigns), typeof(Codex), typeof(Competitors), typeof(Contracts), typeof(Course), typeof(CrewLives), typeof(CrewMind), typeof(Crises),
            typeof(Derelicts), typeof(Director), typeof(Encounters), typeof(EnemyAI), typeof(Environments), typeof(Exploration), typeof(Fabrication), typeof(Factions), typeof(GalaxyView), typeof(Fleets),
            typeof(GalaxyWar), typeof(Hail), typeof(Handshake), typeof(Home), typeof(Lairs), typeof(Leaders), typeof(Lives), typeof(Logbook), typeof(Logistics), typeof(Loot), typeof(Market), typeof(Missions),
            typeof(Mole), typeof(Morale), typeof(Mysteries), typeof(Nemesis), typeof(News), typeof(Obscured), typeof(Officers), typeof(Passengers), typeof(PawnLoot), typeof(Ports), typeof(Probes),
            typeof(Research), typeof(RivalForce), typeof(SafetyNet), typeof(ShieldPoints), typeof(Shipyard), typeof(Species), typeof(Talents), typeof(Threat), typeof(Traffic), typeof(Voices), typeof(Wanted), typeof(Wear), typeof(Wonders),
        };
        static readonly HashSet<string> Keep = new()
        {
            "Missions.registered", "Missions.catalog", "Missions.names", "Director.Cfg", "Traffic.Density", "Traffic.MinFps", "RivalForce.busy", "RivalForce.seen", "RivalForce.pending", "Encounters.serial",
            "Voices.bubbles", // i fumetti sono oggetti del gioco: scadono e si distruggono da sé
        };
        sealed class Slot { public string name; public FieldInfo f; public object initial; public bool collection; }
        static readonly List<Slot> slots = new();
        public static IEnumerable<string> Names => slots.Select(s => s.name);

        static bool IsCollection(Type t) => t != typeof(string) && !t.IsArray && typeof(IEnumerable).IsAssignableFrom(t) && t.GetMethod("Clear", Type.EmptyTypes) != null;
        public static void Capture()
        {
            slots.Clear();
            foreach (var t in Types)
                foreach (var f in t.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                {
                    string name = t.Name + "." + f.Name; if (f.IsLiteral || Keep.Contains(name) || f.Name == "Enabled" || f.Name.StartsWith("<")) continue;
                    var ft = f.FieldType; object v = f.GetValue(null);
                    if (IsCollection(ft))
                    {
                        if (v is IEnumerable e && e.GetEnumerator().MoveNext()) continue; // tabella già piena all'avvio: sono dati, non stato
                        if (v != null || !f.IsInitOnly) slots.Add(new Slot { name = name, f = f, initial = v, collection = true });
                    }
                    else if (f.IsInitOnly) continue;
                    else if (ft.IsPrimitive || ft == typeof(string) || ft.IsEnum) slots.Add(new Slot { name = name, f = f, initial = v });
                    else if (ft.Assembly == typeof(Session).Assembly && ft.IsClass && v == null) slots.Add(new Slot { name = name, f = f }); // riferimento a qualcosa della partita
                }
        }
        public static void Reset()
        {
            GalaxyView.Forget();
            foreach (var s in slots)
                try
                {
                    if (s.collection && s.initial != null) s.f.FieldType.GetMethod("Clear", Type.EmptyTypes).Invoke(s.initial, null);
                    if (!s.f.IsInitOnly) s.f.SetValue(null, s.initial);
                }
                catch (Exception e) { Plugin.L.LogWarning($"[sessione] {s.name} non azzerato: {e.Message}"); }
        }
    }
}
