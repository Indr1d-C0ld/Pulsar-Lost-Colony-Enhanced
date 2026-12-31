// Abbordaggi: squadre che si teletrasportano da una nave all'altra quando gli scudi del bersaglio cedono.
// (prima parte: strumenti per trovare interni ed equipaggi e spostare le pedine)
using System;
using System.Collections.Generic;
using System.Linq;

namespace Melchior
{
    public static partial class Boarding
    {
        static bool Host { get { try { return PhotonNetwork.inRoom && PhotonNetwork.isMasterClient; } catch { return false; } } }

        // Il numero dell'interno di una nave, intero: le navi hanno due numerazioni separate, entrambe da 1, e il bit più alto dice quale (la nostra di solito ce l'ha
        // acceso, predoni e pattuglie no). Toglierlo confonde due navi diverse, spesso la nostra e la prima che arriva, e il teletrasporto, che cerca il numero esatto, non trova niente. Zero: nessun interno.
        public static int SubHubOf(PLShipInfoBase ship)
        {
            if (ship == null) return 0;
            try { var all = PLTeleportationLocationInstance.AllTLIs; for (int i = 0; i < all.Count; i++) { var t = all[i]; if (t != null && t.MyShipInfo != null && t.MyShipInfo.ShipID == ship.ShipID) return t.SubHubID; } } catch { }
            return 0;
        }
        public static List<PLPlayer> CrewOf(PLShipInfoBase ship, bool botsOnly = true)
        {
            var l = new List<PLPlayer>(); if (ship == null) return l;
            try
            {
                var all = PLServer.Instance.AllPlayers;
                for (int i = 0; i < all.Count; i++)
                {
                    var p = all[i]; if (p == null || (botsOnly && !p.IsBot)) continue;
                    var pw = p.MyPawn; if (pw == null || pw.IsDead) continue;
                    if (p.StartingShip != null && p.StartingShip.ShipID == ship.ShipID) l.Add(p);
                }
            }
            catch { }
            return l;
        }
        // Il nostro equipaggio al completo, giocatori compresi: a bordo del bersaglio contano tutti, non solo i bot.
        static List<PLPlayer> OurCrew() => CrewOf(Stations.MyShip, false);
        public static bool IsIn(int hub, int ship) => ship != 0 && hub == ship;
        public static string HubName(int hub) => hub == 0 ? "nessuno" : hub < 0 ? (hub & 0x7FFFFFFF) + "*" : hub.ToString(); // l'asterisco: numerazione con il bit alto acceso
        static bool On(PLPlayer p, int sub) { try { return IsIn(p.SubHubID, sub); } catch { return false; } }
        public static List<PLPlayer> AboardOf(PLShipInfoBase ship)
        {
            var l = new List<PLPlayer>(); int sub = SubHubOf(ship); if (sub == 0) return l;
            try { var all = PLServer.Instance.AllPlayers; for (int i = 0; i < all.Count; i++) { var p = all[i]; if (p?.MyPawn != null && !p.MyPawn.IsDead && p.SubHubID == sub) l.Add(p); } } catch { }
            return l;
        }
        // Restituisce vero solo se la persona è davvero passata nell'altro interno.
        public static bool Send(PLPlayer p, PLShipInfoBase to)
        {
            int door = SubHubOf(to); if (p == null || door == 0) return false;
            try
            {
                var args = new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<Il2CppSystem.Object>(2);
                args[0] = new Il2CppSystem.Int32 { m_value = door }.BoxIl2CppObject(); args[1] = new Il2CppSystem.Int32 { m_value = 0 }.BoxIl2CppObject();
                p.photonView.RPC("NetworkTeleportToSubHub", PhotonTargets.All, args); // a tutti i computer, come fa la schermata del teletrasporto del gioco
                return p.SubHubID == door; // se il gioco non trova l'interno non fa niente e non dice niente
            } catch (Exception e) { Plugin.L.LogWarning("Abbordaggio: " + e.Message); return false; }
        }

        public static string Info()
        {
            var sb = new System.Text.StringBuilder();
            foreach (var kv in PLEncounterManager.Instance.AllShips)
            {
                var s = kv.Value; if (s == null || s.HasBeenDestroyed) continue;
                sb.Append($"\n      {s.ShipID} «{(string)s.ShipName}» squadra {s.TeamID} interno {HubName(SubHubOf(s))} equipaggio {CrewOf(s).Count} a bordo {string.Join(",", AboardOf(s).Select(p => (string)p.GetPlayerName() + "/" + (p.MyPawn?.GetTeamID() ?? -1)))}");
            }
            return sb.ToString();
        }
        public static string TestIn(int enemyId, int n)
        {
            var e = PLEncounterManager.Instance.GetShipFromID(enemyId); var me = Stations.MyShip; if (e == null || me == null) return "nave non trovata";
            var crew = CrewOf(e).Take(n).ToList(); int ok = crew.Count(p => Send(p, me));
            return $"{ok}/{crew.Count} nemici mandati a bordo (interno {HubName(SubHubOf(me))})";
        }
        public static string TestOut(int enemyId)
        {
            var e = PLEncounterManager.Instance.GetShipFromID(enemyId); var me = Stations.MyShip; if (e == null || me == null) return "nave non trovata";
            var ours = OurCrew().Where(p => p.GetClassID() is not (0 or 1)).ToList(); int ok = ours.Count(p => Send(p, e));
            return $"{ok}/{ours.Count} dei nostri mandati sulla nave {enemyId} (interno {HubName(SubHubOf(e))})";
        }
        public static string TestHome()
        {
            var me = Stations.MyShip; int ok = 0;
            foreach (var p in CrewOf(me)) if (p.SubHubID != SubHubOf(me) && Send(p, me)) ok++;
            return $"{ok} rientrati";
        }
    }
}
