// Schermi delle stazioni: comandi, assetti e procedure delle postazioni (nucleo, scudi, analisi, fuoco, manovre, rotta, ordini, bacheca).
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
        static void BuildPresets(Kit k)
        {
            k.Section(-4f, "Assetti di bordo", "Regolano tutte le stazioni e lo stato d'allarme.");
            float y = -48f;
            for (int i = 0; i < Stations.Cfg.Presets.Length && i < 5; i++)
            {
                var p = Stations.Cfg.Presets[i];
                k.Button("p|" + i, Kit.L, y, 190f, 26f, p.Name.ToUpperInvariant(), k.accent, cInk, 13);
                k.Text(Kit.L + 204f, y - 6f, Kit.W - 204f, p.Help, 11, cGrey);
                k.Rule(y - 40f);
                y -= 62f;
            }
        }

        // Comandi continui: righe larghe (fino a 4) o righe compatte per i gruppi a bilancio (fino a 6).
        static void BuildControls(Kit k, List<StationControl> list)
        {
            bool compact = list.Count > 4 || list.Any(c => c.Group.Length > 0);
            float y = -4f;
            foreach (var c in list.Take(compact ? 6 : 4))
            {
                var cc = c; float scale = cc.Scale == 0 ? 100f : cc.Scale;
                if (compact)
                {
                    k.Text(Kit.L, y, 196f, cc.Label, 13, cWhite);
                    k.Button("c|" + cc.Id + "|-", 222f, y - 1f, 30f, 20f, "-", cPanel, cWhite, 13);
                    var bar = k.Bipolar(260f, y - 5f, 148f, 12f);
                    k.Button("c|" + cc.Id + "|+", 416f, y - 1f, 30f, 20f, "+", cPanel, cWhite, 13);
                    var val = k.Text(450f, y, 38f, "", 13, k.accent, NGUIText.Alignment.Right);
                    var fx = k.Text(Kit.L, y - 24f, Kit.W, "", 10, cGrey);
                    k.Rule(y - 46f);
                    string sum = cc.Summary.Length > 0 ? cc.Summary : string.Join(", ", cc.Effects.Select(e => Stations.Cfg.StatNames.TryGetValue(e.Stat, out var nn) ? nn : e.Stat));
                    k.pg.Updaters.Add((id, now) =>
                    {
                        float v = Stations.Get(id, cc.Id);
                        bar(v, cc.Min, cc.Max, v >= 0 ? k.accent : cBlue); val.text = v.ToString("+0;-0;0");
                        fx.text = Math.Abs(v) < 0.001f ? Grey + sum + End
                            : (v > 0 ? Good : Bad) + sum + ": " + string.Join(" / ", cc.Effects.Select(e => (e.Percent * v > 0 ? "+" : "") + (e.Percent * v / scale).ToString("0") + "%")) + End;
                    });
                    y -= 62f;
                }
                else
                {
                    k.Text(Kit.L, y, 370f, cc.Label, 14, cWhite);
                    var val = k.Text(Kit.L + 380f, y, 92f, "", 14, k.accent, NGUIText.Alignment.Right);
                    k.Text(Kit.L, y - 20f, Kit.W, cc.Help, 10, cGrey);
                    k.Button("c|" + cc.Id + "|-", Kit.L, y - 40f, 34f, 22f, "-", cPanel, cWhite, 14);
                    var bar = k.Bipolar(Kit.L + 42f, y - 45f, 344f, 12f);
                    k.Button("c|" + cc.Id + "|+", Kit.L + 394f, y - 40f, 34f, 22f, "+", cPanel, cWhite, 14);
                    k.Button("c|" + cc.Id + "|0", Kit.L + 436f, y - 40f, 36f, 22f, "0", cPanel, cGrey, 13);
                    var fx = k.Text(Kit.L, y - 68f, Kit.W, "", 10, cGrey);
                    k.Rule(y - 88f);
                    k.pg.Updaters.Add((id, now) =>
                    {
                        float v = Stations.Get(id, cc.Id);
                        bar(v, cc.Min, cc.Max, v >= 0 ? k.accent : cBlue); val.text = v.ToString("+0;-0;0");
                        fx.text = string.Join("   ", cc.Effects.Select(e => {
                            float f = 1f + e.Percent / 100f * (v / scale); string n = Stations.Cfg.StatNames.TryGetValue(e.Stat, out var nn) ? nn : e.Stat;
                            return Math.Abs(v) < 0.001f ? Grey + n + (e.Percent > 0 ? " (+)" : " (-)") + End : (f >= 1 ? Good : Bad) + n + " " + (f >= 1 ? "+" : "") + ((f - 1) * 100).ToString("0") + "%" + End; }));
                    });
                    y -= 96f;
                }
            }
        }

        static void BuildCore(Kit k)
        {
            var c = Stations.Cfg.Core;
            k.Section(-4f, "Stress del nucleo", "");
            k.Button("core|scram", Kit.L + 352f, -4f, 120f, 22f, "ARRESTO", cBad, cInk, 12);
            var stress = k.Meter(Kit.L, -28f, 400f, 14f); var pct = k.Text(Kit.L + 408f, -25f, 64f, "", 14, cWhite, NGUIText.Alignment.Right);
            var state = k.Text(Kit.L, -48f, Kit.W, "", 11, cWhite);
            k.Rule(-70f);

            k.Section(-80f, "Spurgo del plasma", "Avvia, poi apri le valvole nell'ordine indicato.");
            k.Button("core|vent", Kit.L, -122f, 100f, 24f, "AVVIA", k.accent, cInk, 12);
            for (int i = 0; i < 4; i++) k.Button("core|v|" + "ABCD"[i], Kit.L + 112f + i * 91f, -122f, 85f, 24f, Greek[i], cPanel, cWhite, 12);
            var seq = k.Text(Kit.L, -154f, 330f, "", 12, cWhite); var vstate = k.Text(Kit.L + 336f, -154f, 136f, "", 11, cWhite, NGUIText.Alignment.Right);
            k.Rule(-180f);

            k.Section(-190f, "Riallineamento della matrice", "Premi ALLINEA quando l'indice è nella zona evidenziata.");
            var mark = k.Marker(Kit.L, -238f, Kit.W, 12f, 0.5f - c.AlignWindow / 2, 0.5f + c.AlignWindow / 2);
            k.Button("core|align", Kit.L, -266f, 120f, 24f, "ALLINEA", k.accent, cInk, 12);
            var astate = k.Text(Kit.L + 132f, -270f, 340f, "", 11, cWhite);

            k.pg.Updaters.Add((id, now) =>
            {
                var pg = k.pg; float s = Stations.Get(id, "core_stress"), lockLeft = Stations.Get(id, "core_lock"), align = Stations.Get(id, "core_align");
                var col = s >= c.CriticalAt ? cBad : s >= c.WarnAt ? cWarn : cGood;
                stress(s / 100f, col); pct.text = s.ToString("0") + "%";
                state.text = lockLeft > 0 ? Bad + $"ARRESTO DI SICUREZZA: nucleo bloccato per {lockLeft:0} s" + End
                    : s >= c.CriticalAt ? Bad + $"CRITICO: potenza -{c.CriticalOutputPenalty:0}%. Spurga o stacca il carico." + End
                    : s >= c.WarnAt ? Amber + "SOLLECITATO: il margine termico si sta riducendo." + End : Good + "NOMINALE" + End;
                if (pg.VentOrder.Length > 0)
                {
                    var sb = new StringBuilder();
                    for (int i = 0; i < pg.VentOrder.Length; i++) { string w = Greek[pg.VentOrder[i] - 'A']; sb.Append(i < pg.VentPos ? Good + w + End : i == pg.VentPos ? Amber + w + End : Grey + w + End).Append(i < pg.VentOrder.Length - 1 ? "  >  " : ""); }
                    seq.text = sb.ToString(); vstate.text = Amber + $"{(pg.VentDeadline - now) / 1000.0:0.0} s" + End;
                }
                else { seq.text = Grey + "Sequenza: in attesa" + End; vstate.text = Stations.Cool(id, "vent") > 0 ? Grey + $"pronto tra {Stations.Cool(id, "vent"):0} s" + End : Good + "pronto" + End; }
                mark(AlignPos(s), cWhite);
                astate.text = align > 0 ? Good + $"Matrice allineata: potenza +{c.AlignBonus:0}% per {align:0} s" + End
                    : Stations.Cool(id, "align") > 0 ? Grey + $"Iniettori in assestamento: {Stations.Cool(id, "align"):0} s" + End : Grey + "Matrice non allineata" + End;
            });
        }

        static void BuildShields(Kit k)
        {
            var c = Stations.Cfg.Science;
            k.Section(-4f, "Armonica degli scudi", "Il nemico impara la frequenza. Ruotala in tempo.");
            var eff = k.Meter(Kit.L, -48f, 400f, 14f); var pct = k.Text(Kit.L + 408f, -45f, 64f, "", 14, cWhite, NGUIText.Alignment.Right);
            var state = k.Text(Kit.L, -68f, Kit.W, "", 11, cWhite);
            var bands = new List<(UITexture box, UILabel label)>();
            for (int i = 0; i < 3; i++) bands.Add(k.Button("sci|band|" + (i + 1), Kit.L + i * 160f, -94f, 152f, 24f, "BANDA " + Greek[i], cPanel, cWhite, 12));
            var bstate = k.Text(Kit.L, -124f, Kit.W, "", 11, cWhite);
            k.Rule(-150f);

            k.Section(-160f, "Impulso attivo dei sensori", "Illumina il settore, ma rivela anche la tua nave.");
            k.Button("sci|ping", Kit.L, -204f, 120f, 24f, "IMPULSO", k.accent, cInk, 12);
            var pstate = k.Text(Kit.L + 132f, -208f, 340f, "", 11, cWhite);

            k.pg.Updaters.Add((id, now) =>
            {
                var pg = k.pg; int band = (int)Stations.Get(id, "scx_band"); float e = Stations.Get(id, "scx_eff"), dip = Stations.Get(id, "scx_dip"), ping = Stations.Get(id, "scx_ping");
                for (int i = 0; i < bands.Count; i++) { bool on = band == i + 1; bands[i].box.color = on ? k.accent : cPanel; bands[i].label.color = on ? cInk : cWhite; }
                if (band <= 0) { eff(0f, cGrey); pct.text = "-"; state.text = Grey + "Scudi non modulati: scegli una banda." + End; }
                else
                {
                    eff(e / 100f, e >= 60 ? cGood : e >= 30 ? cWarn : cBad); pct.text = e.ToString("0") + "%";
                    state.text = (e >= 60 ? Good + "Armonica solida" : e >= 30 ? Amber + "Il nemico si sta adattando" : Bad + "Armonica compromessa") + $"   scudi {(e - 50f) / 100f * c.HarmonicSwing:+0;-0;0}%" + End;
                }
                bstate.text = dip > 0 ? Bad + $"Rifasamento in corso: ricarica -{c.RotateDipPercent:0}% per {dip:0} s" + End
                    : Stations.Cool(id, "rot") > 0 ? Grey + $"Emettitori pronti tra {Stations.Cool(id, "rot"):0} s" + End : Good + "Emettitori pronti" + End;
                pstate.text = ping > 0 ? Amber + $"Attivo: {ping:0} s   rilevamento +{c.PingDetection:0}%, firma +{c.PingSignature:0}%" + End
                    : Stations.Cool(id, "ping") > 0 ? Grey + $"Condensatori in carica: {Stations.Cool(id, "ping"):0} s" + End : Good + "Pronto" + End;
            });
        }

        static void BuildAnalysis(Kit k)
        {
            var c = Stations.Cfg.Science;
            k.Section(-4f, "Decrittazione della firma nemica", "Trova i tre simboli. Ogni tentativo dà un indizio.");
            for (int i = 0; i < 4; i++) k.Button("sci|sym|" + "ABCD"[i], Kit.L + i * 91f, -48f, 85f, 24f, Greek[i], cPanel, cWhite, 12);
            k.Button("sci|del", Kit.L + 372f, -48f, 100f, 24f, "CANCELLA", cBad, cInk, 11);
            var entry = k.Text(Kit.L, -80f, Kit.W, "", 12, cWhite);
            k.Rule(-102f);
            var guess = new UILabel[6]; var hint = new UILabel[6];
            for (int i = 0; i < 6; i++)
            {
                k.Text(Kit.L, -110f - i * 22f, 20f, (i + 1).ToString(), 11, cGrey);
                guess[i] = k.Text(Kit.L + 26f, -110f - i * 22f, 220f, "", 11, cWhite);
                hint[i] = k.Text(Kit.L + 252f, -110f - i * 22f, 220f, "", 11, cWhite, NGUIText.Alignment.Right);
            }
            k.Rule(-246f);
            k.Button("sci|new", Kit.L, -256f, 120f, 24f, "NUOVA ANALISI", k.accent, cInk, 11);
            var state = k.Text(Kit.L + 132f, -260f, 340f, "", 11, cWhite);

            k.pg.Updaters.Add((id, now) =>
            {
                var pg = k.pg; float sol = Stations.Get(id, "scx_sol");
                entry.text = pg.DecSecret.Length == 0 ? Grey + "Nessuna analisi in corso." + End
                    : $"Tentativo {pg.DecTries.Count + 1} di {c.DecryptAttempts}:   " + Amber + string.Join("  ", pg.DecInput.Select(Word)) + End;
                for (int i = 0; i < 6; i++)
                {
                    if (i < pg.DecTries.Count) { var parts = pg.DecTries[i].Split('|'); guess[i].text = parts[0]; hint[i].text = parts.Length > 1 ? parts[1] : ""; }
                    else { guess[i].text = ""; hint[i].text = ""; }
                }
                state.text = sol > 0 ? Good + $"Soluzione tattica attiva: {sol:0} s   danno +{c.SolutionDamage:0}%" + End
                    : Stations.Cool(id, "dec") > 0 ? Grey + $"Analizzatore in riavvio: {Stations.Cool(id, "dec"):0} s" + End : Grey + "Nessuna soluzione tattica attiva" + End;
            });
        }

        static void BuildFire(Kit k)
        {
            var w = Stations.Cfg.Weapons;
            k.Section(-4f, "Dottrina di tiro", "La soluzione matura col tempo. Cambiarla la azzera.");
            var docs = new List<(UITexture box, UILabel label)>();
            for (int i = 0; i < 3; i++) docs.Add(k.Button("wep|doc|" + (i + 1), Kit.L + i * 160f, -48f, 152f, 24f, Doctrines[i], cPanel, cWhite, 12));
            var q = k.Meter(Kit.L, -82f, 400f, 14f); var pct = k.Text(Kit.L + 408f, -79f, 64f, "", 14, cWhite, NGUIText.Alignment.Right);
            var dstate = k.Text(Kit.L, -102f, Kit.W, "", 11, cWhite);
            k.Rule(-126f);

            k.Section(-136f, "Puntamento", "Dove concentrare il fuoco delle torrette.");
            var aims = new List<(UITexture box, UILabel label)>();
            for (int i = 0; i < 3; i++) aims.Add(k.Button("wep|aim|" + i, Kit.L + i * 160f, -180f, 152f, 24f, Aims[i], cPanel, cWhite, 12));
            var astate = k.Text(Kit.L, -212f, Kit.W, "", 11, cWhite);

            k.pg.Updaters.Add((id, now) =>
            {
                int doc = (int)Stations.Get(id, "wpx_doc"), aim = (int)Stations.Get(id, "wpx_aim"); float v = Stations.Get(id, "wpx_q");
                for (int i = 0; i < 3; i++) { bool on = doc == i + 1; docs[i].box.color = on ? k.accent : cPanel; docs[i].label.color = on ? cInk : cWhite; }
                for (int i = 0; i < 3; i++) { bool on = aim == i; aims[i].box.color = on ? k.accent : cPanel; aims[i].label.color = on ? cInk : cWhite; }
                if (doc <= 0) { q(0f, cGrey); pct.text = "-"; dstate.text = Grey + "Nessuna dottrina: fuoco a discrezione." + End; }
                else
                {
                    q(v / 100f, v >= 99.5f ? cGood : k.accent); pct.text = v.ToString("0") + "%";
                    dstate.text = Good + (doc == 1 ? $"Danno +{w.PrecisionDamage * v / 100:0}%" : doc == 2 ? $"Carica +{w.RapidCharge * v / 100:0}%" : $"Raffreddamento +{w.SustainCooling * v / 100:0}%   danno -{w.SustainDamagePenalty:0}%") + End;
                }
                astate.text = aim == 1 ? Good + $"Scudi +{w.AimShieldsBonus:0}%" + End + "   " + Bad + $"scafo -{w.AimShieldsHullPenalty:0}%" + End
                    : aim == 2 ? Good + $"Scafo +{w.AimHullBonus:0}%" + End + "   " + Bad + $"scudi -{w.AimHullShieldPenalty:0}%" + End : Grey + "Nessuna preferenza" + End;
            });
        }

        static void BuildCapacitors(Kit k)
        {
            var w = Stations.Cfg.Weapons;
            k.Section(-4f, "Sovraccarico dei condensatori", "Carica e scarica vicino al limite. Oltre, salta tutto.");
            var lvl = k.Meter(Kit.L, -48f, 400f, 14f); k.Box(Kit.L + 400f * w.OverloadAt / w.ChargeMax, -44f, 3f, 22f, cBad);
            var pct = k.Text(Kit.L + 408f, -45f, 64f, "", 14, cWhite, NGUIText.Alignment.Right);
            k.Button("wep|charge", Kit.L, -78f, 120f, 24f, "CARICA", cPanel, cWhite, 12);
            k.Button("wep|fire", Kit.L + 128f, -78f, 120f, 24f, "SCARICA", k.accent, cInk, 12);
            var state = k.Text(Kit.L, -110f, Kit.W, "", 11, cWhite);
            k.Rule(-134f);
            k.Text(Kit.L, -142f, Kit.W, "Ogni scarica riscalda il nucleo: avvisa l'ingegnere.", 10, cGrey);

            k.pg.Updaters.Add((id, now) =>
            {
                var pg = k.pg; float l = ChargeLevel(pg, now), burst = Stations.Get(id, "wpx_burst"), jam = Stations.Get(id, "wpx_jam");
                if (l >= 0) { lvl(Math.Min(l, w.ChargeMax) / w.ChargeMax, l > w.OverloadAt ? cBad : cWarn); pct.text = l.ToString("0") + "%"; } else { lvl(0f, cGrey); pct.text = "-"; }
                state.text = jam > 0 ? Bad + $"CONDENSATORI SALTATI: carica -{w.JamChargePenalty:0}% per {jam:0} s" + End
                    : burst > 0 ? Good + $"Raffica: danno +{Stations.Get(id, "wpx_burstp"):0}% per {burst:0} s" + End
                    : l >= 0 ? Amber + "In carica: scarica prima del segno rosso." + End
                    : Stations.Cool(id, "burst") > 0 ? Grey + $"Condensatori in recupero: {Stations.Cool(id, "burst"):0} s" + End : Good + "Pronto" + End;
            });
        }

        static void BuildManeuvers(Kit k)
        {
            var c = Stations.Cfg.Pilot;
            k.Section(-4f, "Bilanciamento degli ugelli", "Tieni l'indice nella zona centrale: lo sbilancio ruba spinta.");
            var trim = k.Marker(Kit.L, -52f, Kit.W, 12f, 0.42f, 0.58f);
            k.Button("plt|trim|L", Kit.L, -80f, 80f, 24f, "SINISTRA", cPanel, cWhite, 11);
            k.Button("plt|trim|R", Kit.L + 88f, -80f, 80f, 24f, "DESTRA", cPanel, cWhite, 11);
            var tstate = k.Text(Kit.L + 180f, -84f, 292f, "", 11, cWhite);
            k.Rule(-118f);

            k.Section(-128f, "Manovre", "Programmi di volo a tempo, con ricarica.");
            k.Button("plt|evade", Kit.L, -172f, 152f, 24f, "EVASIVA", k.accent, cInk, 12);
            k.Button("plt|burn", Kit.L + 160f, -172f, 152f, 24f, "SPINTA", cWarn, cInk, 12);
            var drift = k.Button("plt|drift", Kit.L + 320f, -172f, 152f, 24f, "DERIVA", cPanel, cWhite, 12);
            var es = k.Text(Kit.L, -202f, 152f, "", 10, cGrey, NGUIText.Alignment.Center); var bs = k.Text(Kit.L + 160f, -202f, 152f, "", 10, cGrey, NGUIText.Alignment.Center);
            var ds = k.Text(Kit.L + 320f, -202f, 152f, "", 10, cGrey, NGUIText.Alignment.Center);
            var mstate = k.Text(Kit.L, -226f, Kit.W, "", 11, cWhite);

            k.pg.Updaters.Add((id, now) =>
            {
                var pg = k.pg; float tr = Stations.Get(id, "plx_trim"), off = Math.Abs(tr) / 100f, evade = Stations.Get(id, "plx_evade"), burn = Stations.Get(id, "plx_burn"); bool dr = Stations.Get(id, "plx_drift") > 0;
                float p = c.TrimBonus - (c.TrimBonus + c.TrimPenalty) * off;
                trim(0.5f + tr / 200f, off < 0.16f ? cGood : off < 0.5f ? cWarn : cBad);
                tstate.text = (p >= 0 ? Good : Bad) + $"Spinta {p:+0;-0;0}%" + End + Grey + (off < 0.16f ? "   ugelli in asse" : "   ugelli sbilanciati") + End;
                drift.box.color = dr ? k.accent : cPanel; drift.label.color = dr ? cInk : cWhite;
                es.text = evade > 0 ? Amber + $"attiva {evade:0} s" + End : Stations.Cool(id, "evade") > 0 ? $"pronta tra {Stations.Cool(id, "evade"):0} s" : Good + "pronta" + End;
                bs.text = burn > 0 ? Amber + $"attiva {burn:0} s" + End : Stations.Cool(id, "burn") > 0 ? $"pronta tra {Stations.Cool(id, "burn"):0} s" : Good + "pronta" + End;
                ds.text = dr ? Blue + "inserita" + End : "disinserita";
                mstate.text = evade > 0 ? Amber + $"Evasiva: manovra +{c.EvadeManeuver:0}%, danno -{c.EvadeDamagePenalty:0}%" + End
                    : burn > 0 ? Amber + $"Spinta d'emergenza: spinta +{c.BurnThrust:0}%, firma +{c.BurnSignature:0}%" + End
                    : dr ? Blue + $"Deriva: spinta -{c.DriftThrustPenalty:0}%, firma -{c.DriftSignatureCut:0}%" + End : "";
            });
        }

        static void BuildRoute(Kit k)
        {
            var c = Stations.Cfg.Pilot;
            k.Section(-4f, "Calcolo di rotta", "Ferma i tre assi nella zona evidenziata, uno alla volta.");
            string[] ax = { "X", "Y", "Z" }; var marks = new Action<float, Color>[3];
            for (int i = 0; i < 3; i++) { k.Text(Kit.L, -50f - i * 28f, 18f, ax[i], 13, k.accent); marks[i] = k.Marker(Kit.L + 26f, -52f - i * 28f, Kit.W - 26f, 12f, 0.42f, 0.58f); }
            k.Button("plt|route|start", Kit.L, -138f, 120f, 24f, "AVVIA", cPanel, cWhite, 12);
            k.Button("plt|route|stop", Kit.L + 128f, -138f, 120f, 24f, "FERMA", k.accent, cInk, 12);
            var state = k.Text(Kit.L + 260f, -142f, 212f, "", 11, cWhite, NGUIText.Alignment.Right);
            k.Rule(-172f);
            var result = k.Text(Kit.L, -182f, Kit.W, "", 11, cWhite);

            k.pg.Updaters.Add((id, now) =>
            {
                var pg = k.pg;
                for (int i = 0; i < 3; i++)
                {
                    if (pg.RouteAxis < 0) marks[i](pg.RouteShown ? 0.5f + pg.RouteErr[i] : -1f, Math.Abs(pg.RouteErr[i]) <= 0.08f ? cGood : cBad);
                    else if (i < pg.RouteAxis) marks[i](0.5f + pg.RouteErr[i], Math.Abs(pg.RouteErr[i]) <= 0.08f ? cGood : cBad);
                    else if (i == pg.RouteAxis) marks[i](AxisPos(pg, now), cWhite);
                    else marks[i](-1f, cWhite);
                }
                float route = Stations.Get(id, "plx_route"), q = Stations.Get(id, "plx_routeq");
                state.text = pg.RouteAxis >= 0 ? Amber + $"Asse {ax[pg.RouteAxis]} in movimento" + End
                    : Stations.Cool(id, "route") > 0 ? Grey + $"Ricalcolo: {Stations.Cool(id, "route"):0} s" + End : Good + "Pronto" + End;
                result.text = route > 0 ? Good + $"Rotta al {q:0}%: carica +{c.RouteCharge * q / 100:0}%, raggio +{c.RouteRange * q / 100:0}% per {route:0} s" + End : Grey + "Nessuna rotta calcolata" + End;
            });
        }

        static void BuildOrders(Kit k)
        {
            var c = Stations.Cfg.Captain;
            k.Section(-4f, "Iniziativa di comando", "Cresce con i successi dell'equipaggio. Gli ordini la consumano.");
            var ini = k.Meter(Kit.L, -48f, 400f, 14f); var val = k.Text(Kit.L + 408f, -45f, 64f, "", 14, cWhite, NGUIText.Alignment.Right);
            k.Rule(-74f);
            k.Section(-84f, "Ordini di plancia", "");
            var ords = new List<(UITexture box, UILabel label)>();
            for (int i = 0; i < 4; i++) ords.Add(k.Button("cap|order|" + (i + 1), Kit.L + i * 95f, -108f, 89f, 24f, Orders[i], cPanel, cWhite, 11));
            k.Button("cap|order|0", Kit.L + 380f, -108f, 92f, 24f, "REVOCA", cBad, cInk, 11);
            var ostate = k.Text(Kit.L, -140f, Kit.W, "", 11, cWhite);
            k.Rule(-164f);
            k.Section(-174f, "Interventi", $"Costano {c.InterventionCost:0} di iniziativa ciascuno.");
            string[] ids = { "energy", "fire", "shields" }, names = { "ENERGIA", "FUOCO", "SCUDI" }, what = { "raffredda il nucleo", "soluzione di tiro piena", "ripristina l'armonica" };
            for (int i = 0; i < 3; i++)
            {
                k.Button("cap|int|" + ids[i], Kit.L + i * 160f, -218f, 152f, 24f, names[i], k.accent, cInk, 12);
                k.Text(Kit.L + i * 160f, -248f, 152f, what[i], 10, cGrey, NGUIText.Alignment.Center);
            }
            k.Rule(-270f);
            k.Section(-280f, "Chiamare il bersaglio", "");
            var tgtName = k.Text(Kit.L + 200f, -280f, Kit.W - 200f, "", 11, cWhite, NGUIText.Alignment.Right);
            k.Button("cap|hail|notizie", Kit.L, -306f, 230f, 24f, "CHIEDERE NOTIZIE", k.accent, cInk, 11);
            k.Button("cap|hail|resa", Kit.L + 242f, -306f, 230f, 24f, "INTIMARE LA RESA", cBad, cInk, 11);
            var hailOut = k.Text(Kit.L, -338f, Kit.W, "", 10, cGrey); var hailOut2 = k.Text(Kit.L, -352f, Kit.W, "", 10, cGrey);
            k.Button("cap|board|abborda", Kit.L, -368f, 150f, 20f, "ABBORDAGGIO", cBad, cInk, 10); k.Button("cap|board|rientro", Kit.L + 156f, -368f, 104f, 20f, "RIENTRO", cPanel, cWhite, 10);
            var bstat = k.Text(Kit.L + 268f, -370f, Kit.W - 268f, "", 9, cGrey);

            k.pg.Updaters.Add((id, now) =>
            {
                PLShipInfoBase tg = null; try { tg = Stations.MyShip?.TargetShip; if (tg != null && tg.HasBeenDestroyed) tg = null; } catch { }
                tgtName.text = tg == null ? Grey + "nessun bersaglio" + End : (string)tg.ShipName + (Talents.Line(tg) is { Length: > 0 } cl ? Grey + " · " + cl + End : "");
                bstat.text = GalaxyView.Current?.boardStatus ?? "";
                var (h1, h2) = TwoLines(Hail.Last.Length > 0 ? Hail.Last : "Agganciate una nave e chiamatela: notizie dalle navi amiche, la resa da quelle nemiche malridotte.", 78); hailOut.text = h1; hailOut2.text = h2;
                float v = Stations.Get(id, "cpx_ini"); if (v <= 0) v = c.Start; int dir = (int)Stations.Get(id, "cpx_dir"); float tired = Stations.Get(id, "cpx_tired");
                ini(v / 100f, v >= c.InterventionCost ? cGood : cWarn); val.text = v.ToString("0");
                for (int i = 0; i < 4; i++) { bool on = dir == i + 1; ords[i].box.color = on ? k.accent : cPanel; ords[i].label.color = on ? cInk : cWhite; }
                ostate.text = tired > 0 ? Bad + $"Equipaggio affaticato: nessun ordine per {tired:0} s" + End
                    : dir == 1 ? Blue + $"Battaglia: danno +{c.BattleDamage:0}%, scudi +{c.BattleShields:0}%" + End
                    : dir == 2 ? Blue + $"Danni: corazza +{c.RepairArmor:0}%, ricarica scudi +{c.RepairRecharge:0}%" + End
                    : dir == 3 ? Blue + $"Regime: potenza +{c.EfficiencyOutput:0}%, il nucleo si raffredda prima" + End
                    : dir == 4 ? Blue + $"Silenzio: firma -{c.SilenceSignature:0}%, rilevamento +{c.SilenceDetection:0}%" + End : Grey + "Nessun ordine in vigore" + End;
            });
        }

        static void BuildBoard(Kit k)
        {
            k.Section(-4f, "Quadro di situazione", "");
            string[] rows = { "ALLARME", "COMANDO", "INGEGNERIA", "SCIENZA", "ARMI", "PILOTA" }; int[] acc = { 0, 0, 4, 2, 3, 1 };
            var main = new UILabel[rows.Length]; var detail = new UILabel[rows.Length]; var who = new UILabel[rows.Length]; int[] clsOf = { -1, 0, 4, 2, 3, 1 };
            for (int i = 0; i < rows.Length; i++)
            {
                float y = -32f - i * 58f;
                k.Box(Kit.L, y, 4f, 44f, Accent[acc[i]]);
                k.Text(Kit.L + 12f, y, 110f, rows[i], 12, Accent[acc[i]]);
                if (i > 0) who[i] = k.Text(Kit.L + 12f, y - 22f, 116f, "", 9, cGrey);
                main[i] = k.Text(Kit.L + 130f, y, 342f, "", 12, cWhite);
                detail[i] = k.Text(Kit.L + 130f, y - 22f, 342f, "", 10, cGrey);
                k.Rule(y - 50f);
            }
            k.pg.Updaters.Add((id, now) =>
            {
                var c = Stations.Cfg.Captain; var co = Stations.Cfg.Core; float G(string key) => Stations.Get(id, key);
                string Left(string key) => G(key) > 0 ? G(key).ToString("0") + " s" : "-";
                var mine = Stations.MyShip; int alert = mine != null ? mine.m_AlertLevel : 0;
                float ini = G("cpx_ini"); if (ini <= 0) ini = c.Start; int dir = (int)G("cpx_dir"); float stress = G("core_stress");
                int band = (int)G("scx_band"), doc = (int)G("wpx_doc"), aim = (int)G("wpx_aim");
                var crew = GalaxyView.Current?.crew; for (int r = 1; r < rows.Length; r++) { string s = crew != null && clsOf[r] < crew.Count ? crew[clsOf[r]] : ""; who[r].text = s.Contains("infermeria") ? Bad + s + End : s; }
                main[0].text = alert >= 2 ? Bad + "ROSSO" + End : alert == 1 ? Amber + "GIALLO" + End : Good + "VERDE" + End;
                int ph = Math.Clamp((int)G("drx_phase"), 0, 3); float tens = G("drx_t");
                string env = Environments.Here;
                detail[0].text = (Director.Cfg.Enabled ? $"Situazione {Director.PhaseNames[ph].ToLowerInvariant()}   tensione {(tens >= 55 ? Bad : tens >= 22 ? Amber : Good)}{tens:0}{End}   potenza {G("drx_pow"):0.0}" : "") + (env.Length > 0 ? "   " + Blue + env + End : "") + (Boarding.Short() is { Length: > 0 } bo ? "   " + bo : "") + (Traffic.Short() is { Length: > 0 } tr ? "   " + (tr.Contains("SOS") ? Amber : Grey) + tr + End : "") + "   " + Grey + Rules.Name(GalaxyView.Current?.rules ?? "frontiera") + End;
                main[1].text = "Iniziativa " + ini.ToString("0"); string voc = Calling.Label(); detail[1].text = "Ordine: " + (dir > 0 ? Orders[dir - 1] : "nessuno") + (G("cpx_tired") > 0 ? "   equipaggio affaticato" : "") + (voc.Length > 0 ? "   " + Amber + voc + End : "");
                main[2].text = "Nucleo " + (stress >= co.CriticalAt ? Bad : stress >= co.WarnAt ? Amber : Good) + stress.ToString("0") + "%" + End + (G("core_lock") > 0 ? Bad + "   ARRESTO " + Left("core_lock") + End : "");
                detail[2].text = $"Sovralimentazione {G("eng_overdrive"):0}   rete EPS {Stations.Cfg.Controls.Where(x => x.Group == "eps").Sum(x => Math.Max(0f, G(x.Id))):0} tacche   allineamento {Left("core_align")}   sistemi guasti {Stations.SysIds.Count(x => G("dmx_" + x) >= 25f)}";
                main[3].text = "Armonica " + (band > 0 ? Greek[Math.Clamp(band - 1, 0, 2)] + " " + G("scx_eff").ToString("0") + "%" : Grey + "spenta" + End);
                detail[3].text = "Soluzione tattica " + Left("scx_sol") + "   impulso " + Left("scx_ping") + "   scansione " + G("scx_scan").ToString("0") + "%";
                main[4].text = "Dottrina " + (doc > 0 ? Doctrines[doc - 1] + " " + G("wpx_q").ToString("0") + "%" : Grey + "nessuna" + End);
                detail[4].text = "Mira " + Aims[Math.Clamp(aim, 0, 2)].ToLowerInvariant() + "   raffica " + Left("wpx_burst") + (G("wpx_sub") > 0 ? "   bersaglio " + Stations.SysNames[Math.Clamp((int)G("wpx_sub") - 1, 0, 5)].ToLowerInvariant() : "") + (G("wpx_jam") > 0 ? "   condensatori saltati" : "");
                main[5].text = $"Ugelli {G("plx_trim"):+0;-0;0}"; detail[5].text = "Evasiva " + Left("plx_evade") + "   spinta " + Left("plx_burn") + "   rotta " + (G("plx_route") > 0 ? G("plx_routeq").ToString("0") + "%" : "-") + (G("plx_band") > 0 ? "   fascia " + Stations.BandNames[Math.Clamp((int)G("plx_band") - 1, 0, 2)].ToLowerInvariant() + " " + G("plx_pos").ToString("0") + "%" : "");
            });
        }
    }
}
