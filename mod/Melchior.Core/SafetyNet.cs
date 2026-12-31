// Rete di sicurezza a bordo delle navi. Le pareti degli interni non hanno spessore: con pochi fotogrammi al secondo un personaggio fa passi lunghi,
// può finire dall'altra parte, cadere sotto la nave e morire. Inoltre l'arrivo del teletrasporto di alcune navi (W.D. Destroyer) è mezzo dentro il pavimento.
// Chi cade nel vuoto dentro una nave torna all'ultimo punto sicuro. Ogni computer si occupa dei personaggi che muove lui. Sui pianeti non interviene.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Melchior
{
    public static class SafetyNet
    {
        public static bool Enabled = true; public static int Rescues;
        sealed class Foot { public Vector3 safe; public int hub; public bool known; public float nextLook, lastRescue = -999f; }
        static readonly Dictionary<int, Foot> feet = new();
        internal const float Airborne = 0.45f, Depth = 14f, Stand = 1.05f, Again = 8f; // secondi senza terra; metri di vuoto da controllare; altezza del personaggio sul pavimento; ricaduta ravvicinata

        // Le regole, senza il gioco attorno: si collaudano da sole.
        internal static bool Falling(float offGround, float yVel, bool floor) => offGround > Airborne && yVel < 0f && !floor;
        internal static bool UseLastSafe(bool known, bool sameHub, float sinceRescue) => known && sameHub && sinceRescue > Again;

        static bool Floor(Vector3 from, float depth, out float y)
        {
            y = 0f; bool found = false; var hits = Physics.RaycastAll(from, Vector3.down, depth, ~0, QueryTriggerInteraction.Ignore); if (hits == null) return false;
            for (int i = 0; i < hits.Length; i++)
            {
                var c = hits[i].collider; if (c == null || c.GetComponentInParent<PLPawnBase>() != null) continue;
                float h = hits[i].point.y; if (!found || h > y) { y = h; found = true; }
            }
            return found;
        }
        static PLTeleportationLocationInstance ShipHub(int hub)
        {
            var all = PLTeleportationLocationInstance.AllTLIs; for (int i = 0; i < all.Count; i++) { var t = all[i]; if (t != null && t.SubHubID == hub) return t.MyShipInfo != null ? t : null; }
            return null;
        }
        static bool Arrival(PLTeleportationLocationInstance t, out Vector3 pos)
        {
            pos = default; var l = t.AllTTIs; if (l == null) return false;
            for (int i = 0; i < l.Length; i++) { if (l[i] == null) continue; pos = l[i].transform.position; if (!Floor(pos + Vector3.up * 0.3f, 4f, out float y)) continue; pos.y = Math.Max(pos.y, y + Stand); return true; }
            return false;
        }

        public static void Tick()
        {
            if (!Enabled) return; var all = PLGameStatic.Instance?.AllPawns; if (all == null) return; float now = Time.time;
            for (int i = 0; i < all.Count; i++)
            {
                var p = all[i]; if (p == null || p.IsDead || p.MyController == null) continue; var pl = p.GetPlayer(); if (pl == null || p.photonView == null || !p.photonView.isMine) continue;
                int id = pl.GetPlayerID(); if (!feet.TryGetValue(id, out var f)) feet[id] = f = new Foot();
                float off = p.GetTimeOffGround();
                if (off <= 0f)
                {
                    if (now < f.nextLook) continue; f.nextLook = now + 0.5f; var at = p.transform.position;
                    if (Floor(at + Vector3.up * 0.1f, 1.4f, out _)) { f.safe = at; f.hub = pl.SubHubID; f.known = true; } // chi è uscito da una parete sta in bilico sul bordo e sotto non ha niente
                    continue;
                }
                if (off <= Airborne || p.MyController.yVel >= 0f) continue;
                var pos = p.transform.position; if (!Falling(off, p.MyController.yVel, Floor(pos + Vector3.up * 0.1f, Depth, out _))) continue;
                int hub = pl.SubHubID; var ship = ShipHub(hub); if (ship == null) continue; // pianeti e stazioni: i precipizi lì ci stanno apposta
                Vector3 to = f.safe; bool last = UseLastSafe(f.known, f.hub == hub, now - f.lastRescue); if (!last && !Arrival(ship, out to)) continue;
                f.lastRescue = now; Rescues++; pl.NetworkTeleportToPos(to); p.OnTeleport(); p.MyController.OnTeleport(); p.MyController.yVel = 0f;
                Plugin.L.LogInfo($"[rete] {(string)pl.GetPlayerName()} cadeva fuori dalla nave {ship.MyShipInfo.ShipID} ({pos.x:0.0} {pos.y:0.0} {pos.z:0.0}): riportato {(last ? "all'ultimo punto sicuro" : "al teletrasporto")} ({to.x:0.0} {to.y:0.0} {to.z:0.0})");
            }
        }
        public static string Describe() => $"rete di sicurezza {(Enabled ? "accesa" : "spenta")}, {Rescues} salvati";
    }
}
