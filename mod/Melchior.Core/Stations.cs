// Regolazioni di stazione: ogni postazione della nave ha comandi continui con un vantaggio e un costo.
// Tutto è definito in config/melchior.stations.json (comandi, effetti, assetti predefiniti).
// Gli effetti si applicano alle statistiche della nave dopo il calcolo del gioco, come gli affissi;
// lo stato viaggia tra i giocatori con un evento Photon nostro (codice 177) attraverso il relay.
// Qui: stato, limiti, assetti ed effetti. Il resto è diviso per argomento: StationsConfig (configurazione), StationsNet (rete), StationsSim
// (simulazione dell'host), StationsConsole (finestra F8), StationsAim (puntamento), StationsPanels e seguenti (schermi delle stazioni).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using HarmonyLib;
using UnityEngine;

namespace Melchior
{
    public static partial class Stations
    {
        public const byte EventCode = 177;
        public static StationsConfig Cfg = new();
        // nave -> (comando -> valore)
        static readonly Dictionary<int, Dictionary<string, float>> state = new();
        static readonly Dictionary<string, (Func<PLShipStats, float> get, Action<PLShipStats, float> set)> stats = new();
        static readonly System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
        static long nextSync;
        // sottosistemi soggetti a danno, nello stesso ordine dei canali EPS
        public static readonly string[] SysIds = { "shields", "weapons", "engines", "sensors", "warp", "life" };
        public static readonly string[] SysNames = { "Scudi", "Armi", "Motori", "Sensori", "Curvatura", "Supporto vitale" };
        static readonly string[][] SysStats =
        {
            new[] { "ShieldsMax", "ShieldsChargeRateMax" }, new[] { "TurretDamageFactor", "TurretChargeFactor" },
            new[] { "ThrustOutputMax", "ManeuverThrustOutputMax", "InertiaThrustOutputMax" }, new[] { "EMDetection", "CyberDefenseRating" },
            new[] { "WarpChargeRate" }, new[] { "OxygenRefillRate" },
        };
        public static readonly string[] SysShort = { "Scudi", "Armi", "Motori", "Sensori", "Curvatura", "Vitale" };
        public static readonly string[] BandNames = { "CORTA", "MEDIA", "LUNGA" };
        public static readonly string[] ProtocolNames = { "SQUADRE DANNI", "FUOCO MIRATO", "SCANSIONE PRIORITARIA", "DISCIPLINA TERMICA" };
        public static readonly List<string> Journal = new();
        // ultimo messaggio del server, mostrato a schermo per qualche secondo
        public static string Notice = "", NoticeTitle = "", NoticeColor = "#F2A65A"; public static float NoticeUntil;
        // Gli annunci arrivati a breve distanza si mettono in coda: ognuno resta a schermo almeno 4 secondi.
        static readonly Queue<(string title, string text, string color)> notices = new();
        internal static void ShowNotice(string title, string text, string color = "#F2A65A")
        {
            float now = Time.realtimeSinceStartup;
            if (Notice.Length > 0 && now < NoticeUntil && NoticeUntil - now > 6f) { if (notices.Count < 8) notices.Enqueue((title, text, color)); return; }
            NoticeTitle = title; Notice = text; NoticeColor = color; NoticeUntil = now + 10f;
        }
        // chiamato dall'interfaccia: quando l'annuncio corrente ha avuto il suo tempo, passa al successivo
        public static void NextNotice()
        {
            float now = Time.realtimeSinceStartup;
            if (notices.Count > 0 && (now >= NoticeUntil || NoticeUntil - now <= 6f)) { var n = notices.Dequeue(); NoticeTitle = n.title; Notice = n.text; NoticeColor = n.color; NoticeUntil = now + 10f; }
        }
        // Ritrovamento di un pezzo raro: solo su questa macchina (ognuna vede i pezzi arrivare nella propria stiva).
        public static void ShowFound(string tier, string name, string color) => ShowNotice("RITROVAMENTO · " + tier, name, color);

