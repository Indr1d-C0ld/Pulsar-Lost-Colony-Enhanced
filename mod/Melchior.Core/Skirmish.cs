// Sparatorie di prova: arma i personaggi, conta i colpi calcolati e quelli andati a segno. Serve solo alla console di sviluppo.
using System;
using System.Collections.Generic;
using System.Linq;

namespace Melchior
{
    public static class Skirmish
    {
        public static bool On; // acceso da «armi conta»: fuori dalle prove non costa niente
        static readonly Dictionary<EPawnItemType, int> shots = new(); static int hits, other, dead; static float dealt; static readonly List<string> log = new();

        internal static void Shot(PLPawnItem it) { try { var t = it.PawnItemType; shots[t] = shots.TryGetValue(t, out var n) ? n + 1 : 1; } catch { } }
        internal static void Hit(PLPawn p, float dmg, bool combat, int by)
        {
            try
            {
                if (combat) { hits++; dealt += dmg; } else other++;
                if (!p.IsDead && p.Health <= dmg) dead++;
                if (dmg >= 1000 && by < 0) Tracks.Fell(p); // volume mortale sotto la nave
                if (log.Count < 60) log.Add($"{(string)p.GetPlayer()?.GetPlayerName() ?? "?"} vita {p.Health:0} danno {dmg:0.#}{(combat ? "" : " non da combattimento")} da {by} in {Boarding.HubName(p.GetPlayer()?.SubHubID ?? 0)} a {Where(p)}");
            }
            catch { }
        }

        // «armi manda»: chi si teletrasporta, e ogni cambio d'interno nei secondi seguenti
        static readonly Dictionary<int, int> watch = new(); static float watchUntil;
        internal static void Watch()
        {
            if (watch.Count == 0) return; if (UnityEngine.Time.time > watchUntil) { watch.Clear(); return; }
            foreach (var id in watch.Keys.ToList())
            {
                try { var p = PLServer.Instance.GetPlayerFromPlayerID(id); if (p == null) continue; int sub = p.SubHubID; if (sub == watch[id]) continue; Plugin.L.LogInfo($"[armi] {(string)p.GetPlayerName()} passa dall'interno {Boarding.HubName(watch[id])} a {Boarding.HubName(sub)} a {UnityEngine.Time.time:0.00} s, fotogramma {UnityEngine.Time.frameCount} {(p.MyPawn == null ? "senza pedina" : Where(p.MyPawn))}"); watch[id] = sub; } catch { }
            }
        }

        static string Where(PLPawn p) { try { var v = p.transform.position; return $"({v.x:0.0} {v.y:0.0} {v.z:0.0})"; } catch { return "(?)"; } }
        static string Counts() => $"danni calcolati: {string.Join(", ", shots.Select(x => $"{x.Key}×{x.Value}").DefaultIfEmpty("nessuno"))}; colpi a segno {hits}, danno {dealt:0}; altri danni {other}; abbattuti {dead}";
        static bool Gun(EPawnItemType t) => t is EPawnItemType.E_LASERPISTOL or EPawnItemType.E_PHASEPISTOL or EPawnItemType.E_PIERCING_BEAM_PISTOL or EPawnItemType.E_SMUGGLERS_PISTOL or EPawnItemType.E_BURST_PISTOL
            or EPawnItemType.E_RANGER or EPawnItemType.E_HEAVY_PISTOL or EPawnItemType.E_HAND_SHOTGUN or EPawnItemType.E_HELD_BEAM_PISTOL or EPawnItemType.E_HELD_BEAM_PISTOL_W_HEALING or EPawnItemType.E_WD_HEAVY
            or EPawnItemType.E_ICE_SPIKES or EPawnItemType.E_VORTEX_GRENADE or EPawnItemType.E_PULSE_GRENADE or EPawnItemType.E_MINI_GRENADE or EPawnItemType.E_STUN_GRENADE;
        static IEnumerable<PLPawnItem> Items(PLPlayer p) { var l = p?.MyInventory?.m_AllItems; if (l != null) for (int i = 0; i < l.Count; i++) if (l[i] != null) yield return l[i]; }

        static void Tell(PLPawnInventory inv, string rpc, int id) // agli altri computer, come fa il gioco quando un oggetto sparisce
        {
            var args = new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<Il2CppSystem.Object>(1); args[0] = new Il2CppSystem.Int32 { m_value = id }.BoxIl2CppObject();
            inv.photonView.RPC(rpc, PhotonTargets.Others, args);
        }

        static IEnumerable<PLPlayer> People(string who)
        {
            int us = Stations.MyShip?.ShipID ?? -1; var all = PLServer.Instance.AllPlayers;
            for (int i = 0; i < all.Count; i++)
            {
                var p = all[i]; if (p == null || p.MyPawn == null || p.MyPawn.IsDead) continue; bool ours = p.StartingShip != null && p.StartingShip.ShipID == us;
                if (who == "tutti" || (who == "nostri" && ours) || (who == "nemici" && !ours) || who == p.GetPlayerID().ToString()) yield return p;
            }
        }

