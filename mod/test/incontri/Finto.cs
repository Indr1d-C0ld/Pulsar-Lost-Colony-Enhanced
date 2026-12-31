// Un mondo finto per il catalogo degli incontri: al posto del gioco e degli altri sistemi del mod ci sono controfigure che annotano
// ogni effetto. Così lo stesso incontro si esegue fuori dal gioco, con il vecchio codice o con i file JSON, e se ne confronta la traccia.
// Quando un incontro usa una funzione nuova di un altro sistema, la controfigura va aggiunta qui.
using System;
using System.Collections.Generic;
using System.Linq;

public enum ESectorVisualIndication { NONE, PORTO }
public enum EShipType { TIPO }
public enum EShipModifierType { ELITE = 3 }
public enum ReceiverGroup { Others, MasterClient }
public class RaiseEventOptions { public ReceiverGroup Receivers; }
public static class PhotonNetwork { public static bool inRoom = true, isMasterClient = true; public static void RaiseEvent(byte c, Il2CppSystem.Object o, bool r, RaiseEventOptions e) { } }
namespace Il2CppSystem { public class Object { public static explicit operator Object(string s) => new(); } }
namespace UnityEngine { public static class Time { public static float time = 100; } }
public class PLShipStats { public float HullMax = 1000, HullCurrent = 600, ShieldsCurrent = 300; }
public class PLShipInfoBase { public int ShipID = 7; public string ShipName = "Prova"; public PLShipStats MyStats = new(); public bool InWarp; }
public class PLShipInfo : PLShipInfoBase { }
public class PLPersistent { public int Faction; }
public class PLSectorInfo { public int ID = 12; public string Name = "Porto Finto (3)"; public ESectorVisualIndication VisualIndication; public int MissionSpecificID = -1; public PLPersistent MySPI = new(); public List<PLSectorInfo> Neighbors = new(); }
public class PLPlayer { public bool IsBot; }
public class PLServer
{
    public static PLServer Instance = new(); public static PLSectorInfo Qui = new(); public int CurrentCrewCredits;
    public static PLSectorInfo GetCurrentSector() => Qui; public PLPlayer GetCachedFriendlyPlayerOfClass(int c, PLShipInfo s) => Melchior.Mondo.Stazioni ? new PLPlayer() : null;
}
public class PLShipComponent { public string Name = ""; }