        // Messaggio a tutto l'equipaggio, a schermo: compare qui e viene inviato agli altri giocatori.
        public static void Announce(string title, string text)
        {
            ShowNotice(title, text);
            try { if (PhotonNetwork.inRoom) PhotonNetwork.RaiseEvent(EventCode, (Il2CppSystem.Object)("note|" + title.Replace("|", " ") + "|" + text), true, new RaiseEventOptions { Receivers = ReceiverGroup.Others }); }
            catch { }
        }
        static readonly JsonSerializerOptions json = new()
        {
            IncludeFields = true, WriteIndented = true, PropertyNameCaseInsensitive = true,
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        };

        public static void Load(string dir)
        {
            string path = Path.Combine(dir, "melchior.stations.json");
            try
            {
                bool had = File.Exists(path); if (had) Cfg = JsonSerializer.Deserialize<StationsConfig>(File.ReadAllText(path), json) ?? new StationsConfig();
                if (AddNewControls(Cfg) || !had)
                    try { if (had) File.Copy(path, path + ".bak", true); File.WriteAllText(path, JsonSerializer.Serialize(Cfg, json)); if (had) Plugin.L.LogInfo("Stazioni: melchior.stations.json aggiornato con i comandi di questa versione (la copia di prima è in melchior.stations.json.bak)."); }
                    catch (Exception e) { Plugin.L.LogWarning("melchior.stations.json non aggiornato: " + e.Message); }
            }
            catch (Exception e) { Plugin.L.LogError("melchior.stations.json non valido, uso i valori predefiniti: " + e.Message); Cfg = new StationsConfig(); }
            stats.Clear(); multipliers.Clear();
            foreach (var st in Cfg.Controls.SelectMany(c => c.Effects).Select(e => e.Stat).Concat(SysStats.SelectMany(x => x)).Distinct())
            {
                var acc = Rarity.Accessor(st);
                if (acc.get == null) Plugin.L.LogWarning($"Stazioni: statistica '{st}' sconosciuta, effetto ignorato.");
                else stats[st] = acc;
            }
            Plugin.L.LogInfo($"Stazioni: {Cfg.Controls.Length} comandi, {Cfg.Presets.Length} assetti ({(Cfg.Enabled ? "attive" : "disattivate")}).");
        }

        // Un file scritto da una versione precedente non conosce i comandi aggiunti dopo: si aggiungono. Quelli tolti
        // di proposito restano tolti, perché «KnownControls» ricorda che il file li aveva già visti.
        internal static bool AddNewControls(StationsConfig cfg)
        {
            var builtin = new StationsConfig().Controls; var have = cfg.Controls.Select(c => c.Id).ToHashSet(); var known = cfg.KnownControls.ToHashSet();
            var add = builtin.Where(c => !have.Contains(c.Id) && !known.Contains(c.Id)).ToArray();
            if (add.Length == 0 && builtin.All(c => known.Contains(c.Id))) return false;
            // ognuno al suo posto nell'elenco di serie: due file con gli stessi comandi restano uguali anche per il confronto fra i giocatori
            var all = cfg.Controls.ToList();
            foreach (var c in add) { int at = Array.FindIndex(builtin, x => x.Id == c.Id), after = -1; for (int i = at - 1; i >= 0 && after < 0; i--) after = all.FindIndex(x => x.Id == builtin[i].Id); all.Insert(after + 1, c); }
            cfg.Controls = all.ToArray(); cfg.KnownControls = known.Union(builtin.Select(c => c.Id)).OrderBy(x => x, StringComparer.Ordinal).ToArray(); return true;
        }

        public static StationControl Find(string id) => Cfg.Controls.FirstOrDefault(c => c.Id == id);
        public static float Get(int ship, string id) => state.TryGetValue(ship, out var d) && d.TryGetValue(id, out var v) ? v : 0f;
        public static bool Any => state.Count > 0;

        public static PLShipInfo MyShip => PLNetworkManager.Instance?.LocalPlayer?.StartingShip;
        public static int MyClass { get { try { return PLNetworkManager.Instance?.LocalPlayer?.GetClassID() ?? -1; } catch { return -1; } } }
        public static bool CanEdit(int station) { if (!Cfg.RoleLocked) return true; int c = MyClass; return c == 0 || c == station; }

