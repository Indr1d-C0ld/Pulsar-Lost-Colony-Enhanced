// Regolazioni di stazione, la simulazione sull'host: nucleo, danni ai sistemi, scansioni, ingaggio.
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
        static long nextSim; static readonly System.Random simRng = new();

        // L'host simula il nucleo una volta al secondo e ripete lo stato: chi entra dopo si allinea da solo.
        public static void Tick()
        {
            long now = clock.ElapsedMilliseconds;
            bool room = false, host = false; try { room = PhotonNetwork.inRoom; host = room && PhotonNetwork.isMasterClient; } catch { }
            if (wasInRoom && !room) { ForgetRoom(); Saga.Leave(); Session.Reset(); } // le navi della partita appena lasciata non esistono più
            wasInRoom = room;
            if (host && now >= nextSim) { nextSim = now + 1000; TickCooldowns(); if (Cfg.Enabled) try { SimulateCores(); } catch (Exception e) { Plugin.L.LogWarning("Nucleo: " + e.Message); } }
            if (now < nextSync) return;
            nextSync = now + (state.Values.Any(d => d.Keys.Any(IsDynamic)) ? 2000 : 6000);
            if (!host) { announced.Clear(); return; }
            foreach (var ship in state.Keys.Union(announced).ToArray()) Broadcast(ship);
            announced.Clear(); announced.UnionWith(state.Keys);
        }

        static void SimulateCores()
        {
            var k = Cfg.Core;
            var own = MyShip; int ownId = own != null ? own.ShipID : -1;
            foreach (var ship in state.Keys.ToArray())
            {
                // le navi distrutte o uscite dal settore non hanno più uno stato da simulare
                if (ship != ownId)
                {
                    PLShipInfoBase info = null; try { info = PLEncounterManager.Instance?.GetShipFromID(ship); } catch { }
                    if (info == null || info.HasBeenDestroyed) { state.Remove(ship); multipliers.Remove(ship); Broadcast(ship); continue; }
                }
                SimulateDamage(ship);
                if (ship == ownId) { SimulateScan(own, ship); SimulateEngage(own, ship); }
                if (k.Enabled) SimulateCore(ship);
                // capitano: l'iniziativa si rigenera, gli ordini la consumano; a zero l'equipaggio è affaticato
                if (Cfg.Captain.Enabled && Get(ship, "cpx_ini") > 0)
                {
                    var c = Cfg.Captain; float ini = Get(ship, "cpx_ini"), tired = Get(ship, "cpx_tired"); int dirNow = (int)Get(ship, "cpx_dir");
                    if (tired > 0) SetLocal(ship, "cpx_tired", Math.Max(0f, tired - 1));
                    ini += c.Regen * (1f + Loot.Bonus(ship, "initiative")) - (dirNow > 0 ? c.OrderDrain : 0f) - (Cfg.Protocols.Enabled ? Bits((int)Get(ship, "cpx_proto")) * Cfg.Protocols.RegenCost : 0f);
                    if (ini <= 0.01f && dirNow > 0) { SetLocal(ship, "cpx_dir", 0); SetLocal(ship, "cpx_tired", c.TiredSeconds); }
                    SetLocal(ship, "cpx_ini", Math.Clamp(ini, 0.01f, 100f));
                }
                // pilota: timer delle manovre e deriva degli ugelli (più nervosa durante le manovre)
                foreach (var key in new[] { "plx_evade", "plx_burn", "plx_route" }) { float left = Get(ship, key); if (left > 0) SetLocal(ship, key, Math.Max(0f, left - 1)); }
                if (Cfg.Pilot.Enabled && state.TryGetValue(ship, out var pd) && pd.Keys.Any(x => x.StartsWith("plx_")))
                {
                    float busy = Get(ship, "plx_evade") > 0 || Get(ship, "plx_burn") > 0 ? 2.5f : 1f;
                    float tr = Get(ship, "plx_trim") + (float)(simRng.NextDouble() * 2 - 1) * Cfg.Pilot.TrimDrift * busy;
                    SetLocal(ship, "plx_trim", Math.Clamp(Math.Abs(tr) < 0.01f ? 0.01f : tr, -100f, 100f));
                }
                // armi: la soluzione di tiro matura, raffica e inceppamento scadono
                foreach (var key in new[] { "wpx_burst", "wpx_jam" }) { float left = Get(ship, key); if (left > 0) SetLocal(ship, key, Math.Max(0f, left - 1)); }
                if (Get(ship, "wpx_burst") <= 0 && Get(ship, "wpx_burstp") > 0) SetLocal(ship, "wpx_burstp", 0);
                if (Get(ship, "wpx_doc") > 0) { float q = Get(ship, "wpx_q"); if (q < 100f) SetLocal(ship, "wpx_q", Math.Min(100f, q + Cfg.Weapons.QualityPerSecond)); }
                // scienza: timer e adattamento del nemico all'armonica degli scudi
                foreach (var key in new[] { "scx_dip", "scx_sol", "scx_ping" }) { float left = Get(ship, key); if (left > 0) SetLocal(ship, key, Math.Max(0f, left - 1)); }
                if (Get(ship, "scx_band") > 0)
                {
                    int alert = 1; try { var mine = MyShip; if (mine != null && mine.ShipID == ship) alert = mine.m_AlertLevel; } catch { }
                    float rate = (alert >= 2 ? Cfg.Science.DecayRed : alert == 1 ? Cfg.Science.DecayYellow : Cfg.Science.DecayCalm) * (1f - Math.Clamp(Loot.Bonus(ship, "harmonic_decay"), 0f, 0.85f));
                    float eff = Get(ship, "scx_eff"); if (eff > 0) SetLocal(ship, "scx_eff", Math.Max(0f, eff - rate));
                }
            }
        }

        // Nucleo di una nave: lo stress cresce con il carico e cala col raffreddamento; a 100 scatta l'arresto di sicurezza.
        static void SimulateCore(int ship)
        {
            var k = Cfg.Core;
            float stress = Get(ship, "core_stress"), s0 = stress, lockLeft = Get(ship, "core_lock"), align = Get(ship, "core_align");
            float load = Get(ship, "eng_overdrive") / 100f * k.PerOverdrive + Cfg.Controls.Where(c => c.Group == "eps").Sum(c => Math.Max(0f, Get(ship, c.Id))) * k.PerEpsNotch;
            load *= 1f - Math.Clamp(Loot.Bonus(ship, "core_load"), -1f, 0.6f);
            stress = Math.Clamp(stress + load - k.Cooling * (1f + Loot.Bonus(ship, "core_cooling")) - ((int)Get(ship, "cpx_dir") == 3 ? Cfg.Captain.EfficiencyCooling : 0f) - (Protocol(ship, 3) ? Cfg.Protocols.ThermalCooling : 0f), 0f, 100f);
            if (lockLeft > 0) SetLocal(ship, "core_lock", Math.Max(0f, lockLeft - 1));
            if (align > 0) SetLocal(ship, "core_align", Math.Max(0f, align - 1));
            if (stress >= 100f && lockLeft <= 0)
            {
                // arresto automatico: tutto il carico viene staccato e il nucleo resta bloccato
                SetLocal(ship, "eng_overdrive", 0);
                foreach (var c in Cfg.Controls.Where(c => c.Group == "eps")) SetLocal(ship, c.Id, 0);
                SetLocal(ship, "core_lock", k.ScramLockSeconds); stress = 70f; LogEvent(ship, "Nucleo: arresto di sicurezza");
                if (MyShip != null && MyShip.ShipID == ship) Service.Add("ingegneria.arresti", 1);
                Plugin.L.LogInfo($"[nucleo] arresto di sicurezza sulla nave {ship}");
            }
            if (Math.Abs(stress - s0) > 0.0001f) SetLocal(ship, "core_stress", stress);
        }

        static void SimulateDamage(int ship)
        {
            var dg = Cfg.Damage; if (!dg.Enabled) return;
            int t1 = (int)Get(ship, "dmx_t1"), t2 = (int)Get(ship, "dmx_t2");
            float boost = Protocol(ship, 0) ? 1f + Cfg.Protocols.RepairBoost / 100f : 1f;
            for (int i = 0; i < SysIds.Length; i++)
            {
                float dm = Get(ship, "dmx_" + SysIds[i]); if (dm <= 0) continue;
                int teams = (t1 == i + 1 ? 1 : 0) + (t2 == i + 1 ? 1 : 0);
                float nd = Math.Max(0f, dm - dg.PassiveRepair - teams * dg.RepairPerTeam * boost * (1f + Loot.Bonus(ship, "repair_speed") + (Stations.MyShip != null && ship == Stations.MyShip.ShipID ? PawnLoot.Crew("repair_speed") : 0f)));
                SetLocal(ship, "dmx_" + SysIds[i], nd);
                if (nd <= 0 && teams > 0)
                {
                    if (t1 == i + 1) { SetLocal(ship, "dmx_t1", 0); hands.Remove((ship, "dmx_t1")); } if (t2 == i + 1) { SetLocal(ship, "dmx_t2", 0); hands.Remove((ship, "dmx_t2")); }
                    LogEvent(ship, "Ingegneria: " + SysNames[i].ToLowerInvariant() + " riparato");
                    var me = MyShip; if (me != null && me.ShipID == ship) { Service.Add("ingegneria.riparazioni", 1); Initiative(ship, Cfg.Captain.GainPerSuccess); }
                }
            }
            float byp = Get(ship, "dmx_byp");
            if (byp > 0) { SetLocal(ship, "dmx_byp", Math.Max(0f, byp - 1)); if (byp <= 1) SetLocal(ship, "dmx_bypsys", 0); }
        }

        static void SimulateScan(PLShipInfo mine, int ship)
        {
            var sn = Cfg.Sensors; if (!sn.Enabled) return;
            PLShipInfoBase tgt = null; try { tgt = mine.TargetShip; } catch { }
            int tid = tgt != null && !tgt.HasBeenDestroyed ? tgt.ShipID + 1 : 0;
            float scan = Get(ship, "scx_scan");
            if ((int)Get(ship, "scx_tgt") != tid)
            {
                SetLocal(ship, "scx_tgt", tid); SetLocal(ship, "scx_scan", 0); scan = 0;
                if (Get(ship, "wpx_sub") > 0) SetLocal(ship, "wpx_sub", 0);
            }
            if (tid == 0 || Get(ship, "scx_scanon") <= 0 || scan >= 100f) return;
            float rate = sn.ScanPerSecond * (1f + Get(ship, "sci_gain") / 100f * sn.GainBoost / 100f + Math.Max(-2f, Get(ship, "eps_sensors")) * sn.EpsBoost / 100f)
                * (Protocol(ship, 2) ? 1f + Cfg.Protocols.ScanBoost / 100f : 1f) * (1f - Get(ship, "dmx_sensors") / 100f * 0.7f) * (1f + Loot.Bonus(ship, "scan_speed"));
            float ns = Math.Min(100f, scan + Math.Max(0.2f, rate));
            SetLocal(ship, "scx_scan", ns);
            if (scan < sn.SubsystemAt && ns >= sn.SubsystemAt && ns < 100f) LogEvent(ship, "Scienza: sistemi del bersaglio identificati");
            if (ns >= 100f) { LogEvent(ship, "Scienza: punto debole del bersaglio individuato"); Service.Add("scienza.scansioni", 1); Initiative(ship, Cfg.Captain.GainPerSuccess); }
        }

        static void SimulateEngage(PLShipInfo mine, int ship)
        {
            var en = Cfg.Engage; int band = (int)Get(ship, "plx_band"); if (!en.Enabled || band <= 0) return;
            bool inb = BandOf(TargetDistance(mine)) == band; float pos = Get(ship, "plx_pos");
            float np = Math.Clamp(pos + (inb ? en.PosGain * (1f + Loot.Bonus(ship, "engage_gain")) : -en.PosLoss), 0f, 100f);
            if (Math.Abs(np - pos) > 0.001f) SetLocal(ship, "plx_pos", np);
            if (pos < 100f && np >= 100f) { LogEvent(ship, "Pilota: posizione d'ingaggio consolidata"); Service.Add("pilota.posizioni", 1); Initiative(ship, Cfg.Captain.GainPerSuccess); }
        }
    }
}
