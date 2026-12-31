// Regolazioni di stazione, gli effetti sui colpi: puntamento su scudi o scafo, schivata.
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
    // Puntamento delle armi: modifica il danno che le torrette di una nave infliggono a scudi e scafo del bersaglio.
    [HarmonyPatch(typeof(PLShipStats), nameof(PLShipStats.TakeHullDamage))]
    static class AimHull
    {
        public static int Calls, Mine, Modified; public static float LastIn, LastOut;
        static void Prefix(PLShipStats __instance, ref float inDmg, PLShipInfoBase attackingShip, PLTurret turret)
        {
            if (!Stations.Cfg.Enabled) return;
            try
            {
                Calls++;
                var atk = attackingShip ?? turret?.ShipStats?.Ship;
                if (atk != null && Stations.Any && Stations.Cfg.Weapons.Enabled)
                {
                    var me = Stations.MyShip; if (me != null && me.ShipID == atk.ShipID) Mine++;
                    int aim = (int)Stations.Get(atk.ShipID, "wpx_aim"); var w = Stations.Cfg.Weapons; LastIn = inDmg;
                    if (aim == 2) inDmg *= 1f + w.AimHullBonus / 100f; else if (aim == 1) inDmg *= 1f - w.AimShieldsHullPenalty / 100f;
                    if (aim != 0) Modified++; LastOut = inDmg;
                }
                Stations.HullHit(__instance, atk, ref inDmg);
            }
            catch { }
        }
    }

    [HarmonyPatch(typeof(PLShipStats), nameof(PLShipStats.TakeShieldDamage))]
    static class AimShields
    {
        public static int Calls, Mine, Modified, NoTurret; public static float LastIn, LastOut;
        static void Prefix(PLShipStats __instance, ref float inDmg, PLTurret turret)
        {
            if (!Stations.Cfg.Enabled) return;
            try
            {
                Calls++;
                var vsh = __instance.Ship; if (vsh != null && Stations.Get(vsh.ShipID, "plx_evade") > 0) inDmg *= 1f - Stations.Cfg.Pilot.EvadeIncoming / 100f;
                Wear.OnShieldHit(vsh, inDmg);
                var atk = turret?.ShipStats?.Ship; if (atk == null) { NoTurret++; return; }
                Traffic.NoteHit(vsh, atk);
                inDmg *= (1f + 0.04f * Talents.R(atk, "sfondatore")) * (1f - 0.03f * Talents.R(vsh, "schermi"));
                var me = Stations.MyShip; if (me != null && me.ShipID == atk.ShipID) Mine++;
                if (!Stations.Cfg.Weapons.Enabled) return;
                int aim = (int)Stations.Get(atk.ShipID, "wpx_aim"); var w = Stations.Cfg.Weapons; LastIn = inDmg;
                if (aim == 1) inDmg *= 1f + w.AimShieldsBonus / 100f; else if (aim == 2) inDmg *= 1f - w.AimHullShieldPenalty / 100f;
                if (aim != 0) Modified++; LastOut = inDmg;
            }
            catch { }
        }
    }
}