        public static bool IsDynamic(string id) => id.StartsWith("core_") || id.StartsWith("scx_") || id.StartsWith("wpx_") || id.StartsWith("plx_") || id.StartsWith("cpx_") || id.StartsWith("dmx_") || id.StartsWith("drx_") || id.StartsWith("cd_");

        // Ricariche («cd_…», secondi che mancano): stanno nello stato della nave e le fa scorrere l'host, quindi valgono per ogni schermo e per ogni giocatore.
        public static float Cool(int ship, string what) => Get(ship, "cd_" + what);
        public static void StartCool(int ship, string what, float seconds) => Set(ship, "cd_" + what, seconds);
        static void TickCooldowns() { foreach (var d in state.Values) foreach (var k in d.Keys.Where(x => x.StartsWith("cd_")).ToArray()) if (d[k] > 1f) d[k] -= 1f; else d.Remove(k); }

        // Limiti dei valori di gioco: quello che arriva dalla rete non può uscirne.
        static (float lo, float hi) Range(string id) =>
            id.StartsWith("cd_") ? (0f, 600f) : id is "core_stress" or "cpx_ini" || (id.StartsWith("dmx_") && Array.IndexOf(SysIds, id[4..]) >= 0) ? (0f, 100f) : (-1e6f, 1e6f);

        static void SetLocal(int ship, string id, float v)
        {
            if (!float.IsFinite(v)) return;
            if (IsDynamic(id)) { var (lo, hi) = Range(id); v = Math.Clamp(v, lo, hi); }
            else { var c = Find(id); if (c == null) return; v = Math.Clamp(v, c.Min, c.Max); }
            if (!state.TryGetValue(ship, out var d)) state[ship] = d = new Dictionary<string, float>();
            if (!d.TryGetValue(id, out var before) || before != v) multipliers.Remove(ship);
            if (Math.Abs(v) < 0.001f) d.Remove(id); else d[id] = v;
            if (d.Count == 0) state.Remove(ship);
        }

        // I successi dell'equipaggio alle stazioni alimentano l'iniziativa del capitano.
        public static void Initiative(int ship, float gain)
        {
            if (!Cfg.Captain.Enabled) return;
            if (gain > 0) gain *= Morale.InitiativeFactor; // il morale dell'equipaggio accelera (o rallenta) l'iniziativa
            float ini = Get(ship, "cpx_ini"); if (ini <= 0) ini = Cfg.Captain.Start;
            Set(ship, "cpx_ini", Math.Clamp(ini + gain, 0.01f, 100f));
        }

        // Giornale di bordo: gli eventi importanti della nave, condivisi con tutto l'equipaggio.
        public static void LogEvent(int ship, string text)
        {
            var me = MyShip; if (me == null || me.ShipID != ship) return;
            AddJournal(text);
            try { if (PhotonNetwork.inRoom) PhotonNetwork.RaiseEvent(EventCode, (Il2CppSystem.Object)("log|" + ship + "|" + text), true, new RaiseEventOptions { Receivers = ReceiverGroup.Others }); }
            catch { }
        }
        static void AddJournal(string text) { Journal.Add(DateTime.Now.ToString("HH:mm:ss") + "   " + text); if (Journal.Count > 60) Journal.RemoveAt(0); }

        static readonly Dictionary<(int, int), float> downLogged = new();
        public static int Bits(int v) { int n = 0; while (v != 0) { n += v & 1; v >>= 1; } return n; }
        public static bool Protocol(int ship, int index) => Cfg.Protocols.Enabled && (((int)Get(ship, "cpx_proto") >> index) & 1) != 0;