        // armi | armi conta | armi chi | armi dai <nostri|nemici|tutti|numero> <tipo> | armi spara <volte>
        public static string Command(string[] a)
        {
            switch (a.Length > 1 ? a[1] : "")
            {
                case "conta": On = true; shots.Clear(); hits = other = dead = 0; dealt = 0; log.Clear(); return "conto azzerato e acceso";
                case "colpi": { var l = string.Concat(log.Select(x => "\n      " + x)); log.Clear(); return Counts() + l; }
                case "chi": return string.Concat(People("tutti").Select(p => $"\n      {p.GetPlayerID()} {(string)p.GetPlayerName()} squadra {p.MyPawn.GetTeamID()} vita {p.MyPawn.Health:0} in {Boarding.HubName(p.SubHubID)} {Where(p.MyPawn)}: {string.Join(" ", Items(p).Select(i => $"{i.PawnItemType}[{i.EquipID}]"))}"));
                case "dai":
                {
                    if (!PhotonNetwork.isMasterClient) return "solo chi ospita"; var type = Enum.Parse<EPawnItemType>(a[3], true); int n = 0;
                    foreach (var p in People(a[2]).ToList())
                    {
                        var inv = p.MyInventory; if (inv == null) continue; int slot = -1;
                        foreach (var it in Items(p).Where(i => Gun(i.PawnItemType)).ToList()) { if (it.EquipID >= 0 && (slot < 0 || it.EquipID < slot)) slot = it.EquipID; int id = it.NetID; inv.RemoveItemByNetID(id); Tell(inv, "RemoveItemByNetID", id); }
                        inv.UpdateItem(PLServer.Instance.PawnInvItemIDCounter++, (int)type, 0, 0, slot < 0 ? 1 : slot); n++;
                    }
                    return $"{type} a {n} persone";
                }
                case "passo": if (a.Length > 2) UnityEngine.Time.maximumDeltaTime = float.Parse(a[2], System.Globalization.CultureInfo.InvariantCulture); return $"passo massimo {UnityEngine.Time.maximumDeltaTime:0.000} s, fotogramma {UnityEngine.Time.frameCount} a {UnityEngine.Time.realtimeSinceStartup:0.0} s"; // le cadute dipendono dai fotogrammi lunghi?
                case "cadute": Tracks.On = !Tracks.On; return "registro delle cadute " + (Tracks.On ? "acceso" : "spento");
                case "pavimento": return Tracks.Floors();
                case "rete": if (a.Length > 2) SafetyNet.Enabled = a[2] == "on"; return SafetyNet.Describe();
                case "butta": // armi butta <giocatore>: lo mette sotto la nave, come chi è uscito da una parete (vale solo per chi è mosso da questo computer)
                {
                    var p = PLServer.Instance.GetPlayerFromPlayerID(int.Parse(a[2])); if (p?.MyPawn == null || !p.MyPawn.photonView.isMine) return "non è mosso da qui";
                    var v = p.MyPawn.transform.position; p.NetworkTeleportToPos(v + UnityEngine.Vector3.down * 3f); return $"{(string)p.GetPlayerName()} fuori bordo da {Where(p.MyPawn)}, vita {p.MyPawn.Health:0}";
                }
                case "esplodi": { var t = PLEncounterManager.Instance.GetShipFromID(int.Parse(a[2])); var by = a.Length > 3 ? PLEncounterManager.Instance.GetShipFromID(int.Parse(a[3])) : null; return t == null ? "nave non trovata" : $"distrutta {EnemyAI.Scuttle(t, by)}, scafo {t.MyStats.HullCurrent:0}"; }
                case "rallenta": Tracks.Slow = int.Parse(a[2]); return $"attesa di {Tracks.Slow} ms a ogni fotogramma";
                case "manda": // armi manda <giocatore> <nave>
                {
                    var p = PLServer.Instance.GetPlayerFromPlayerID(int.Parse(a[2])); var to = PLEncounterManager.Instance.GetShipFromID(int.Parse(a[3])); if (p == null || to == null) return "non trovati";
                    int before = p.SubHubID; bool ok = Boarding.Send(p, to); watch[p.GetPlayerID()] = p.SubHubID; watchUntil = UnityEngine.Time.time + 20f;
                    return $"{(string)p.GetPlayerName()}: {Boarding.HubName(before)} -> {Boarding.HubName(p.SubHubID)} (voluto {Boarding.HubName(Boarding.SubHubOf(to))}, invio {ok}) a {UnityEngine.Time.time:0.00} s, fotogramma {UnityEngine.Time.frameCount}";
                }
                case "assenti":
                {
                    var all = PLServer.Instance.AllPlayers; var sb = new System.Text.StringBuilder($"io sono {PLNetworkManager.Instance?.LocalPlayerID}");
                    for (int i = 0; i < all.Count; i++) if (all[i] is { } p && (p.MyPawn == null || p.MyPawn.IsDead)) sb.Append($"\n      {p.GetPlayerID()} {(string)p.GetPlayerName()} classe {p.GetClassID()} bot {p.IsBot} nave {p.StartingShip?.ShipID} pedina {(p.MyPawn == null ? "nessuna" : "a terra")}");
                    return sb.ToString();
                }
                case "spara":
                {
                    var me = PLNetworkManager.Instance?.LocalPlayer; var gun = Items(me).FirstOrDefault(i => Gun(i.PawnItemType)); if (gun?.TryCast<PLPawnItem_PhasePistol>() is not { } g) return "nessuna arma";
                    if (g.MySetupPawn == null) g.Setup(me.MyPawn, me.MyInventory);
                    int k = a.Length > 2 ? int.Parse(a[2]) : 1; for (int i = 0; i < k; i++) g.InternalFireShot(); return $"{k} colpi di {gun.PawnItemType}";
                }
            }
            return Counts();
        }
    }
}
