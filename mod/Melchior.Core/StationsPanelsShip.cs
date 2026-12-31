// Schermi delle stazioni: danni, sensori, bersaglio, ingaggio, protocolli e giornale di bordo.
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
    static partial class Panels
    {
        static Color Health(float integrity) => integrity >= 75f ? cGood : integrity >= 40f ? cWarn : cBad;
        static string HealthTag(float integrity) => integrity >= 75f ? Good : integrity >= 40f ? Amber : Bad;
        const NGUIText.Alignment Right = NGUIText.Alignment.Right;

        static void BuildDamage(Kit k)
        {
            var c = Stations.Cfg.Damage; int n = Stations.SysIds.Length;
            k.Section(-4f, "Controllo danni", "Assegna le due squadre ai sistemi colpiti: un sistema guasto rende meno.");
            var bars = new Action<float, Color>[n]; var pct = new UILabel[n]; var ta = new (UITexture box, UILabel label)[n]; var tb = new (UITexture box, UILabel label)[n];
            for (int i = 0; i < n; i++)
            {
                float y = -48f - i * 38f;
                k.Text(Kit.L, y, 128f, Stations.SysNames[i], 12, cWhite);
                bars[i] = k.Meter(Kit.L + 134f, y - 3f, 150f, 12f); pct[i] = k.Text(Kit.L + 290f, y, 46f, "", 12, cWhite, Right);
                ta[i] = k.Button("dmg|team|1|" + (i + 1), Kit.L + 346f, y - 1f, 60f, 20f, "SQ. A", cPanel, cWhite, 11);
                tb[i] = k.Button("dmg|team|2|" + (i + 1), Kit.L + 412f, y - 1f, 60f, 20f, "SQ. B", cPanel, cWhite, 11);
            }
            k.Rule(-280f);
            k.Section(-290f, "Derivazione d'emergenza", $"Piena funzione per {c.BypassSeconds} s al sistema più colpito. Scalda il nucleo.");
            k.Button("dmg|bypass", Kit.L, -334f, 120f, 24f, "DERIVAZIONE", k.accent, cInk, 12);
            var bstate = k.Text(Kit.L + 132f, -338f, 340f, "", 11, cWhite);

            k.pg.Updaters.Add((id, now) =>
            {
                int t1 = (int)Stations.Get(id, "dmx_t1"), t2 = (int)Stations.Get(id, "dmx_t2"); float byp = Stations.Get(id, "dmx_byp"); int bs = (int)Stations.Get(id, "dmx_bypsys");
                for (int i = 0; i < n; i++)
                {
                    float integ = 100f - Stations.Get(id, "dmx_" + Stations.SysIds[i]);
                    bars[i](integ / 100f, byp > 0 && bs == i + 1 ? cBlue : Health(integ)); pct[i].text = integ.ToString("0") + "%";
                    bool a = t1 == i + 1, b = t2 == i + 1;
                    ta[i].box.color = a ? k.accent : cPanel; ta[i].label.color = a ? cInk : cWhite; tb[i].box.color = b ? k.accent : cPanel; tb[i].label.color = b ? cInk : cWhite;
                }
                bstate.text = byp > 0 && bs > 0 ? Blue + $"{Stations.SysNames[bs - 1]} in derivazione: {byp:0} s" + End
                    : Stations.Cool(id, "byp") > 0 ? Grey + $"Condotti in raffreddamento: {Stations.Cool(id, "byp"):0} s" + End : Good + "Pronta" + End;
            });
        }

        static void BuildSensors(Kit k)
        {
            var c = Stations.Cfg.Sensors;
            k.Section(-4f, "Scansione del bersaglio", "Tieni agganciato il bersaglio: l'analisi matura col tempo.");
            var scanBtn = k.Button("sci|scan", Kit.L, -48f, 120f, 24f, "SCANSIONE", cPanel, cWhite, 12);
            var sstate = k.Text(Kit.L + 132f, -52f, 340f, "", 11, cWhite);
            var prog = k.Meter(Kit.L, -82f, 400f, 14f); var pct = k.Text(Kit.L + 408f, -79f, 64f, "", 14, cWhite, Right);
            k.Rule(-108f);
            string[] rows = { "BERSAGLIO", "DISTANZA", "SCUDI", "SCAFO", "SISTEMI", "", "PUNTO DEBOLE" }; var val = new UILabel[rows.Length];
            for (int i = 0; i < rows.Length; i++)
            {
                float y = -118f - i * 26f;
                if (rows[i].Length > 0) k.Text(Kit.L, y, 110f, rows[i], 11, cGrey);
                val[i] = k.Text(Kit.L + 118f, y, 354f, "", 12, cWhite);
            }
            var cell = new UILabel[Stations.SysIds.Length];
            for (int i = 0; i < cell.Length; i++) cell[i] = k.Text(Kit.L + 118f + (i % 3) * 118f, -118f - (4 + i / 3) * 26f, 112f, "", 11, cWhite);
            k.pg.Updaters.Add((id, now) =>
            {
                bool on = Stations.Get(id, "scx_scanon") > 0; float scan = Stations.Get(id, "scx_scan");
                scanBtn.box.color = on ? k.accent : cPanel; scanBtn.label.color = on ? cInk : cWhite;
                PLShipInfoBase tgt = null; try { tgt = Stations.MyShip?.TargetShip; if (tgt != null && tgt.HasBeenDestroyed) tgt = null; } catch { }
                prog(scan / 100f, scan >= 100f ? cGood : k.accent); pct.text = tgt == null ? "-" : scan.ToString("0") + "%";
                sstate.text = tgt == null ? Grey + "Nessun bersaglio agganciato dal capitano" + End : !on ? Grey + "Sensori in ascolto passivo" + End
                    : scan >= 100f ? Good + "Analisi completa" + End : Amber + "Analisi in corso" + End;
                string none = Grey + "-" + End, wait = Grey + "dati insufficienti" + End;
                for (int i = 0; i < cell.Length; i++) cell[i].text = "";
                if (tgt == null) { for (int i = 0; i < val.Length; i++) val[i].text = i == 5 ? "" : none; return; }
                var ts = tgt.MyStats; int tid = tgt.ShipID; float dist = Stations.TargetDistance(Stations.MyShip);
                val[0].text = (string)tgt.ShipName; val[1].text = dist < 0 ? none : dist.ToString("0") + " m   fascia " + Stations.BandNames[Math.Clamp(Stations.BandOf(dist) - 1, 0, 2)].ToLowerInvariant();
                if (scan >= c.ReadoutAt && ts != null)
                {
                    val[2].text = ts.ShieldsMax > 1f ? $"{ts.ShieldsCurrent:0} / {ts.ShieldsMax:0}   ({ts.ShieldsCurrent / ts.ShieldsMax * 100f:0}%)" : "assenti";
                    val[3].text = ts.HullMax > 1f ? $"{ts.HullCurrent:0} / {ts.HullMax:0}   ({ts.HullCurrent / ts.HullMax * 100f:0}%)" : none;
                }
                else { val[2].text = wait; val[3].text = wait; }
                if (scan >= c.SubsystemAt)
                {
                    for (int i = 0; i < cell.Length; i++) { float integ = 100f - Stations.Get(tid, "dmx_" + Stations.SysIds[i]); cell[i].text = Stations.SysShort[i] + " " + HealthTag(integ) + integ.ToString("0") + "%" + End; }
                    val[4].text = ""; val[5].text = "";
                }
                else { val[4].text = Grey + $"servono {c.SubsystemAt:0}% di analisi" + End; val[5].text = ""; }
                val[6].text = scan >= 100f ? Good + $"individuato: danno allo scafo +{c.WeakPointDamage:0}%" + End : Grey + "non ancora individuato" + End;
            });
        }

        static void BuildTarget(Kit k)
        {
            var sn = Stations.Cfg.Sensors; var dg = Stations.Cfg.Damage; int n = Stations.SysIds.Length;
            k.Section(-4f, "Sottosistema bersaglio", $"Serve una scansione al {sn.SubsystemAt:0}%. Più danno al sistema, meno allo scafo.");
            var subs = new List<(UITexture box, UILabel label)>();
            subs.Add(k.Button("wep|sub|0", Kit.L, -112f, 152f, 24f, "TUTTA LA NAVE", cPanel, cWhite, 12));
            for (int i = 0; i < n; i++) subs.Add(k.Button("wep|sub|" + (i + 1), Kit.L + (i % 3) * 160f, -48f - (i / 3) * 32f, 152f, 24f, Stations.SysNames[i].ToUpperInvariant(), cPanel, cWhite, 12));
            var state = k.Text(Kit.L + 164f, -116f, 308f, "", 11, cWhite);
            k.Rule(-148f);
            k.Section(-158f, "Stato del bersaglio", "");
            var bars = new Action<float, Color>[n]; var pct = new UILabel[n];
            for (int i = 0; i < n; i++)
            {
                float x = Kit.L + (i % 2) * 240f, y = -186f - (i / 2) * 28f;
                k.Text(x, y, 96f, Stations.SysShort[i], 11, cGrey); bars[i] = k.Meter(x + 100f, y - 3f, 84f, 10f); pct[i] = k.Text(x + 188f, y, 44f, "", 11, cWhite, Right);
            }
            var info = k.Text(Kit.L, -276f, Kit.W, "", 11, cWhite);
            k.pg.Updaters.Add((id, now) =>
            {
                int sub = (int)Stations.Get(id, "wpx_sub"), tid = (int)Stations.Get(id, "scx_tgt") - 1; float scan = Stations.Get(id, "scx_scan"); bool known = tid >= 0 && scan >= sn.SubsystemAt;
                for (int i = 0; i < subs.Count; i++) { bool on = sub == i; subs[i].box.color = on ? k.accent : cPanel; subs[i].label.color = on ? cInk : cWhite; }
                state.text = sub > 0 ? Good + $"Sistema x{dg.FocusFactor:0.0}" + End + "   " + Bad + $"scafo -{dg.FocusHullPenalty:0}%" + End : Grey + "Fuoco sull'intera nave" + End;
                for (int i = 0; i < n; i++)
                {
                    if (!known) { bars[i](0f, cGrey); pct[i].text = "-"; continue; }
                    float integ = 100f - Stations.Get(tid, "dmx_" + Stations.SysIds[i]); bars[i](integ / 100f, Health(integ)); pct[i].text = integ.ToString("0") + "%";
                }
                info.text = tid < 0 ? Grey + "Nessun bersaglio agganciato." + End : !known ? Grey + $"Scansione al {scan:0}%: dati non ancora disponibili." + End
                    : scan >= 100f ? Good + $"Punto debole individuato: danno allo scafo +{sn.WeakPointDamage:0}%" + End : Amber + $"Scansione al {scan:0}%: sistemi identificati." + End;
            });
        }

        static void BuildEngage(Kit k)
        {
            var c = Stations.Cfg.Engage; float sMax = Math.Max(1f, c.ScaleMax);
            k.Section(-4f, "Distanza d'ingaggio", "Scegli una fascia e tienila: il vantaggio matura col tempo.");
            var bands = new List<(UITexture box, UILabel label)>();
            for (int i = 0; i < 3; i++) bands.Add(k.Button("plt|band|" + (i + 1), Kit.L + i * 160f, -48f, 152f, 24f, Stations.BandNames[i], cPanel, cWhite, 12));
            float a = Kit.W * Math.Clamp(c.ShortMax / sMax, 0.05f, 0.9f), b = Kit.W * Math.Clamp(c.LongMin / sMax, 0.1f, 0.95f);
            var zones = new[] { k.Box(Kit.L, -90f, a - 2f, 12f, cTrack), k.Box(Kit.L + a, -90f, b - a - 2f, 12f, cTrack), k.Box(Kit.L + b, -90f, Kit.W - b, 12f, cTrack) };
            var mark = k.Box(Kit.L, -86f, 4f, 20f, cWhite);
            var dtext = k.Text(Kit.L, -114f, 230f, "", 11, cWhite); var istate = k.Text(Kit.L + 236f, -114f, 236f, "", 11, cWhite, Right);
            k.Text(Kit.L, -140f, 90f, "POSIZIONE", 11, cGrey);
            var pos = k.Meter(Kit.L + 96f, -143f, 304f, 12f); var pct = k.Text(Kit.L + 408f, -140f, 64f, "", 13, cWhite, Right);
            var fx = k.Text(Kit.L, -164f, Kit.W, "", 11, cWhite);
            k.Rule(-190f);
            k.Text(Kit.L, -200f, Kit.W, $"CORTA (fino a {c.ShortMax:0} m): danno +{c.ShortDamage:0}%, ricarica scudi -{c.ShortRechargePenalty:0}%", 10, cGrey);
            k.Text(Kit.L, -220f, Kit.W, $"MEDIA: carica torrette +{c.MidCharge:0}%, manovra +{c.MidManeuver:0}%", 10, cGrey);
            k.Text(Kit.L, -240f, Kit.W, $"LUNGA (oltre {c.LongMin:0} m): ricarica scudi +{c.LongRecharge:0}%, firma -{c.LongSignatureCut:0}%, danno -{c.LongDamagePenalty:0}%", 10, cGrey);

            k.pg.Updaters.Add((id, now) =>
            {
                int band = (int)Stations.Get(id, "plx_band"); float p = Stations.Get(id, "plx_pos"); float dist = Stations.TargetDistance(Stations.MyShip); int cur = Stations.BandOf(dist);
                for (int i = 0; i < 3; i++)
                {
                    bool on = band == i + 1; bands[i].box.color = on ? k.accent : cPanel; bands[i].label.color = on ? cInk : cWhite;
                    zones[i].color = on ? Color.Lerp(cTrack, k.accent, 0.55f) : cTrack;
                }
                bool has = dist >= 0; if (mark.gameObject.activeSelf != has) mark.gameObject.SetActive(has);
                if (has) mark.transform.localPosition = V(Kit.L + Kit.W * Math.Clamp(dist / sMax, 0f, 1f) - 2f, -86f);
                dtext.text = has ? $"Distanza {dist:0} m   fascia {Stations.BandNames[cur - 1].ToLowerInvariant()}" : Grey + "Nessun bersaglio agganciato" + End;
                istate.text = band == 0 ? Grey + "Nessuna fascia scelta" + End : !has ? "" : cur == band ? Good + "In fascia" + End : Bad + (cur < band ? "Troppo vicino" : "Troppo lontano") + End;
                pos(p / 100f, p >= 99.5f ? cGood : k.accent); pct.text = band == 0 ? "-" : p.ToString("0") + "%";
                float f = p / 100f;
                fx.text = band == 1 ? Good + $"Danno +{c.ShortDamage * f:0}%" + End + "   " + Bad + $"ricarica scudi -{c.ShortRechargePenalty * f:0}%" + End
                    : band == 2 ? Good + $"Carica torrette +{c.MidCharge * f:0}%   manovra +{c.MidManeuver * f:0}%" + End
                    : band == 3 ? Good + $"Ricarica scudi +{c.LongRecharge * f:0}%   firma -{c.LongSignatureCut * f:0}%" + End + "   " + Bad + $"danno -{c.LongDamagePenalty * f:0}%" + End : "";
            });
        }

        static void BuildProtocols(Kit k)
        {
            var c = Stations.Cfg.Protocols;
            k.Section(-4f, "Protocolli permanenti", $"Fino a {c.MaxActive} insieme. Ognuno rallenta il recupero dell'iniziativa.");
            string[] gain = { $"Riparazioni +{c.RepairBoost:0}%", $"Danno ai sistemi nemici +{c.FocusBoost:0}%", $"Velocità di scansione +{c.ScanBoost:0}%", "Nucleo: stress smaltito più in fretta" };
            string[] cost = { $"Carica torrette -{c.RepairChargePenalty:0}%", $"Ricarica scudi -{c.FocusRechargePenalty:0}%", $"Firma EM +{c.ScanSignature:0}%", $"Spinta principale -{c.ThermalThrustPenalty:0}%" };
            var btn = new List<(UITexture box, UILabel label)>();
            for (int i = 0; i < 4; i++)
            {
                float y = -48f - i * 58f;
                btn.Add(k.Button("cap|proto|" + i, Kit.L, y, 190f, 26f, Stations.ProtocolNames[i], cPanel, cWhite, 11));
                k.Text(Kit.L + 204f, y + 1f, Kit.W - 204f, gain[i], 11, cGood); k.Text(Kit.L + 204f, y - 15f, Kit.W - 204f, cost[i], 10, cBad);
                k.Rule(y - 40f);
            }
            var state = k.Text(Kit.L, -286f, Kit.W, "", 11, cWhite);
            k.pg.Updaters.Add((id, now) =>
            {
                int pr = (int)Stations.Get(id, "cpx_proto"), on = Stations.Bits(pr);
                for (int i = 0; i < 4; i++) { bool a = ((pr >> i) & 1) != 0; btn[i].box.color = a ? k.accent : cPanel; btn[i].label.color = a ? cInk : cWhite; }
                state.text = on == 0 ? Grey + "Nessun protocollo in vigore" + End : Blue + $"{on} in vigore: recupero dell'iniziativa -{on * c.RegenCost:0.0} al secondo" + End;
            });
        }

        static void BuildJournal(Kit k)
        {
            k.Section(-4f, "Notiziario del subspazio", "");
            var ncat = new UILabel[4]; var ntext = new UILabel[4]; var ntext2 = new UILabel[4];
            for (int i = 0; i < ncat.Length; i++)
            {
                float y = -30f - i * 34f;
                ncat[i] = k.Text(Kit.L, y, 84f, "", 10, cGrey);
                ntext[i] = k.Text(Kit.L + 90f, y, Kit.W - 90f, "", 10, i == 0 ? cWhite : cGrey);
                ntext2[i] = k.Text(Kit.L + 90f, y - 14f, Kit.W - 90f, "", 10, i == 0 ? cWhite : cGrey);
            }
            k.Rule(-170f);
            k.Section(-180f, "Giornale di bordo", "");
            var sd = k.Text(Kit.L + 165f, -181f, Kit.W - 165f, "", 10, cBlue, NGUIText.Alignment.Right);
            var times = new UILabel[5]; var lines = new UILabel[5];
            for (int i = 0; i < lines.Length; i++)
            {
                times[i] = k.Text(Kit.L, -206f - i * 22f, 64f, "", 11, k.accent);
                lines[i] = k.Text(Kit.L + 72f, -206f - i * 22f, Kit.W - 72f, "", 11, i == 0 ? cWhite : cGrey);
            }
            k.Rule(-318f);
            var gl = new UILabel[3]; for (int i = 0; i < gl.Length; i++) gl[i] = k.Text(Kit.L, -324f - i * 14f, Kit.W, "", 10, i == 0 ? cWhite : cGrey);
            var weekly = k.Text(Kit.L, -366f, Kit.W, "", 10, cBlue);
            k.pg.Updaters.Add((id, now) =>
            {
                string sn = Wonders.Line().Length > 0 ? Wonders.Line() : Calling.SeasonName(); sd.text = (sn.Length > 0 ? Amber + sn + End + "   " : "") + "data stellare " + (GalaxyView.Current?.stardate ?? "");
                string wk = Challenge.Line(); weekly.text = wk.Length > 0 ? Amber + "SFIDA DELLA SETTIMANA " + End + wk : "";
                var goals = Logbook.GoalRows();
                for (int i = 0; i < gl.Length; i++) gl[i].text = i < goals.Count ? Amber + "AMBIZIONE " + End + goals[i] : i == 0 ? Grey + "Nessuna ambizione in corso." + End : "";
                var nw = News.Items;
                for (int i = 0; i < ncat.Length; i++)
                {
                    var n = i < nw.Count ? nw[nw.Count - 1 - i] : null;
                    ncat[i].text = n == null ? "" : (News.Cats.TryGetValue(n.cat, out var c) ? Hex(c.color) + c.label + End : n.cat);
                    if (n == null) { ntext[i].text = i == 0 ? Grey + "Nessuna notizia, per ora." + End : ""; ntext2[i].text = ""; }
                    else { var (l1, l2) = TwoLines(n.text, 54); ntext[i].text = l1; ntext2[i].text = l2; }
                }
                var j = Stations.Journal;
                for (int i = 0; i < lines.Length; i++)
                {
                    string e = i < j.Count ? j[j.Count - 1 - i] : ""; int cut = e.IndexOf("   ");
                    times[i].text = cut > 0 ? e[..cut] : ""; lines[i].text = cut > 0 ? TwoLines(e[(cut + 3)..], 50).Item1 + (e.Length - cut - 3 > 50 ? "…" : "") : i == 0 ? "Nessun evento registrato." : "";
                }
            });
        }

        static string Hex(string color) => "[" + color.TrimStart('#') + "]";
    }
}