namespace Melchior
{
    // Le condizioni in cui si prova: le cambia la sonda. Tutto ciò che accade finisce in Fatti.
    public static class Mondo
    {
        public static readonly List<string> Fatti = new(); public static void Fatto(string s) => Fatti.Add(s);
        public static float Potenza = 5, Bonus = 1, Meno = 1, Dogane = 0, Rumore = 0; public static int Rapporti = 1, Talento = 0, Livello = 0; public static string Stagione = ""; public static bool Stazioni = true, Taglie = true, Fronte = true, Ricerche, Accordo;
        public static Figure Personaggio; public static Officer Primo, Secondo; public static Competitor Concorrente; public static Random Dado = new(1);
        public static bool CasaMia, Traditore, Contrabbando; public static int Valore, Ricercati; public static string Specie = "kethri"; public static bool BaseQui;
    }
    public class Figure { public string first = "Jax", nick = "Lama", last = "Vane", role = "pirata", memory = "nuovo"; public int faction = -1, rank = 2, grudge = 3; public bool alive = true; public string Full => $"{first} «{nick}» {last}"; }
    public class Officer { public int cls = 4, rank = 1, xp; public string first = "Ada", last = "Hale"; }
    public class Competitor { public string ship = "Gazza", captain = "Rhun", style = "onesti"; public int score = 40, relation; public bool met; }
    public class ContractOffer { public string kind = "", target = ""; }
    public class Lair { public int sector = 33; public string owner = "Jax «Lama» Vane"; }
    public class SagaPending { public string kind = "", name = ""; }
    public class Banca { public int owed; } public class Caccia { public bool accepted, vendetta; public string ship = "Falce", name = "Mara Kell", friend = "Gino"; public int level = 3, sector = 21, reward = 900; }
    public class MoleState { public int clues; } public class WantedState { public int heat = 40; }
    public class SagaState
    {
        public int onore = 5, infamia = 1, discovered = 9, atlasSold = 4, sinceRest = 6; public List<string> stories = new(); public string captive = "", rules = "";
        public ContractOffer contract; public Dictionary<string, int> trust = new(); public Banca bank; public Caccia hunt; public List<Lair> lairs = new(); public MoleState mole = new(); public WantedState wanted = new(); public List<int> campaignsFailed = new(); public List<SagaPending> pending = new();
    }
    public static class Plugin { public static class L { public static readonly List<string> Avvisi = new(); public static void LogInfo(string s) { } public static void LogWarning(string s) => Avvisi.Add(s); public static void LogError(string s) => Avvisi.Add(s); } }
    public static class Saga
    {
        public static SagaState State = new(); public static bool Loaded = true; public static void MarkDirty() { } public static void Chronicle(string t) => Mondo.Fatto("cronaca: " + t);
        public static void Later(string kind, int min, int max, string name = "", string text = "", int a = 0, int b = 0) => Mondo.Fatto($"più avanti: {kind} {min}-{max} [{name}] [{text}] {a} {b}");
    }
    // Come HullPoints del mod, ma sul totale finto e con il conto con cui sono state registrate le impronte: senza arrotondare, e un danno
    // oltre il limite restituisce i punti chiesti (nel gioco la nota dice quelli tolti davvero).
    public static class HullPoints { public static float Part(PLShipInfoBase s, float part) { var st = s.MyStats; float before = st.HullCurrent; st.HullCurrent = part < 0 ? Math.Max(1f, before + st.HullMax * part) : Math.Min(st.HullMax, before + st.HullMax * part); return part < 0 ? st.HullMax * part : st.HullCurrent - before; } }
    public static class ShieldPoints { public static void Down(PLShipInfoBase s) => s.MyStats.ShieldsCurrent = 0; }
    public static class Stations
    {
        public static readonly PLShipInfo Nave = new(); public static PLShipInfo MyShip => Nave; public const byte EventCode = 177; public static readonly string[] SysIds = { "shields", "weapons", "engines", "sensors", "warp", "life" };
        public static readonly SortedDictionary<string, float> V = new(StringComparer.Ordinal); public static float Get(int s, string id) => V.TryGetValue(id, out var v) ? v : 0; public static void Set(int s, string id, float v) => V[id] = v; public static void Announce(string a, string b) => Mondo.Fatto($"annuncio: {a}: {b}"); public static void ShowNotice(string a, string b) => Mondo.Fatto($"avviso: {a}: {b}");
    }
    public static class Panels { public static void RefreshAll() { } }
    public static class Service { public static void Add(string k, int n) => Mondo.Fatto($"conto: {k} {n}"); }
    public static class Obscured { public static int Jumps() => 10; }
    public static class Missions { public static bool BusyHere() => false; }
    public static class Loot { public static PLShipComponent Grant(PLShipInfo s, int a, int b, string why) { Mondo.Fatto($"bottino {a}-{b} ({why})"); return new PLShipComponent { Name = $"Pezzo {a}-{b}" }; } public static float Mine(string k) => k == "dogane" ? Mondo.Dogane : k == "rumore" ? Mondo.Rumore : 0; }
    public static class Factions { public static int Level(int f) => Mondo.Rapporti; public static void Change(int f, int d, string why, bool share = true) => Mondo.Fatto($"reputazione {f} {d} [{why}]"); public static string Abbr(int f) => f switch { 0 => "C.U.", 1 => "A.O.G.", 2 => "W.D.", 5 => "Polytechnic", _ => "" }; }
    public static class GalaxyWar
    {
        public static readonly int[] Factions = { 0, 1, 2, 4, 5 }; public static string Name(int f) => f switch { 0 => "Colonial Union", 1 => "Alliance of Gentlemen", 2 => "W.D. Corporation", 4 => "Infetti", 5 => "Polytechnic", _ => "Fazione " + f };
        public static Dictionary<int, int> FrontCounts(int f) => Mondo.Fronte ? new() { [4] = 9, [f == 0 ? 2 : 0] = 3, [5] = 1 } : new(); public static void Shift(int f, float d) => Mondo.Fatto($"fronte {f} {d}");
    }
    public static class Director
    {
        public static float Power(PLShipInfo s, out int c, out float t) { c = 5; t = 0; return Mondo.Potenza; } public static EShipType PickShip(float p, int shift) { Mondo.Fatto($"nave scelta {p} {shift}"); return EShipType.TIPO; } public static int Modifiers(float p) => 1;
        public static PLShipInfoBase Spawn(PLShipInfo me, EShipType t, int mod, string name = null) { Mondo.Fatto($"nave ostile [{name}] {mod}"); return Ultima = new PLShipInfoBase(); } public static PLShipInfoBase Ultima; public static void Notify(string a, string b) => Mondo.Fatto($"messaggio: {a}: {b}");
    }
    public static class News { public static void Post(string cat, string t, bool banner = false) => Mondo.Fatto($"notizia {cat}: {t}"); public static void Rumor() => Mondo.Fatto("voce di corridoio"); }
    public static class Morale { public static void Change(int d, string why) => Mondo.Fatto($"morale {d} [{why}]"); }
    public static class Trophies { public static void Add(string n, string s) => Mondo.Fatto($"trofeo {n} ({s})"); }
    public class CrisisState { public string kind = ""; }
    public static class Crises { public static CrisisState Cur; public static void Contribute(int p, string why, int side = -1) => Mondo.Fatto($"crisi {p} [{why}]"); }
    public class ThreatState { public int stage; public string name = "il Vuoto"; } public static class Threat { public static ThreatState T = new(); public static void Add(float d, string why = null) => Mondo.Fatto($"minaccia {d} [{why}]"); }
    public static class Nemesis
    {
        public static Figure Engaged; public static IEnumerable<Figure> Alive => Mondo.Personaggio == null ? Array.Empty<Figure>() : new[] { Mondo.Personaggio }; public static bool Appear(PLShipInfo s, float p, Figure f = null, bool hunt = false) { Mondo.Fatto($"appare {f?.Full} {p}"); return true; }
        public static Figure Recruit(int f) { Mondo.Fatto($"recluta {f}"); return Mondo.Taglie ? new Figure { first = "Nadia", nick = "Vipera", last = "Kell" } : null; } public static Figure Find(string n) => Alive.FirstOrDefault(f => f.Full == n); public static void Release(Figure f, string m, int g) => Mondo.Fatto($"libera {f.Full} {m} {g}");
    }
    public static class Contracts
    {
        public static bool Carrying(string kind = null) { var c = Saga.State.contract; return c != null && (kind == null ? c.kind is "trasporto" or "contrabbando" or "ambasciata" : c.kind == kind); } public static void LoseCargo(string why) { Mondo.Fatto($"carico perso [{why}]"); Saga.State.contract = null; }
        public static bool PostBounty(float p) { Mondo.Fatto($"taglia {p}"); return Mondo.Taglie; } public static string ForceTransport(bool c) { Mondo.Fatto($"trasporto {c}"); return "contratto offerto: dettagli"; } public static void Plot(int s) => Mondo.Fatto($"rotta {s}"); public static int Trust(string i) => Saga.State.trust.TryGetValue(i, out var t) ? t : 0; public static void OnHunt(bool ok, Figure f, string why = null) => Mondo.Fatto($"caccia {ok} {f.Full}");
    }
    public static class Course { public static void Plot(int s) => Mondo.Fatto($"rotta {s}"); }
    public static class Officers
    {
        public static readonly string[] Ranks = { "Guardiamarina", "Sottotenente di vascello", "Tenente di vascello", "Capitano di corvetta", "Capitano di fregata" }; public static readonly Dictionary<string, string> Traits = new() { ["freddo"] = "sangue freddo", ["veterano"] = "esperienza" };
        public static string At(int c) => c switch { 0 => "al comando", 1 => "al timone", 2 => "alla Scienza", 3 => "alle Armi", _ => "all'Ingegneria" }; public static string StationOf(int c) => c switch { 0 => "Comando", 1 => "Timone", 2 => "Scienza", 3 => "Armi", _ => "Ingegneria" }; public static string Full(Officer o) => $"{Ranks[o.rank].ToLowerInvariant()} {o.first} {o.last}";
        public static void Credit(int cls, int xp = 1) => Mondo.Fatto($"merito {cls} {xp}"); public static Officer Pick() => Mondo.Primo; public static Officer PickOther(Officer f) => Mondo.Secondo; public static void Wound(Officer o, int j) => Mondo.Fatto($"ferito {o.last} {j}"); public static void Replace(Officer o) => Mondo.Fatto($"sostituito {o.last}"); public static void Promote(Officer o) => Mondo.Fatto($"promosso {o.last}");
        public static string RandomFirst() => "Teo"; public static string RandomLast() => "Valli"; public static Officer Hire(int c, string f, string l, string t, int r) { Mondo.Fatto($"assunto {c} {f} {l} {t} {r}"); return new Officer { cls = c, first = f, last = l, rank = r }; }
    }
    public static class Calling { public static int Level(string k) => Mondo.Livello; public static float Bonus(string k) => 1f + Mondo.Livello * 0.12f; public static bool Is(string k) => Mondo.Stagione == k; public static void Add(string k, int n = 1) => Mondo.Fatto($"vocazione {k} {n}"); }
    public static class Shipyard { public static int Level(string id) => Mondo.Talento; public static float Less(string id, float per = 0.25f) => Math.Max(0.1f, 1f - Mondo.Talento * per); }
    public static class Talents { public static int Ours(string id) => Mondo.Talento; }
    public static class Research { public static bool Has(string id) => Mondo.Ricerche; }
    public static class Places { public static string Of(int id) => $"{id} «Luogo{id}»"; public static string Of(string id) => int.TryParse(id, out var v) ? Of(v) : id; }
    public static class Exploration { public static void Record(string k, string n, string s) => Mondo.Fatto($"atlante {k} {n} {s}"); public static string Fragment(string from) { Mondo.Fatto($"frammento {from}"); return "frammento di mappa 1/3"; } }
    public static class Competitors { public static readonly Dictionary<string, string> Styles = new() { ["onesti"] = "equipaggio onesto" }; public static Competitor Pick() => Mondo.Concorrente; public static void Renown(int p, string why = null) => Mondo.Fatto($"rinomanza {p}"); }
    public static class Wanted { public static int Level => Mondo.Ricercati; public static int Bounty => Saga.State.wanted.heat * 60; public static void Heat(int d, string why = null) => Mondo.Fatto($"ricercati {d}"); public static void Clear(int a) => Mondo.Fatto($"fedina {a}"); }
    public class HomeState { public string name = "Porto Finto"; public int prosperity = 40; } public static class Home { public static HomeState H = new(); public static bool Has => Mondo.CasaMia; public static bool AtHome() => Mondo.CasaMia; public static void Adopt() => Mondo.Fatto("casa"); public static void Prosper(int d, string why = null) => Mondo.Fatto($"prosperità {d} [{why}]"); }
    public class Base { public string name = "Avamposto Uno"; public int state = 1; } public static class Bases
    {
        public sealed class Kind { public string id = "", name = "", brief = ""; public int price; } public static readonly Kind[] Kinds = { new() { id = "miniera", name = "Avamposto minerario", brief = "rendita", price = 6000 }, new() { id = "faro", name = "Faro", brief = "rapporti", price = 6000 }, new() { id = "fortezza", name = "Fortezza", brief = "protezione", price = 10000 }, new() { id = "emporio", name = "Emporio", brief = "commerci", price = 7000 } };
        public static Kind K(string id) => Kinds.First(k => k.id == id); static readonly Base b = new(); public static Base Here() => Mondo.BaseQui ? b : null; public static void GiveDeed(string k, string s) => Mondo.Fatto($"atto {k} {s}"); public static float ResearchBonus() => Mondo.Bonus;
    }
    public static class Rules { public static float Reward = 1, Encounters = 1; public static void Set(string m) => Mondo.Fatto($"regole {m}"); }
    public static class Wonders { public static void Evacuated() => Mondo.Fatto("evacuati"); }
    public static class Feats { public static void Recruit(bool v) => Mondo.Fatto($"impresa: recluta {v}"); public static void Surrender() => Mondo.Fatto("impresa: resa"); }
    public class LegacyEntry { public string ship = "Aurora", deed = "fermò il Vuoto"; } public static class Legacy { public static bool Any = true; public static LegacyEntry Pick() => new(); }
    public class SpeciesState { public bool contact, accord; public int understanding = 50, attitude = 0, visits; }
    public static class Species
    {
        public sealed class Def { public string id = "", name = "", look = "", greet = "", gift = ""; } static readonly Def d = new() { id = "kethri", name = "i Kethri", look = "Un alveare.", greet = "Un sorriso.", gift = "un registro" }; public static SpeciesState S = new();
        public static Def Unmet() => S.contact ? null : d; public static Def Met(Func<SpeciesState, bool> f) => S.contact && f(S) ? d : null; public static Def Get(string id) => id == d.id ? d : null; public static SpeciesState Of(string id) => S; public static bool Accord(string id) => Mondo.Accordo; public static string Cap(string s) => char.ToUpper(s[0]) + s[1..]; public static void Change(string id, int u, int a) => Mondo.Fatto($"specie {id} {u} {a}");
    }
    public sealed class Good { public string id = "", name = ""; } public class SkyDeal { public string ship = "Gazza", good = "a", want = "b"; public int qty = 9, price = 20, buyBack = 30; }
    public static class Market
    {
        public static readonly Good[] Goods = { new() { id = "a", name = "Acciaio" }, new() { id = "b", name = "Medicinali" } }; public static Good G(string id) => Goods.First(g => g.id == id); public static string Low(string n) => char.ToLowerInvariant(n[0]) + n[1..]; public static SkyDeal Deal; public static bool Contraband() => Mondo.Contrabbando; public static int Value => Mondo.Valore;
        public static string Confiscate() { Mondo.Fatto("merci sequestrate"); return "4 casse di armi"; } public static string LoseShare(double s, string why) { Mondo.Fatto($"merci perse {s} [{why}]"); return Mondo.Taglie ? "Perse 4 casse." : ""; } public static int Add(string id, int n) { Mondo.Fatto($"merce {id} {n}"); return n; }
        public static string SkyBuy(int n) { Mondo.Fatto($"compra {n}"); return "Comprate."; } public static string SkySell() { Mondo.Fatto("vende"); return "Vendute."; } public static string Borrow(int n) { Mondo.Fatto($"prestito {n}"); return "Firmato."; }
    }
    public class Capo { public string name = "Ottone", temper = "falco"; public int faction = 1; } public static class Leaders { public static Capo Pending; public static string Title(int f) => "Gran Maestro"; public static string TemperName(string t) => "un falco"; public static string AcceptTask() { Mondo.Fatto("incarico"); return "Accettato."; } }
    public class PortOrder { public int qty = 5, to = 14, until = 20, reward = 700; public string good = "a"; } public static class Ports { public static PortOrder Offered; public static bool NoRecruits(int s) => false; public static int Trust(int s) => 0; public static string AcceptOrder() { Mondo.Fatto("ordine"); return "Firmato."; } }
    public class NpcCaptain { public string name = "Gino", ship = "Gazza"; } public static class Lives { public static NpcCaptain Pending; public static string AcceptHunt() { Mondo.Fatto("caccia accettata"); return "Si parte."; } public static void DropHunt() => Mondo.Fatto("caccia lasciata"); public static string Lend(int n) { Mondo.Fatto($"presta {n}"); return "Prestati."; } }
    public class Acquaintance { public string captain = "Lea Serra", ship = "Lucciola"; } public static class Traffic { public static Acquaintance Volunteer() => Mondo.Taglie ? new() : null; public static void Retire(Acquaintance f) => Mondo.Fatto("volontario imbarcato"); public static (string ship, int dest, int reward, int dist) EscortPlan(string id) => ("Lucciola", 15, 600, 3); public static string AcceptEscort(string id, int d, int r, int n) { Mondo.Fatto($"scorta {id} {d} {r} {n}"); return "In rotta."; } }
    public static class EnemyAI { static readonly PLShipInfoBase s = new() { ShipName = "Falce", MyStats = new() { HullMax = 900 } }; public static PLShipInfoBase Ship(string id) => s; public static void Scuttle(PLShipInfoBase t) => Mondo.Fatto("autodistruzione"); public static void LetGo(PLShipInfoBase t) => Mondo.Fatto("lasciata andare"); }
    public static class Boarding { public static void Release(PLShipInfoBase t) => Mondo.Fatto("nave liberata"); }
    public static class Mole { public static bool Active => Mondo.Traditore; public static List<Officer> Suspects() => Mondo.Taglie ? new() { new(), new() { cls = 2, first = "Ivo", last = "Serra" } } : new() { new() }; public static string Accuse(Officer o) { Mondo.Fatto($"accusa {o.last}"); return "Accusato."; } }
    public sealed class Story { public string title = "Titolo", brief = "Riassunto.", dilemma = "Dilemma."; } public static class Campaigns { public static readonly Dictionary<int, Story> Stories = new() { [0] = new(), [1] = new(), [2] = new(), [5] = new() }; public static int Candidate() => 1; public static void Begin(int f) => Mondo.Fatto($"campagna {f}"); public static void Act3() => Mondo.Fatto("terzo atto"); public static void Abort(string w) => Mondo.Fatto($"campagna chiusa [{w}]"); }
    public class PaxGroup { public string leader = "Rina", name = "coloni", kind = "coloni"; public int count = 2, pay = 300, dest = 18; public bool illegal; }
    public static class Passengers
    {
        public static int Aboard = 1, Capacity = 9; public static List<PaxGroup> Offers = new(); public static string TransferKind = ""; public static PaxGroup Focus; public static bool PrepareOffers() { Offers.Clear(); Offers.Add(new()); Offers.Add(new() { kind = "profughi", name = "profughi" }); return true; } public static string Describe(PaxGroup g) => g.name; public static string Label(PaxGroup g) => g.name + " con " + g.leader;
        static string F(string s) { Mondo.Fatto("passeggeri " + s); return "Fatto: " + s; } public static string Board(int i) => F("imbarco " + i); public static PaxGroup Transfer(string k) { F("trasbordo " + k); return new(); } public static string Treat(string h) => F("cura " + h); public static string Quarrel(string h) => F("lite " + h); public static string Stowaway(string h) => F("clandestino " + h); public static string Birth(string h) => F("nascita " + h); public static string Detour(bool a) => F("deviazione " + a); public static string Hunted(string h) => F("ricercato " + h); public static string Spy(string h) => F("spia " + h);
    }
    public class SignalState { public string ship = "Alba", civ = ""; public int decode = 70; public bool reached = true; } public class DigState { public string name = "rovine"; public int strata = 1; }
    public static class Mysteries
    {
        public static SignalState Pending; public static DigState PendingDig; public static string rivalName = "la spedizione Rhun"; public static string Of(SignalState s) => "senza nome"; public static string Cap(string s) => char.ToUpper(s[0]) + s[1..]; public static void FromExploration(string k, string n, string s) => Mondo.Fatto($"indizi {k}");
        public static string Resolve(string how, Func<int, int, string> loot, Action<int> cr) { Mondo.Fatto("indagine " + how); loot(2, 4); cr(100); return "Risolta."; } public static string BeginDig(string m) { Mondo.Fatto("scavo " + m); return "Si scava."; } public static string Rivals(string h) { Mondo.Fatto("rivali " + h); return "Rivali."; } public static string AcademyOffer() { Mondo.Fatto("accademia"); return "compenso 900 crediti"; }
    }
    public class Wreck { public string name = "La Costanza"; } public static class Derelicts { public static Wreck Pending; public static string Explore(string how, Func<int, int, string> loot, Action<int> cr) { Mondo.Fatto("relitto " + how); loot(2, 4); cr(100); return "Esplorato."; } }
}
