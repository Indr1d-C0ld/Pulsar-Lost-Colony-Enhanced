// Danni e riparazioni allo scafo decisi dal mod (incontri, asteroidi, squadre di riparazione, porto di casa…).
// PLShipStats.HullCurrent è solo un totale: il gioco lo azzera e lo rifà di continuo sommando PLHull.Current di ogni scafo montato,
// quindi scriverci non lascia traccia. I punti veri stanno nel componente, su ogni macchina: si cambiano con lo stesso messaggio che il
// gioco usa in officina (ClientRepairHull), che arriva a tutti, resta fra zero e il massimo e accetta anche punti negativi.
// Un colpo di cannone è un'altra cosa: quello passa da TakeHullDamage, con armatura e difese.
using System;
using UnityEngine;

namespace Melchior
{
    public static class HullPoints
    {
        // Quanti punti chiedere al gioco: interi, mai zero se qualcosa si voleva cambiare, e un danno lascia sempre almeno un punto.
        internal static int Amount(float current, float points)
        {
            if (points == 0 || float.IsNaN(points)) return 0;
            int p = (int)Math.Round(Math.Clamp(points, -1e6f, 1e6f)); if (p == 0) p = points < 0 ? -1 : 1;
            return p < 0 ? Math.Min(0, Math.Max(p, 1 - (int)current)) : p;
        }

        static float Sum(PLShipInfoBase ship)
        {
            float sum = 0; var all = ship.MyStats.GetComponentsOfType(ESlotType.E_COMP_HULL, false);
            for (int i = 0; i < all.Count; i++) if (all[i]?.TryCast<PLHull>() is { } h) sum += h.Current;
            return sum;
        }

        // Aggiunge punti (o ne toglie, se negativi) allo scafo di una nave, per tutti i giocatori. Solo l'host. Restituisce quanto è cambiato davvero.
        public static float Change(PLShipInfoBase ship, float points)
        {
            try
            {
                if (ship?.MyStats == null || !PhotonNetwork.isMasterClient) return 0;
                float before = Sum(ship); int p = Amount(before, points); if (p == 0) return 0;
                PLServer.Instance.ServerRepairHull(ship.ShipID, p, 0); // a tutti gli altri, e subito qui
                float done = Sum(ship) - before; ship.MyStats.HullCurrent += done; // il totale si rifà da solo: così è giusto anche per chi lo legge adesso
                return done;
            }
            catch (Exception e) { Plugin.L.LogWarning("Scafo: " + e.Message); return 0; }
        }
        // La stessa cosa in parti dello scafo intero: -0.05 toglie un ventesimo.
        public static float Part(PLShipInfoBase ship, float part) { try { return Change(ship, ship.MyStats.HullMax * part); } catch { return 0; } }
    }
}
