// Incontri con scelta: situazioni che capitano arrivando in un settore o durante la calma, e che il capitano risolve
// scegliendo fra due-quattro opzioni dalla Bacheca. Alcune opzioni richiedono qualcuno alla stazione giusta (Scienza,
// Armi, Ingegneria, Pilota), crediti o una reputazione; ogni opzione ha esiti probabili che toccano crediti, bottino,
// danni, reputazione, fama, personaggi ricorrenti, crisi e conseguenze che arrivano qualche salto dopo.
// Gira sull'host; la scelta in corso viene inviata a tutti (evento 177, "enc|"), il capitano risponde dal pannello.
// Se il capitano è un bot (o non c'è) decide lui; se nessuno risponde, dopo due minuti vale l'opzione più prudente.
// Qui c'è il motore. Il catalogo sta nei file JSON di mod/incontri, che chiunque può modificare e ampliare (EncounterFiles.cs li legge,
// EncounterWords.cs ne è il vocabolario); gli incontri legati a un altro sistema del mod restano nel codice, in EncountersCode.cs.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Melchior
{
    public class EncChoiceView { public string label = "", hint = ""; public bool ok; }
    public class EncView { public int serial; public string title = "", text = ""; public List<EncChoiceView> choices = new(); public int left; }

    public static partial class Encounters
    {
        // ---- modello
        sealed class Ctx
        {
            public PLShipInfo ship; public float power; public int tier, fac = -1; public string fname = "", sector = "";
            public Figure fig; public readonly Dictionary<string, string> v = new(); public readonly List<string> notes = new();
            public string poi, poiName = ""; // luogo da esplorare (Exploration.cs)
            public bool port;                 // attracco a un porto (incontri dei porti)
            public Officer off;               // ufficiale coinvolto (Officers.cs)
            public Competitor comp;           // equipaggio concorrente (Competitors.cs)
            public Officer off2;              // secondo ufficiale (vita di bordo)
            public string species;            // specie aliena (incontri che ne chiedono una)
            public int? enemy; public LegacyEntry legend; // si scelgono una volta sola, alla prima domanda (EncounterWords.cs)
        }
        sealed class Out { public double w = 1; public Func<Ctx, string> run; }
        sealed class Choice { public string label = "", req = "", hint = "", tone = ""; public int cost; public Out[] outs = Array.Empty<Out>(); }
        sealed class Def { public string id = "", title = ""; public double weight = 1; public bool portOnly, onboard, follow, off; public string file; public Func<Ctx, double> varying; public readonly List<(string season, double by)> seasons = new(); public List<string> leadsTo = new(); public Func<Ctx, int> auto; public Func<Ctx, bool> when = _ => true; public Action<Ctx> setup = _ => { }; public Func<Ctx, string> text; public Func<Ctx, Choice[]> choices; }

        // follow: se si salta via prima di rispondere si ripresenta più avanti. file, off, varying (peso a formula), seasons, leadsTo: incontri letti dai file.

        static readonly System.Random rng = new();
        static readonly JsonSerializerOptions json = new() { IncludeFields = true };
        static bool Host { get { try { return PhotonNetwork.inRoom && PhotonNetwork.isMasterClient; } catch { return false; } } }

        static Def cur; static Ctx ctx; static Choice[] curChoices; static int serial, lastJumps = -1, lastEncJump = -99; static float due = -1, deadline, botAt, nextSend; static string lastSent = "", curText = "";
        static EncView remote; static readonly List<string> recent = new();
        public static EncView Current => Host ? View() : remote;

        // ---- effetti (restituiscono una nota breve per il riepilogo)
        static string Cr(Ctx c, int d) { try { int have = PLServer.Instance.CurrentCrewCredits; d = Math.Max(-have, d); PLServer.Instance.CurrentCrewCredits = have + d; } catch { return ""; } c.notes.Add($"{d:+0;-0} crediti"); return ""; }
        static string Hull(Ctx c, float frac) { try { var st = c.ship.MyStats; float dmg = st.HullMax * frac; st.HullCurrent = Math.Max(1f, st.HullCurrent - dmg); c.notes.Add($"scafo -{dmg:0}"); } catch { } return ""; }
        static string Heal(Ctx c, float frac) { try { var st = c.ship.MyStats; float before = st.HullCurrent; st.HullCurrent = Math.Min(st.HullMax, st.HullCurrent + st.HullMax * frac); float h = st.HullCurrent - before; if (h >= 1) c.notes.Add($"scafo +{h:0}"); } catch { } return ""; }
        static string Sys(Ctx c, string sys, float pts) { string k = "dmx_" + sys; Stations.Set(c.ship.ShipID, k, Math.Clamp(Stations.Get(c.ship.ShipID, k) + pts, 0.01f, 90f)); c.notes.Add($"{Label(sys)} {(pts > 0 ? "danneggiati" : "riparati")}"); return ""; }
        static string Lt(int a, int b, string why) { var g = global::Melchior.Loot.Grant(Stations.MyShip, a, b, why); return g != null ? g.Name : ""; }
        static string Loot(Ctx c, int min, int max) { var g = global::Melchior.Loot.Grant(c.ship, min, max, "incontro"); if (g != null) c.notes.Add("ottenuto " + g.Name); return ""; }
        static string Rep(Ctx c, int f, int d) { if (f < 0 || f == 4 || Array.IndexOf(GalaxyWar.Factions, f) < 0) return ""; Factions.Change(f, d, null); c.notes.Add($"reputazione {Factions.Abbr(f)} {d:+0;-0}"); return ""; }
        static string Fame(Ctx c, int on, int inf) { var s = Saga.State; s.onore = Math.Max(0, s.onore + on); s.infamia = Math.Max(0, s.infamia + inf); Saga.MarkDirty(); if (on != 0) c.notes.Add($"onore {on:+0;-0}"); if (inf != 0) c.notes.Add($"infamia {inf:+0;-0}"); return ""; }
        static string Foes(Ctx c, int n, int shift, string name)
        {
            int made = 0; for (int i = 0; i < n; i++) if (Director.Spawn(c.ship, Director.PickShip(c.power, i == 0 ? shift : -1), Director.Modifiers(c.power), n > 1 ? $"{name} {i + 1}" : name) != null) made++;
            if (made > 0) c.notes.Add(made == 1 ? "1 nave ostile" : $"{made} navi ostili"); return "";
        }
        static string Label(string sys) => sys switch { "shields" => "scudi", "weapons" => "armi", "engines" => "motori", "sensors" => "sensori", "warp" => "curvatura", _ => "supporto vitale" };
        static int Enemy(int f) { var d = GalaxyWar.FrontCounts(f); return d.Count == 0 ? -1 : d.Where(x => x.Key != 4).OrderByDescending(x => x.Value).Select(x => x.Key).DefaultIfEmpty(-1).First(); }

        static Out O(double w, Func<Ctx, string> run) => new() { w = w, run = run };
        static Choice C(string label, string tone, params Out[] outs) => new() { label = label, tone = tone, outs = outs };
        static Choice R(string req, string label, string tone, params Out[] outs) => new() { req = req, label = label, tone = tone, outs = outs };
        static Choice P(int cost, string label, string tone, params Out[] outs) => new() { cost = cost, req = "crediti", label = label, tone = tone, outs = outs };

        // ---- requisiti
        static bool AtStation(PLShipInfo ship, int cls) { try { return PLServer.Instance.GetCachedFriendlyPlayerOfClass(cls, ship) != null; } catch { return false; } }
        static float Dmg(PLShipInfo ship, string sys) => Stations.Get(ship.ShipID, "dmx_" + sys);
        static (bool ok, string why) Check(Ctx c, Choice ch)
        {
            // una stazione e anche un costo (solo negli incontri dei file)
            if (ch.cost > 0 && ch.req.Length > 0 && ch.req is not ("crediti" or "nulla")) { var (ok, why) = Check(c, new Choice { req = ch.req }); return ok ? Check(c, new Choice { req = "crediti", cost = ch.cost }) : (ok, why); }
            // manovre combinate: servono tutte le stazioni indicate (es. "scienza+pilota")
            if (ch.req.Contains('+'))
            {
                var whys = ch.req.Split('+').Select(r => Check(c, new Choice { req = r, cost = ch.cost })).Where(x => !x.ok).Select(x => x.why).ToList();
                return whys.Count == 0 ? (true, "") : (false, "manovra combinata: " + string.Join("; ", whys));
            }
            switch (ch.req)
            {
                case "scienza": return AtStation(c.ship, 2) && Dmg(c.ship, "sensors") < 60 ? (true, "") : (false, "serve qualcuno alla Scienza, con i sensori in ordine");
                case "armi": return AtStation(c.ship, 3) && Dmg(c.ship, "weapons") < 60 ? (true, "") : (false, "serve qualcuno alle Armi, con le armi in ordine");
                case "ingegneria": return AtStation(c.ship, 4) && Stations.Get(c.ship.ShipID, "core_lock") <= 0 ? (true, "") : (false, "serve qualcuno all'Ingegneria, con il nucleo attivo");
                case "pilota": return AtStation(c.ship, 1) && Dmg(c.ship, "engines") < 60 ? (true, "") : (false, "serve qualcuno al timone, con i motori in ordine");
                case "crediti": { int have = 0; try { have = PLServer.Instance.CurrentCrewCredits; } catch { } return have >= ch.cost ? (true, "") : (false, $"servono {ch.cost} crediti"); }
                case "alleati": return c.fac >= 0 && Factions.Level(c.fac) >= 2 ? (true, "") : (false, "serve l'alleanza con questa fazione");
                case "infamia": return Saga.State.infamia >= 3 ? (true, "") : (false, "serve una certa fama di spietatezza");
                case "onore": return Saga.State.onore >= 6 ? (true, "") : (false, "serve un nome rispettato nei porti");
                case "nulla": return (false, ch.hint); // si vede ma non si può scegliere, e si dice perché
                case "amici": return (false, "serve un'amicizia di lunga data con loro");
                default: return (true, "");
            }
        }
        static string ReqTag(Choice ch) => (ch.cost > 0 && ch.req != "crediti" ? $"[{ch.cost} CR] " : "") + ReqName(ch);
        static string ReqName(Choice ch) => ch.req.Contains('+') ? "[" + ch.req.ToUpperInvariant() + "] " : ch.req switch { "scienza" => "[SCIENZA] ", "armi" => "[ARMI] ", "ingegneria" => "[INGEGNERIA] ", "pilota" => "[PILOTA] ", "crediti" => $"[{ch.cost} CR] ", "alleati" => "[ALLEATI] ", "infamia" => "[INFAMIA] ", "onore" => "[ONORE] ", _ => "" };

        static string Pick(params string[] a) => a[rng.Next(a.Length)];
        static void Story(Ctx c, string id) { if (!Saga.State.stories.Contains(id)) Saga.State.stories.Add(id); Saga.MarkDirty(); }
        static void EndStory(Ctx c, string title, bool good)
        {
            Saga.Chronicle($"Storia conclusa: «{title}», {(good ? "con un lieto fine" : "lasciata a metà")}.");
            if (good) { Trophies.Add($"Ricordo di «{title}»", "storia"); Competitors.Renown(25); Morale.Change(3, null); }
        }
        // ---- incontri dei porti (all'attracco a una stazione o a un negozio)
        static string Port(Ctx c) { try { var n = System.Text.RegularExpressions.Regex.Replace(PLServer.GetCurrentSector()?.Name ?? "", @"\s*\(\d+\)$", ""); return string.IsNullOrEmpty(n) ? "il porto" : n; } catch { return "il porto"; } }
        // Vita di bordo: può capitare ovunque (anche in porto), mai in combattimento o in curvatura.
        public static bool StartOnboard(string id = null)
        {
            var ship = Stations.MyShip; if (!Host || ship == null || cur != null) return false;
            try { if (ship.InWarp || (int)Stations.Get(ship.ShipID, "drx_phase") == 2 || Nemesis.Engaged != null) return false; } catch { return false; }
            var c = NewCtx(ship);
            var pool = Defs.Where(d => d.onboard && (id == null ? !recent.Contains(d.id) : d.id == id) && Safe(() => d.when(c))).ToList(); if (pool.Count == 0) return false;
            return Open(pool[rng.Next(pool.Count)], c, "VITA DI BORDO · ");
        }
        static string Off(Officer o) => $"{o.first} {o.last}, {Officers.Ranks[o.rank].ToLowerInvariant()} {Officers.At(o.cls)},";
        static int NearestPort()
        {
            try
            {
                var cur = PLServer.GetCurrentSector(); var seen = new HashSet<int> { cur.ID }; var frontier = new List<PLSectorInfo> { cur };
                for (int d = 1; d <= 8 && frontier.Count > 0; d++)
                {
                    var next = new List<PLSectorInfo>();
                    foreach (var s in frontier) { var nb = s.Neighbors; if (nb == null) continue; for (int i = 0; i < nb.Count; i++) { var n = nb[i]; if (n == null || !seen.Add(n.ID)) continue; if (n.VisualIndication != ESectorVisualIndication.NONE && n.MissionSpecificID == -1) return n.ID; next.Add(n); } }
                    frontier = next;
                }
            }
            catch { }
            return -1;
        }

        public static bool StartPort(string id = null)
        {
            var ship = Stations.MyShip; if (!Host || ship == null || cur != null) return false;
            var c = NewCtx(ship); c.port = true;
            var pool = Defs.Where(d => d.portOnly && (id == null ? !recent.Contains(d.id) : d.id == id) && Safe(() => d.when(c))).ToList(); if (pool.Count == 0) return false;
            var pick = Draw(pool, c, id != null); if (pick == null) return false;
            return Open(pick, c, "IN PORTO · ");
        }

        // ---- luoghi da esplorare: compaiono solo quando la Scienza ne rileva uno (Exploration.cs)
        static string Disc(Ctx c) { Exploration.Record(c.poi, c.poiName, c.sector); Mysteries.FromExploration(c.poi, c.poiName, c.sector); c.notes.Add("registrato nell'Atlante"); return ""; }
        static string Frag(Ctx c, double chance) { if (rng.NextDouble() < chance * Calling.Bonus("esplorazione") * (1 + 0.1 * Shipyard.Level("sensori")) * Bases.ResearchBonus() * (Research.Has("cartografia") ? 1.4 : 1)) c.notes.Add(Exploration.Fragment(c.poiName)); return ""; }
        static Encounters() => MakeEffects();
        static string Ship() { try { return (string)Stations.MyShip.ShipName; } catch { return "nostra nave"; } }

        // ---- avvio
        static Ctx NewCtx(PLShipInfo ship)
        {
            var c = new Ctx { ship = ship, power = Director.Power(ship, out _, out _) }; c.tier = Math.Clamp((int)(c.power / 4f), 0, 4);
            try { var s = PLServer.GetCurrentSector(); c.sector = s?.ID.ToString() ?? "?"; c.fac = s?.MySPI?.Faction ?? -1; } catch { }
            if (c.fac == 3 || c.fac == 6) c.fac = -1;
            c.fname = c.fac >= 0 ? GalaxyWar.Name(c.fac) : "";
            c.v["arg"] = ""; c.v["argf"] = "-1"; c.off = Officers.Pick(); c.off2 = Officers.PickOther(c.off); c.comp = Competitors.Pick();
            var figs = Nemesis.Alive.Where(f => Nemesis.Engaged != f).ToList(); if (figs.Count > 0 && rng.NextDouble() < 0.5) c.fig = figs[rng.Next(figs.Count)];
            return c;
        }

        public static string Why() { try { var s = PLServer.GetCurrentSector(); return $"cur {(cur == null ? "libero" : cur.id)}, settore {s?.ID} vis {s?.VisualIndication} missione {s?.MissionSpecificID}, curvatura {Stations.MyShip.InWarp}, missione qui {Missions.BusyHere()}, nemesi {Nemesis.Engaged?.Full ?? "-"}, fase {(int)Stations.Get(Stations.MyShip.ShipID, "drx_phase")}"; } catch (Exception e) { return e.Message; } }
        static bool CanStart() { try { var s = PLServer.GetCurrentSector(); return cur == null && s != null && s.VisualIndication == ESectorVisualIndication.NONE && s.MissionSpecificID == -1 && !Stations.MyShip.InWarp && !Missions.BusyHere() && Nemesis.Engaged == null && (int)Stations.Get(Stations.MyShip.ShipID, "drx_phase") != 2; } catch { return false; } } // mai durante una crisi di combattimento

        public static bool Start(string id = null, bool force = false, string poi = null, string poiName = "", string arg = "", int argf = -1)
        {
            var ship = Stations.MyShip; if (!Host || ship == null || (!force && !CanStart()) || (force && cur != null)) return false;
            var c = NewCtx(ship); c.poi = poi; c.poiName = poiName; c.v["arg"] = arg ?? ""; c.v["argf"] = argf.ToString();
            var pool = Defs.Where(d => (id == null ? d.weight > 0 && !d.portOnly && !d.onboard && !recent.Contains(d.id) : d.id == id) && Safe(() => d.when(c))).ToList(); if (pool.Count == 0) return false;
            var pick = Draw(pool, c, id != null); if (pick == null) return false;
            if (!Open(pick, c, poi != null ? "SCOPERTA · " : "INCONTRO · ")) return false;
            lastEncJump = Obscured.Jumps(); Service.Add("incontri.avviati", 1);
            return true;
        }
        // Mette in scena l'incontro scelto. Prima si prepara tutto: se qualcosa non torna, o non resta nessuna scelta, non si apre niente.
        static bool Open(Def pick, Ctx c, string head)
        {
            Choice[] choices; string text;
            try { pick.setup(c); choices = pick.choices(c).Where(x => x != null).Take(4).ToArray(); text = pick.text(c); }
            catch (Exception e) { Plugin.L.LogWarning($"Incontro «{pick.id}» non aperto: {e.Message}"); return false; }
            if (choices.Length == 0) { Plugin.L.LogWarning($"Incontro «{pick.id}» non aperto: nessuna scelta visibile."); return false; }
            cur = pick; ctx = c; curChoices = choices; curText = text; serial++;
            deadline = UnityEngine.Time.time + 120f; botAt = UnityEngine.Time.time + 25f;
            recent.Add(pick.id); if (recent.Count > 6) recent.RemoveAt(0); lastSent = "";
            Director.Notify(head + pick.title.ToUpperInvariant(), "Il capitano deve decidere: le opzioni sono sulla Bacheca. " + text);
            Plugin.L.LogInfo($"[incontri] {pick.id}: {string.Join(" | ", choices.Select(x => x.label))}");
            return true;
        }
        // Quanto è probabile adesso: il peso può essere una formula, e le stagioni rendono più frequenti alcuni incontri.
        static double Wt(Def d, Ctx c)
        {
            double w = d.weight; if (d.varying != null) try { w = d.varying(c); } catch { w = 0; }
            foreach (var (season, by) in d.seasons) if (Calling.Is(season)) w *= by;
            return double.IsNaN(w) || w < 0 ? 0 : Math.Min(w, 1000);
        }
        static Def Draw(List<Def> pool, Ctx c, bool named)
        {
            var w = pool.Select(d => Wt(d, c)).ToArray(); double tot = w.Sum(), r = rng.NextDouble() * tot; if (tot <= 0) return named ? pool[0] : null; // chiamato per nome: il peso non conta
            for (int i = 0; i < w.Length; i++) { r -= w[i]; if (r <= 0 && w[i] > 0) return pool[i]; }
            return pool[Array.FindLastIndex(w, x => x > 0)];
        }
        static bool Safe(Func<bool> f) { try { return f(); } catch { return false; } }

        // ---- scelta
        public static string Choose(int i, string who)
        {
            if (!Host || cur == null || i < 0 || i >= curChoices.Length) return "nessun incontro o scelta non valida";
            var ch = curChoices[i]; var (ok, why) = Check(ctx, ch); if (!ok) { Stations.Announce("INCONTRO", "Non possiamo: " + why + "."); return why; }
            double tot = ch.outs.Sum(o => o.w), r = rng.NextDouble() * tot; var o = ch.outs[^1];
            foreach (var x in ch.outs) { r -= x.w; if (r <= 0) { o = x; break; } }
            var c = ctx; var def = cur; cur = null; ctx = null; curChoices = null; lastSent = "";
            string text;
            try { text = o.run(c); } catch (Exception e) { Plugin.L.LogWarning("Incontro: " + e.Message); text = "Le cose non vanno come previsto."; }
            if (ch.tone == "onore") { Morale.Change(2 + Calling.Level("guardiani"), null); Competitors.Renown(2 + Calling.Level("guardiani") * 2); Calling.Add("guardiani"); } else if (ch.tone == "infamia") { Morale.Change(Saga.State.infamia > Saga.State.onore ? 1 : -3, null); Calling.Add("corsari"); }
            Ruled(def); string tail = c.notes.Count > 0 ? " (" + string.Join(", ", c.notes) + ")" : "";
            Director.Notify(def.title.ToUpperInvariant(), $"{who}: {ch.label}. {text}{tail}");
            Saga.Chronicle($"{def.title}: {ch.label.ToLowerInvariant()}{(c.notes.Count > 0 ? " — " + string.Join(", ", c.notes) : "")}.");
            Service.Add("incontri.risolti", 1);
            Plugin.L.LogInfo($"[incontri] {def.id} scelta {i} ({ch.label}): {text}{tail}");
            return text + tail;
        }

        public static void Request(int i, int ser)
        {
            if (Host) { if (ser == serial) Choose(i, "Il capitano"); return; }
            try { PhotonNetwork.RaiseEvent(Stations.EventCode, (Il2CppSystem.Object)$"req|incontro|{i}|{ser}", true, new RaiseEventOptions { Receivers = ReceiverGroup.MasterClient }); } catch { }
        }
        public static void OnRequest(string msg) { var p = msg.Split('|'); if (p.Length >= 4 && Host && int.TryParse(p[2], out int i) && int.TryParse(p[3], out int s) && s == serial) Choose(i, "Il capitano"); }

        // Capitano automatico (o nessun capitano umano): sceglie fra le opzioni possibili, con un debole per l'onore.
        static int BotPick()
        {
            var idx = Enumerable.Range(0, curChoices.Length).Where(i => Check(ctx, curChoices[i]).ok).ToList(); if (idx.Count == 0) return -1;
            double W(int i) => (curChoices[i].req.Contains('+') ? 2.5 : curChoices[i].req is "scienza" or "armi" or "ingegneria" or "pilota" ? 2.0 : 1.0) * (curChoices[i].tone == "infamia" ? (Saga.State.infamia > Saga.State.onore ? 1.2 : 0.3) : curChoices[i].tone == "onore" ? 1.4 : 1.0);
            double tot = idx.Sum(W), r = rng.NextDouble() * tot; foreach (var i in idx) { r -= W(i); if (r <= 0) return i; }
            return idx[^1];
        }
        // Che cosa succede se nessuno risponde: la scelta indicata dall'incontro (-1: si lascia cadere), altrimenti l'ultima che
        // non chiede requisiti, crediti o cattive azioni. Mai un'opzione che adesso non si può scegliere.
        static int Fallback() => Default(curChoices.Select(c => (c.req.Length > 0, c.cost > 0, c.tone == "infamia", Check(ctx, c).ok)).ToArray(), cur.auto?.Invoke(ctx));
        internal static int Default((bool req, bool cost, bool bad, bool ok)[] cs, int? auto)
        {
            if (auto is int a && (a < 0 || (a < cs.Length && cs[a].ok))) return a;
            for (int i = cs.Length - 1; i >= 0; i--) if (cs[i].ok && !cs[i].req && !cs[i].cost && !cs[i].bad) return i;
            for (int i = cs.Length - 1; i >= 0; i--) if (cs[i].ok && !cs[i].cost && !cs[i].bad) return i;
            return -1;
        }
        static void Settle(int i, string who)
        {
            if (i >= 0 && i < curChoices.Length && Check(ctx, curChoices[i]).ok) { Choose(i, who); return; }
            Director.Notify(cur.title.ToUpperInvariant(), "Nessuna decisione: l'occasione sfuma."); Ruled(cur); Drop();
        }
        // La domanda sulle regole si fa finché non hanno risposta: se un file l'ha riscritta senza l'effetto «regole» valgono quelle di sempre, o tornerebbe all'infinito.
        static void Ruled(Def d) { if (d.id == "regole" && Saga.State.rules.Length == 0) Rules.Set("frontiera"); }
        // Il salto lascia indietro l'incontro. Quelli che seguono una storia, non un luogo (follow), si ripresentano più avanti.
        static void LeaveBehind()
        {
            var d = cur; Plugin.L.LogInfo($"[incontri] {d.id} lasciato indietro col salto");
            if (d.follow) Saga.Later("incontro", 1, 1, d.id, ctx.v["arg"], int.Parse(ctx.v["argf"]));
            Drop();
        }
        // Chiude l'incontro senza una scelta e libera chi lo aveva aperto.
        static void Drop()
        {
            var d = cur; cur = null; ctx = null; curChoices = null; lastSent = "";
            Derelicts.Pending = null; Leaders.Pending = null; Lives.Pending = null; Market.Deal = null; global::Melchior.Ports.Offered = null; Passengers.Focus = null; Passengers.TransferKind = ""; Mysteries.PendingDig = null;
            if (d.id.StartsWith("indagine_") && Mysteries.Pending != null) { Mysteries.Pending.reached = false; Mysteries.Pending = null; Saga.MarkDirty(); } // il sito si può visitare di nuovo
        }
        public static bool IsOpen(string id) => cur != null && cur.id == id;
        static bool HumanCaptain() { try { var p = PLServer.Instance.GetCachedFriendlyPlayerOfClass(0, Stations.MyShip); return p != null && !p.IsBot; } catch { return false; } }

        public static void Tick()
        {
            if (!Host) return;
            try
            {
                if (!Saga.Loaded || Stations.MyShip == null) return; TellErrors();
                float now = UnityEngine.Time.time;
                if (cur != null)
                {
                    if (Stations.MyShip.InWarp) LeaveBehind();
                    else if (!HumanCaptain() && now >= botAt) Settle(cur.id == "regole" ? 1 : BotPick(), "Il capitano automatico");
                    else if (now >= deadline) Settle(Fallback(), "Nessuna risposta dalla plancia, si procede");
                }
                // all'arrivo in un settore nuovo, ogni tanto succede qualcosa
                int j = Obscured.Jumps();
                if (lastJumps >= 0 && j != lastJumps && j - lastEncJump >= 1 && rng.NextDouble() < 0.35 * Rules.Encounters) due = now + 8f + rng.Next(10);
                lastJumps = j;
                if (Saga.State.rules.Length == 0 && j >= 1 && cur == null && !Stations.MyShip.InWarp && Defs.Exists(d => d.id == "regole")) StartOnboard("regole"); // le regole si scelgono dopo il primo salto
                if (due > 0 && now >= due) { due = -1; Start(); }
                Send(now);
            }
            catch (Exception e) { Plugin.L.LogWarning("Incontri: " + e.Message); }
        }

        static EncView View()
        {
            if (cur == null) return null;
            var v = new EncView { serial = serial, title = cur.title, text = curText, left = (int)Math.Max(0, deadline - UnityEngine.Time.time) };
            foreach (var ch in curChoices) { var (ok, why) = Check(ctx, ch); v.choices.Add(new EncChoiceView { label = ReqTag(ch) + ch.label, ok = ok, hint = ok ? "" : why }); }
            return v;
        }
        static void Send(float now)
        {
            if (now < nextSend) return; nextSend = now + 2f;
            string payload = cur == null ? "" : JsonSerializer.Serialize(View(), json);
            if (payload == lastSent && now % 20f > 2f) return; lastSent = payload;
            try { PhotonNetwork.RaiseEvent(Stations.EventCode, (Il2CppSystem.Object)("enc|" + payload), true, new RaiseEventOptions { Receivers = ReceiverGroup.Others }); } catch { }
        }
        public static void Receive(string msg) { try { remote = msg.Length <= 4 ? null : JsonSerializer.Deserialize<EncView>(msg[4..], json); Panels.RefreshAll(); } catch { } }

        public static int Serial => Host ? serial : remote?.serial ?? 0;
        public static string Describe() => cur == null ? $"nessun incontro in corso; catalogo {Defs.Count}: {string.Join(", ", Defs.Select(d => d.id))}" : $"{cur.id}: {curText}\n      " + string.Join("\n      ", curChoices.Select((x, i) => $"{i}) {ReqTag(x)}{x.label} {(Check(ctx, x).ok ? "" : "(" + Check(ctx, x).why + ")")}"));
    }
}