        // Distanza dal bersaglio agganciato (-1 se non c'è).
        public static float TargetDistance(PLShipInfoBase ship)
        {
            try
            {
                var t = ship?.TargetShip; if (t == null || t.HasBeenDestroyed || ship.Exterior == null || t.Exterior == null) return -1f;
                return Vector3.Distance(ship.Exterior.transform.position, t.Exterior.transform.position);
            }
            catch { return -1f; }
        }
        public static int BandOf(float dist) => dist < 0 ? 0 : dist <= Cfg.Engage.ShortMax ? 1 : dist >= Cfg.Engage.LongMin ? 3 : 2;

        // Un colpo allo scafo: tiro mirato, punto debole, manovra evasiva; sull'host guasta anche un sottosistema.
        public static void HullHit(PLShipStats vs, PLShipInfoBase atk, ref float dmg)
        {
            var dg = Cfg.Damage; if (dmg <= 0) return;
            var victim = vs.Ship; if (victim == null) return;
            Traffic.NoteHit(victim, atk);
            dmg *= (1f + 0.04f * Talents.R(atk, "artigliere") + 0.02f * Talents.R(atk, "analista")) * (1f - 0.03f * Talents.R(victim, "evasione") - 0.03f * Talents.R(victim, "corazza")); // talenti, uguali per tutti
            int vid = victim.ShipID, sub = 0; float factor = 1f; bool ours = false;
            if (atk != null && state.Count > 0)
            {
                int aid = atk.ShipID;
                if ((int)Get(aid, "scx_tgt") == vid + 1)
                {
                    float scan = Get(aid, "scx_scan"); int want = (int)Get(aid, "wpx_sub");
                    if (scan >= 100f) dmg *= 1f + Cfg.Sensors.WeakPointDamage / 100f + Loot.Bonus(aid, "weakpoint");
                    if (dg.Enabled && want > 0 && want <= SysIds.Length && scan >= Cfg.Sensors.SubsystemAt)
                    { sub = want; factor = dg.FocusFactor * (Protocol(aid, 1) ? 1f + Cfg.Protocols.FocusBoost / 100f : 1f) * (1f + Loot.Bonus(aid, "subsystem")); dmg *= 1f - dg.FocusHullPenalty / 100f; }
                }
                var me = MyShip; ours = me != null && me.ShipID == aid;
            }
            if (state.Count > 0 && Get(vid, "plx_evade") > 0) dmg *= 1f - Cfg.Pilot.EvadeIncoming / 100f;
            dmg *= 1f - Math.Clamp(Loot.Bonus(vid, "incoming"), 0f, 0.5f);
            if (!dg.Enabled) return;
            bool host = false; try { host = PhotonNetwork.inRoom && PhotonNetwork.isMasterClient; } catch { }
            float max = vs.HullMax; if (!host || max <= 1f) return;
            float pts = dmg / max * 100f * dg.PointsPerHullPercent * factor * (1f - 0.1f * Talents.R(victim, "meccanico")) * (1f - Math.Clamp(Loot.Bonus(vid, "sys_resist"), -1f, 0.7f)); if (pts < 0.05f) return;
            if (sub == 0) sub = EnemyAI.PickSub(atk, victim); // i nemici mirano ai sistemi secondo il loro ruolo
            if (sub == 0) sub = 1 + simRng.Next(SysIds.Length);
            string key = "dmx_" + SysIds[sub - 1]; float before = Get(vid, key), after = Math.Min(100f, before + pts);
            SetLocal(vid, key, after);
            if (before < 50f && after >= 50f && after < 100f) LogEvent(vid, SysNames[sub - 1] + ": danni gravi");
            if (before < 100f && after >= 100f && Time.time - (downLogged.TryGetValue((vid, sub), out var lt) ? lt : -999f) > 60f)
            {
                downLogged[(vid, sub)] = Time.time;
                LogEvent(vid, SysNames[sub - 1] + ": fuori uso");
                if (ours) { int mid = MyShip.ShipID; LogEvent(mid, "Bersaglio: " + SysNames[sub - 1].ToLowerInvariant() + " fuori uso"); Service.Add("armi.sottosistemi", 1); Initiative(mid, Cfg.Captain.GainPerSuccess); }
            }
        }

