// Scudi tolti o ridati dal mod (plasma, avversari colti di sorpresa, relitti spenti…).
// Come per lo scafo (HullPoints.cs), PLShipStats.ShieldsCurrent è solo una copia: il gioco la riscrive a ogni fotogramma da
// PLShieldGenerator.Current, che è il valore vero. Diversamente dallo scafo, però, il gioco non ha un messaggio per gli scudi: ogni
// computer calcola i suoi dai colpi e dalla ricarica. Quindi l'host cambia i propri e manda agli altri il nuovo valore («scudi|nave|punti|secondi»).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace Melchior
{
    public static class ShieldPoints
    {
        // Valori da applicare appena si può: una nave appena creata non è ancora pronta, e agli altri giocatori arriva dopo il messaggio.
        // Da quando la nave c'è il valore si tiene fermo per «hold» secondi, perché mentre la prepara il gioco le riempie gli scudi.
        sealed class Wait { public float points, hold, until; public bool found; }
        static readonly Dictionary<int, Wait> waiting = new();

        internal static float Target(float current, float max, float points) => float.IsNaN(points) ? current : Math.Clamp(current + points, 0f, Math.Max(0f, max));

        static PLShieldGenerator Generator(PLShipInfoBase ship)
        {
            var all = ship?.MyStats?.GetComponentsOfType(ESlotType.E_COMP_SHLD, false); if (all == null) return null;
            for (int i = 0; i < all.Count; i++) if (all[i]?.TryCast<PLShieldGenerator>() is { } g) return g; // il primo, come fa il gioco quando arriva un colpo
            return null;
        }
        static bool Put(PLShipInfoBase ship, float value)
        {
            var g = Generator(ship); if (g == null) return false;
            g.Current = value; ship.MyStats.ShieldsCurrent = value; return true; // la copia si rifà da sola: così è giusta anche per chi la legge adesso
        }
        static void Send(int ship, float points, float hold)
        {
            try { if (PhotonNetwork.inRoom) PhotonNetwork.RaiseEvent(Stations.EventCode, (Il2CppSystem.Object)Encode(ship, points, hold), true, new RaiseEventOptions { Receivers = ReceiverGroup.Others }); }
            catch (Exception e) { Plugin.L.LogWarning("Scudi non inviati: " + e.Message); }
        }
        internal static string Encode(int ship, float points, float hold) => string.Create(CultureInfo.InvariantCulture, $"scudi|{ship}|{points:0.##}|{hold:0.#}");
        internal static bool Decode(string msg, out int ship, out float points, out float hold)
        {
            ship = 0; points = hold = 0; var p = msg.Split('|');
            return p.Length == 4 && int.TryParse(p[1], out ship) && float.TryParse(p[2], NumberStyles.Float, CultureInfo.InvariantCulture, out points) && float.TryParse(p[3], NumberStyles.Float, CultureInfo.InvariantCulture, out hold)
                && float.IsFinite(points) && points >= 0 && hold is >= 0 and <= 60;
        }
        public static void Receive(string msg) { if (Decode(msg, out int ship, out float points, out float hold)) waiting[ship] = new Wait { points = points, hold = hold, until = Time.time + 60f }; }

        // Aggiunge punti (o ne toglie, se negativi) agli scudi di una nave, per tutti i giocatori. Solo l'host. Restituisce quanto è cambiato davvero.
        public static float Change(PLShipInfoBase ship, float points)
        {
            try
            {
                if (ship?.MyStats == null || !PhotonNetwork.isMasterClient) return 0;
                var g = Generator(ship); if (g == null) return 0;
                float before = g.Current, now = Target(before, ship.MyStats.ShieldsMax, points); if (now == before) return 0;
                Put(ship, now); Send(ship.ShipID, now, 0); return now - before;
            }
            catch (Exception e) { Plugin.L.LogWarning("Scudi: " + e.Message); return 0; }
        }
        // La stessa cosa in parti degli scudi interi: -0.1 toglie un decimo.
        public static float Part(PLShipInfoBase ship, float part) { try { return Change(ship, ship.MyStats.ShieldsMax * part); } catch { return 0; } }

        // Una nave appena creata comincia con gli scudi a terra; poi si ricaricano come sempre. Solo l'host.
        public static void Down(PLShipInfoBase ship)
        {
            try { if (ship == null || !PhotonNetwork.isMasterClient) return; Put(ship, 0); waiting[ship.ShipID] = new Wait { hold = 3f, until = Time.time + 60f }; Send(ship.ShipID, 0, 3f); }
            catch (Exception e) { Plugin.L.LogWarning("Scudi: " + e.Message); }
        }

        public static void Tick()
        {
            if (waiting.Count == 0) return;
            foreach (var (id, w) in waiting.ToArray())
            {
                PLShipInfoBase ship = null; try { ship = PLEncounterManager.Instance?.GetShipFromID(id); } catch { }
                if (ship != null && Put(ship, w.points) && !w.found) { w.found = true; w.until = Time.time + w.hold; }
                if (Time.time >= w.until) waiting.Remove(id);
            }
        }
    }
}