        public static float GroupSum(int ship, string group) => Cfg.Controls.Where(c => c.Group == group).Sum(c => Get(ship, c.Id));
        public static float GroupBudget(string group) => Cfg.GroupBudgets.TryGetValue(group, out var b) ? b : float.MaxValue;

        // Imposta un comando rispettando blocchi e bilanci. Restituisce un messaggio se la richiesta è rifiutata.
        public static string TrySet(int ship, string id, float v)
        {
            var c = Find(id); if (c == null) return "comando sconosciuto";
            if (Get(ship, "core_lock") > 0 && v != 0 && (c.Group == "eps" || c.Id == "eng_overdrive")) return "Nucleo in arresto di sicurezza";
            v = Math.Clamp(v, c.Min, c.Max);
            if (c.Group.Length > 0 && v > Get(ship, id) && GroupSum(ship, c.Group) - Get(ship, id) + v > GroupBudget(c.Group) + 0.001f)
                return "Bilancio esaurito: togli potenza a un altro canale";
            Set(ship, id, v); return null;
        }

        public static void SetQuiet(int ship, string id, float v) => SetLocal(ship, id, v); // senza invio immediato: lo ripete il ciclo dell'host

        public static void Set(int ship, string id, float v)
        {
            bool byHand = !StationBots.Acting, changed = Math.Abs(Get(ship, id) - v) > 0.001f;
            SetLocal(ship, id, v); Share(ship, id); if (!byHand) return;
            NoteHand(ship, id); if (changed && !IsDynamic(id)) Service.Add("stazioni.regolazioni", 1); // contano solo le regolazioni vere, fatte da noi
        }
        // Chi ha toccato un comando a mano ha ragione per un po': gli ufficiali automatici non lo riportano indietro.
        static readonly Dictionary<(int ship, string id), long> hands = new(); const long HandMs = 90000;
        static void NoteHand(int ship, string id) => hands[(ship, id)] = clock.ElapsedMilliseconds;
        internal static bool ByHand(int ship, string id) => hands.TryGetValue((ship, id), out var t) && clock.ElapsedMilliseconds - t < HandMs;

        // Con il nucleo in arresto di sicurezza un assetto non può rimettergli addosso il carico, come non può il singolo comando.
        internal static float PresetValue(StationPreset p, StationControl c, bool locked) => !p.Values.TryGetValue(c.Id, out var v) || (locked && (c.Group == "eps" || c.Id == "eng_overdrive")) ? 0f : v;
        static void SetAlert(int level) { var me = MyShip; if (me != null && PLServer.Instance != null) PLServer.Instance.MasterClientShipSetAlertLevel(me.ShipID, Math.Clamp(level, 0, 2)); }
        public static void ApplyPreset(int ship, StationPreset p)
        {
            bool locked = Get(ship, "core_lock") > 0;
            foreach (var c in Cfg.Controls) { SetLocal(ship, c.Id, PresetValue(p, c, locked)); if (!StationBots.Acting) NoteHand(ship, c.Id); }
            Share(ship, Cfg.Controls.Select(c => c.Id).ToArray()); Service.Add("stazioni.assetti", 1);
            try
            {
                if (p.Alert < 0) return;
                if (PhotonNetwork.isMasterClient) SetAlert(p.Alert);
                else PhotonNetwork.RaiseEvent(EventCode, (Il2CppSystem.Object)$"req|allarme|{p.Alert}", true, new RaiseEventOptions { Receivers = ReceiverGroup.MasterClient });
            }
            catch (Exception e) { Plugin.L.LogWarning("Stato d'allarme non impostato: " + e.Message); }
        }

        // Effetto complessivo sulle statistiche di una nave: statistica -> moltiplicatore.
        // Il gioco la chiede di continuo per ogni nave: il risultato si conserva finché una regolazione non cambia (SetLocal).
        static readonly Dictionary<int, Dictionary<string, float>> multipliers = new(); static readonly Dictionary<string, float> neutral = new();
        public static IReadOnlyDictionary<string, float> Multipliers(int ship)
        {
            if (!state.TryGetValue(ship, out var d)) return neutral;
            if (!multipliers.TryGetValue(ship, out var m)) multipliers[ship] = m = Compute(d);
            return m;
        }
        static Dictionary<string, float> Compute(Dictionary<string, float> d)
        {
            var m = new Dictionary<string, float>();
            void Mul(string stat, float f) { f = Math.Max(0.05f, f); m[stat] = m.TryGetValue(stat, out var cur) ? cur * f : f; }
            foreach (var (id, v) in d)
            {
                var c = Find(id); if (c == null) continue;
                foreach (var e in c.Effects) Mul(e.Stat, 1f + e.Percent / 100f * (v / (c.Scale == 0 ? 100f : c.Scale)));
            }
            float D(string key) => d.TryGetValue(key, out var x) ? x : 0f;
            if (Cfg.Damage.Enabled)
            {
                int byp = D("dmx_byp") > 0 ? (int)D("dmx_bypsys") : 0;
                for (int i = 0; i < SysIds.Length; i++)
                {
                    float dm = D("dmx_" + SysIds[i]); if (dm <= 0 || byp == i + 1) continue;
                    foreach (var stat in SysStats[i]) Mul(stat, 1f - dm / 100f * Cfg.Damage.MaxPenalty / 100f);
                }
            }
            if (Cfg.Protocols.Enabled && D("cpx_proto") > 0)
            {
                int pr = (int)D("cpx_proto"); var pc = Cfg.Protocols;
                if ((pr & 1) != 0) Mul("TurretChargeFactor", 1f - pc.RepairChargePenalty / 100f);
                if ((pr & 2) != 0) Mul("ShieldsChargeRateMax", 1f - pc.FocusRechargePenalty / 100f);
                if ((pr & 4) != 0) Mul("EMSignature", 1f + pc.ScanSignature / 100f);
                if ((pr & 8) != 0) Mul("ThrustOutputMax", 1f - pc.ThermalThrustPenalty / 100f);
            }
            if (Cfg.Engage.Enabled && D("plx_band") > 0 && D("plx_pos") > 0)
            {
                var en = Cfg.Engage; int band = (int)D("plx_band"); float pos = D("plx_pos") / 100f;
                if (band == 1) { Mul("TurretDamageFactor", 1f + en.ShortDamage / 100f * pos); Mul("ShieldsChargeRateMax", 1f - en.ShortRechargePenalty / 100f * pos); }
                else if (band == 2) { Mul("TurretChargeFactor", 1f + en.MidCharge / 100f * pos); Mul("ManeuverThrustOutputMax", 1f + en.MidManeuver / 100f * pos); }
                else if (band == 3) { Mul("ShieldsChargeRateMax", 1f + en.LongRecharge / 100f * pos); Mul("EMSignature", 1f - en.LongSignatureCut / 100f * pos); Mul("TurretDamageFactor", 1f - en.LongDamagePenalty / 100f * pos); }
            }
            var k = Cfg.Core;
            if (k.Enabled)
            {
                float stress = d.TryGetValue("core_stress", out var st) ? st : 0f;
                if (stress > k.WarnAt) Mul("ReactorTempMax", 1f - (stress - k.WarnAt) * k.TempPenaltyPerPoint / 100f);
                if (stress >= k.CriticalAt) Mul("ReactorOutputMax", 1f - k.CriticalOutputPenalty / 100f);
                if (d.TryGetValue("core_align", out var al) && al > 0) Mul("ReactorOutputMax", 1f + k.AlignBonus / 100f);
            }
            var sc = Cfg.Science;
            if (sc.Enabled)
            {
                float V(string key) => d.TryGetValue(key, out var x) ? x : 0f;
                if (V("scx_band") > 0) Mul("ShieldsMax", 1f + (V("scx_eff") - 50f) / 100f * sc.HarmonicSwing / 100f);
                if (V("scx_dip") > 0) Mul("ShieldsChargeRateMax", 1f - sc.RotateDipPercent / 100f);
                if (V("scx_sol") > 0) { Mul("TurretDamageFactor", 1f + sc.SolutionDamage / 100f); Mul("TurretChargeFactor", 1f + sc.SolutionCharge / 100f); }
                if (V("scx_ping") > 0) { Mul("EMDetection", 1f + sc.PingDetection / 100f); Mul("EMSignature", 1f + sc.PingSignature / 100f); }
            }
            var w = Cfg.Weapons;
            if (w.Enabled)
            {
                float V(string key) => d.TryGetValue(key, out var x) ? x : 0f;
                int doc = (int)V("wpx_doc"); float q = V("wpx_q") / 100f;
                if (doc == 1) Mul("TurretDamageFactor", 1f + w.PrecisionDamage / 100f * q);
                else if (doc == 2) Mul("TurretChargeFactor", 1f + w.RapidCharge / 100f * q);
                else if (doc == 3) { Mul("TurretCoolingSpeedFactor", 1f + w.SustainCooling / 100f * q); Mul("TurretDamageFactor", 1f - w.SustainDamagePenalty / 100f); }
                if (V("wpx_burst") > 0) Mul("TurretDamageFactor", 1f + V("wpx_burstp") / 100f);
                if (V("wpx_jam") > 0) Mul("TurretChargeFactor", 1f - w.JamChargePenalty / 100f);
            }
            var cp = Cfg.Captain;
            if (cp.Enabled && d.TryGetValue("cpx_dir", out var dir) && dir > 0)
            {
                if (dir == 1) { Mul("TurretDamageFactor", 1f + cp.BattleDamage / 100f); Mul("ShieldsMax", 1f + cp.BattleShields / 100f); }
                else if (dir == 2) { Mul("HullArmor", 1f + cp.RepairArmor / 100f); Mul("ShieldsChargeRateMax", 1f + cp.RepairRecharge / 100f); }
                else if (dir == 3) Mul("ReactorOutputMax", 1f + cp.EfficiencyOutput / 100f);
                else if (dir == 4) { Mul("EMSignature", 1f - cp.SilenceSignature / 100f); Mul("EMDetection", 1f + cp.SilenceDetection / 100f); }
            }
            var pl = Cfg.Pilot;
            if (pl.Enabled && d.Keys.Any(x => x.StartsWith("plx_")))
            {
                float V(string key) => d.TryGetValue(key, out var x) ? x : 0f;
                float off = Math.Abs(V("plx_trim")) / 100f;
                Mul("ThrustOutputMax", 1f + (pl.TrimBonus - (pl.TrimBonus + pl.TrimPenalty) * off) / 100f);
                if (V("plx_evade") > 0) { Mul("ManeuverThrustOutputMax", 1f + pl.EvadeManeuver / 100f); Mul("InertiaThrustOutputMax", 1f + pl.EvadeInertia / 100f); Mul("TurretDamageFactor", 1f - pl.EvadeDamagePenalty / 100f); }
                if (V("plx_burn") > 0) { Mul("ThrustOutputMax", 1f + pl.BurnThrust / 100f); Mul("EMSignature", 1f + pl.BurnSignature / 100f); }
                if (V("plx_drift") > 0) { Mul("ThrustOutputMax", 1f - pl.DriftThrustPenalty / 100f); Mul("ManeuverThrustOutputMax", 1f - pl.DriftManeuverPenalty / 100f); Mul("EMSignature", 1f - pl.DriftSignatureCut / 100f); }
                if (V("plx_route") > 0) { float q = V("plx_routeq") / 100f; Mul("WarpChargeRate", 1f + pl.RouteCharge / 100f * q); Mul("WarpRange", 1f + pl.RouteRange / 100f * q); }
            }
            return m;
        }

        public static void Apply(PLShipStats s)
        {
            if (!Cfg.Enabled || state.Count == 0) return;
            var ship = s.Ship; if (ship == null) return;
            foreach (var (stat, f) in Multipliers(ship.ShipID))
                if (stats.TryGetValue(stat, out var acc)) acc.set(s, acc.get(s) * f);
        }
    }
}
