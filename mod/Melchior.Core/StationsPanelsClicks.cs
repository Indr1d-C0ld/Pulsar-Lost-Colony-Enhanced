// Schermi delle stazioni: che cosa succede quando si preme un pulsante, e gli agganci al gioco.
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
        static void ContractsClick(PanelPage pg, string[] a)
        {
            if (a[2] == "abbandona")
            {
                if (!Stations.CanEdit(0)) { Say(pg, "Solo il capitano rinuncia a un contratto."); return; }
                long now = clock.ElapsedMilliseconds;
                if (pg.WorkArmed != a[2] || now > pg.WorkArmedUntil) { pg.WorkArmed = a[2]; pg.WorkArmedUntil = now + 4000; Say(pg, "Rinunciare costa fiducia e morale: premi di nuovo per confermare."); return; }
                pg.WorkArmed = ""; Contracts.Request(a[2], 0); Say(pg, "Rinuncia inviata al committente..."); return;
            }
            int i = int.Parse(a[3]); var board = Contracts.Board; if (i >= board.Count) return;
            if (a[2] == "accetta" && !Stations.CanEdit(0)) { Say(pg, "Solo il capitano firma i contratti."); return; }
            Contracts.Request(a[2], board[i].id); Say(pg, a[2] == "accetta" ? "Contratto in firma..." : "Offerta rifiutata.");
        }

        static void WorkshopClick(PanelPage pg, string[] a)
        {
            long now = clock.ElapsedMilliseconds;
            switch (a[2])
            {
                case "sel": { int i = int.Parse(a[3]); if (i < pg.WorkRows.Count && pg.WorkRows[i] >= 0) { pg.WorkSel = pg.WorkRows[i]; pg.WorkArmed = ""; } return; }
                case "prev": pg.WorkPage--; return;
                case "next": pg.WorkPage++; return;
                case "smonta": case "potenzia":
                    if (pg.WorkSel < 0) { Say(pg, "Scegli prima un pezzo della stiva."); return; }
                    if (pg.WorkArmed != a[2] || now > pg.WorkArmedUntil) { pg.WorkArmed = a[2]; pg.WorkArmedUntil = now + 4000; Say(pg, "Premi di nuovo per confermare."); return; }
                    pg.WorkArmed = ""; Loot.Request(a[2], pg.WorkSel); pg.WorkSel = -1; return;
            }
        }

        static void DamageClick(PanelPage pg, string[] a, int id)
        {
            var c = Stations.Cfg.Damage; long now = clock.ElapsedMilliseconds;
            if (a[2] == "team")
            {
                string key = "dmx_t" + a[3]; int sys = int.Parse(a[4]);
                Stations.Set(id, key, (int)Stations.Get(id, key) == sys ? 0 : sys); return;
            }
            if (a[2] == "bypass")
            {
                if (Stations.Cool(id, "byp") > 0) { Say(pg, "Condotti ancora caldi."); return; }
                if (Stations.Get(id, "core_lock") > 0) { Say(pg, "Nucleo in arresto di sicurezza."); return; }
                int worst = -1; float max = 0f;
                for (int i = 0; i < Stations.SysIds.Length; i++) { float d = Stations.Get(id, "dmx_" + Stations.SysIds[i]); if (d > max) { max = d; worst = i; } }
                if (worst < 0) { Say(pg, "Nessun sistema danneggiato."); return; }
                Stations.StartCool(id, "byp", c.BypassCooldown);
                Stations.Set(id, "dmx_bypsys", worst + 1); Stations.Set(id, "dmx_byp", c.BypassSeconds);
                Stations.Set(id, "core_stress", Math.Min(100f, Stations.Get(id, "core_stress") + c.BypassStress));
                Service.Add("ingegneria.derivazioni", 1); Stations.LogEvent(id, "Ingegneria: derivazione d'emergenza su " + Stations.SysNames[worst].ToLowerInvariant());
                Say(pg, Stations.SysNames[worst] + " in derivazione.");
            }
        }

        static void CoreClick(PanelPage pg, string[] a, int id)
        {
            var k = Stations.Cfg.Core; long now = clock.ElapsedMilliseconds; float stress = Stations.Get(id, "core_stress");
            if (a[2] == "scram")
            {
                Stations.Set(id, "eng_overdrive", 0);
                foreach (var c in Stations.Cfg.Controls.Where(c => c.Group == "eps")) Stations.Set(id, c.Id, 0);
                Say(pg, "Carico staccato dal nucleo."); return;
            }
            if (a[2] == "vent")
            {
                if (pg.VentOrder.Length > 0) { Say(pg, "Spurgo già in corso."); return; }
                if (Stations.Cool(id, "vent") > 0) { Say(pg, "Condotti ancora caldi."); return; }
                var v = new List<char> { 'A', 'B', 'C', 'D' }; var sb = new StringBuilder();
                while (v.Count > 0) { int i = rng.Next(v.Count); sb.Append(v[i]); v.RemoveAt(i); }
                pg.VentOrder = sb.ToString(); pg.VentPos = 0; pg.VentDeadline = now + k.VentSeconds * 1000L; return;
            }
            if (a[2] == "v")
            {
                if (pg.VentOrder.Length == 0) { Say(pg, "Avvia prima lo spurgo."); return; }
                if (pg.VentOrder[pg.VentPos] == a[3][0])
                {
                    if (++pg.VentPos < pg.VentOrder.Length) return;
                    pg.VentOrder = ""; Stations.StartCool(id, "vent", k.VentCooldown);
                    Stations.Set(id, "core_stress", Math.Max(0f, stress - k.VentRelief)); Service.Add("ingegneria.spurghi", 1); Stations.Initiative(id, k.VentRelief > 0 ? Stations.Cfg.Captain.GainPerSuccess : 0); Stations.LogEvent(id, "Ingegneria: spurgo del plasma riuscito"); Say(pg, "Spurgo riuscito: stress ridotto.");
                }
                else { pg.VentOrder = ""; Stations.StartCool(id, "vent", k.VentCooldown); Stations.Set(id, "core_stress", Math.Min(100f, stress + k.VentFailPenalty)); Say(pg, "Valvola sbagliata: spurgo fallito."); }
                return;
            }
            if (a[2] == "align")
            {
                if (Stations.Cool(id, "align") > 0) { Say(pg, "Iniettori in assestamento."); return; }
                if (Stations.Get(id, "core_lock") > 0) { Say(pg, "Nucleo in arresto di sicurezza."); return; }
                Stations.StartCool(id, "align", k.AlignCooldown);
                if (Math.Abs(AlignPos(stress) - 0.5f) <= k.AlignWindow / 2)
                { Stations.Set(id, "core_align", k.AlignSeconds); Service.Add("ingegneria.allineamenti", 1); Stations.Initiative(id, Stations.Cfg.Captain.GainPerSuccess); Stations.LogEvent(id, "Ingegneria: matrice allineata"); Say(pg, "Matrice allineata."); }
                else { Stations.Set(id, "core_stress", Math.Min(100f, stress + k.AlignFailPenalty)); Say(pg, "Allineamento mancato: il nucleo ne risente."); }
            }
        }

        static void SciClick(PanelPage pg, string[] a, int id)
        {
            var k = Stations.Cfg.Science; long now = clock.ElapsedMilliseconds;
            if (a[2] == "band")
            {
                int band = int.Parse(a[3]);
                if (Stations.Cool(id, "rot") > 0) { Say(pg, "Emettitori ancora in rifasamento."); return; }
                if ((int)Stations.Get(id, "scx_band") == band) { Say(pg, "È già la banda attiva: scegline un'altra."); return; }
                Stations.StartCool(id, "rot", k.RotateCooldown);
                Stations.Set(id, "scx_band", band); Stations.Set(id, "scx_eff", 100); Stations.Set(id, "scx_dip", k.RotateDipSeconds);
                Service.Add("scienza.rotazioni", 1); Stations.LogEvent(id, "Scienza: armonica sulla banda " + Greek[band - 1].ToLowerInvariant()); Say(pg, "Frequenza ruotata su " + Greek[band - 1] + "."); return;
            }
            if (a[2] == "scan") { bool on = Stations.Get(id, "scx_scanon") > 0; Stations.Set(id, "scx_scanon", on ? 0 : 1); Say(pg, on ? "Scansione sospesa." : "Scansione avviata."); return; }
            if (a[2] == "ping")
            {
                if (Stations.Cool(id, "ping") > 0) { Say(pg, "Condensatori ancora in carica."); return; }
                Stations.StartCool(id, "ping", k.PingCooldown); Stations.Set(id, "scx_ping", k.PingSeconds); Service.Add("scienza.impulsi", 1); Say(pg, "Impulso emesso."); return;
            }
            if (a[2] == "new")
            {
                if (Stations.Cool(id, "dec") > 0) { Say(pg, "Analizzatore in riavvio."); return; }
                var sb = new StringBuilder(); for (int i = 0; i < 3; i++) sb.Append("ABCD"[rng.Next(4)]);
                pg.DecSecret = sb.ToString(); pg.DecInput = ""; pg.DecTries.Clear(); return;
            }
            if (pg.DecSecret.Length == 0) { Say(pg, "Avvia prima una nuova analisi."); return; }
            if (a[2] == "del") { if (pg.DecInput.Length > 0) pg.DecInput = pg.DecInput[..^1]; return; }
            if (a[2] == "sym")
            {
                pg.DecInput += a[3][0];
                if (pg.DecInput.Length < 3) return;
                // giusti al posto giusto, poi giusti fuori posto
                string g = pg.DecInput, sec = pg.DecSecret; int exact = 0, near = 0; var restS = new List<char>(); var restG = new List<char>();
                for (int i = 0; i < 3; i++) { if (g[i] == sec[i]) exact++; else { restS.Add(sec[i]); restG.Add(g[i]); } }
                foreach (var c in restG) if (restS.Remove(c)) near++;
                pg.DecTries.Add(string.Join("  ", g.Select(Word)) + "|" + (exact == 3 ? Good + "sequenza trovata" + End : Good + exact + " a posto" + End + "   " + Amber + near + " fuori posto" + End));
                pg.DecInput = "";
                if (exact == 3)
                { pg.DecSecret = ""; Stations.StartCool(id, "dec", k.DecryptCooldown); Stations.Set(id, "scx_sol", k.SolutionSeconds); Service.Add("scienza.decrittazioni", 1); Stations.Initiative(id, Stations.Cfg.Captain.GainPerSuccess * 2); Stations.LogEvent(id, "Scienza: firma nemica decrittata"); Say(pg, "Firma decrittata: soluzione tattica alle armi."); }
                else if (pg.DecTries.Count >= k.DecryptAttempts)
                { Say(pg, "Analisi fallita: la sequenza era " + string.Join(" ", sec.Select(Word)) + "."); pg.DecSecret = ""; Stations.StartCool(id, "dec", k.DecryptCooldown); }
            }
        }

        static void WepClick(PanelPage pg, string[] a, int id)
        {
            var w = Stations.Cfg.Weapons; long now = clock.ElapsedMilliseconds;
            if (a[2] == "doc")
            {
                int doc = int.Parse(a[3]);
                if ((int)Stations.Get(id, "wpx_doc") == doc) { Say(pg, "È già la dottrina in uso."); return; }
                Stations.Set(id, "wpx_doc", doc); Stations.Set(id, "wpx_q", 0); Say(pg, "Nuova dottrina: la soluzione riparte da zero."); return;
            }
            if (a[2] == "aim") { Stations.Set(id, "wpx_aim", int.Parse(a[3])); return; }
            if (a[2] == "sub")
            {
                int sub = int.Parse(a[3]);
                if (sub > 0 && (Stations.Get(id, "scx_tgt") <= 0 || Stations.Get(id, "scx_scan") < Stations.Cfg.Sensors.SubsystemAt)) { Say(pg, "Serve prima la scansione del bersaglio dalla Scienza."); return; }
                Stations.Set(id, "wpx_sub", sub); if (sub > 0) Stations.LogEvent(id, "Armi: fuoco mirato su " + Stations.SysNames[sub - 1].ToLowerInvariant()); return;
            }
            if (a[2] == "charge")
            {
                if (pg.ChargeStart >= 0) { Say(pg, "Carica già in corso."); return; }
                if (Stations.Get(id, "wpx_jam") > 0) { Say(pg, "Condensatori fuori uso."); return; }
                if (Stations.Cool(id, "burst") > 0) { Say(pg, "Condensatori in recupero."); return; }
                pg.ChargeStart = now; return;
            }
            if (a[2] == "fire")
            {
                float lvl = ChargeLevel(pg, now);
                if (lvl < 0) { Say(pg, "Niente da scaricare: avvia la carica."); return; }
                if (lvl > w.OverloadAt + Loot.Bonus(id, "overload_margin")) { Overload(pg, id, now); return; }
                pg.ChargeStart = -1; Stations.StartCool(id, "burst", w.BurstCooldown);
                float pct = (float)Math.Round(w.BurstMaxDamage * lvl / 100f * (1f + Loot.Bonus(id, "burst_damage")));
                Stations.Set(id, "wpx_burstp", pct); Stations.Set(id, "wpx_burst", w.BurstSeconds);
                Stations.Set(id, "core_stress", Math.Min(100f, Stations.Get(id, "core_stress") + w.CoreStressPerBurst * lvl / 100f));
                Service.Add("armi.raffiche", 1); if (lvl >= 80f) Stations.Initiative(id, Stations.Cfg.Captain.GainPerSuccess); Stations.LogEvent(id, $"Armi: raffica al {lvl:0}%"); Say(pg, $"Raffica al {lvl:0}%: danno +{pct:0}%.");
            }
        }

        static void PilotClick(PanelPage pg, string[] a, int id)
        {
            var k = Stations.Cfg.Pilot; long now = clock.ElapsedMilliseconds;
            if (a[2] == "trim") { float tr = Stations.Get(id, "plx_trim") + (a[3] == "L" ? -k.TrimStep : k.TrimStep); Stations.Set(id, "plx_trim", Math.Clamp(Math.Abs(tr) < 0.01f ? 0.01f : tr, -100f, 100f)); return; }
            if (a[2] == "evade")
            {
                if (Stations.Cool(id, "evade") > 0) { Say(pg, "Manovra evasiva in ricarica."); return; }
                Stations.StartCool(id, "evade", k.EvadeCooldown * (1f - Math.Clamp(Loot.Bonus(id, "evade_cooldown"), 0f, 0.7f))); Stations.Set(id, "plx_evade", k.EvadeSeconds); Service.Add("pilota.manovre", 1); Stations.LogEvent(id, "Pilota: manovra evasiva"); Say(pg, "Manovra evasiva!"); return;
            }
            if (a[2] == "burn")
            {
                if (Stations.Cool(id, "burn") > 0) { Say(pg, "Spinta d'emergenza in ricarica."); return; }
                if (Stations.Get(id, "core_lock") > 0) { Say(pg, "Nucleo in arresto di sicurezza."); return; }
                Stations.StartCool(id, "burn", k.BurnCooldown); Stations.Set(id, "plx_burn", k.BurnSeconds);
                Stations.Set(id, "core_stress", Math.Min(100f, Stations.Get(id, "core_stress") + k.BurnCoreStress));
                Service.Add("pilota.manovre", 1); Say(pg, "Spinta d'emergenza: il nucleo si scalda."); return;
            }
            if (a[2] == "band")
            {
                int band = int.Parse(a[3]); bool same = (int)Stations.Get(id, "plx_band") == band;
                Stations.Set(id, "plx_pos", 0); Stations.Set(id, "plx_band", same ? 0 : band);
                Say(pg, same ? "Fascia d'ingaggio annullata." : "Fascia d'ingaggio: " + Stations.BandNames[band - 1].ToLowerInvariant() + "."); return;
            }
            if (a[2] == "drift") { bool on = Stations.Get(id, "plx_drift") > 0; Stations.Set(id, "plx_drift", on ? 0 : 1); Say(pg, on ? "Motori a regime." : "Deriva silenziosa."); return; }
            if (a[2] == "route")
            {
                if (a[3] == "start")
                {
                    if (pg.RouteAxis >= 0) { Say(pg, "Calcolo già in corso."); return; }
                    if (Stations.Cool(id, "route") > 0) { Say(pg, "Navigatore in ricalcolo."); return; }
                    pg.RouteAxis = 0; pg.RouteAxisStart = now; pg.RouteShown = false; return;
                }
                if (pg.RouteAxis < 0) { Say(pg, "Avvia prima il calcolo."); return; }
                pg.RouteErr[pg.RouteAxis] = AxisPos(pg, now) - 0.5f;
                if (++pg.RouteAxis < 3) { pg.RouteAxisStart = now; return; }
                float avg = (Math.Abs(pg.RouteErr[0]) + Math.Abs(pg.RouteErr[1]) + Math.Abs(pg.RouteErr[2])) / 3f;
                float q = (float)Math.Round(Math.Clamp(100f * (1f - (avg - 0.03f) * 2.6f), 0f, 100f));
                pg.RouteAxis = -1; pg.RouteShown = true; Stations.StartCool(id, "route", k.RouteCooldown);
                if (q >= 1f) { Stations.Set(id, "plx_routeq", q); Stations.Set(id, "plx_route", k.RouteSeconds); Service.Add("pilota.rotte", 1); if (q >= 50f) Stations.Initiative(id, Stations.Cfg.Captain.GainPerSuccess); Stations.LogEvent(id, $"Pilota: rotta calcolata al {q:0}%"); Say(pg, $"Rotta calcolata al {q:0}%."); }
                else Say(pg, "Calcolo fallito: assi fuori tolleranza.");
            }
        }

        static void CaptainClick(PanelPage pg, string[] a, int id)
        {
            var c = Stations.Cfg.Captain; float ini = Stations.Get(id, "cpx_ini"); if (ini <= 0) { ini = c.Start; Stations.Set(id, "cpx_ini", ini); }
            if (a[2] == "hail") { Hail.Request(a[3]); Say(pg, "Chiamata in corso..."); return; }
            if (a[2] == "board") { Boarding.Request(a[3]); Say(pg, a[3] == "abborda" ? "Squadra al teletrasporto..." : "Richiamo della squadra..."); return; }
            if (a[2] == "order")
            {
                int dir = int.Parse(a[3]);
                if (dir == 0) { Stations.Set(id, "cpx_dir", 0); Say(pg, "Ordine revocato."); return; }
                if (Stations.Get(id, "cpx_tired") > 0) { Say(pg, "Equipaggio affaticato: lascialo respirare."); return; }
                if (ini < 5f) { Say(pg, "Iniziativa insufficiente."); return; }
                Stations.Set(id, "cpx_dir", dir); Service.Add("comando.ordini", 1); Stations.LogEvent(id, "Capitano: ordine " + Orders[dir - 1].ToLowerInvariant()); Say(pg, "Ordine impartito: " + Orders[dir - 1] + "."); return;
            }
            if (a[2] == "proto")
            {
                int bit = 1 << int.Parse(a[3]), pr = (int)Stations.Get(id, "cpx_proto");
                if ((pr & bit) == 0 && Stations.Bits(pr) >= Stations.Cfg.Protocols.MaxActive) { Say(pg, "Troppi protocolli in vigore: revocane uno."); return; }
                pr ^= bit; Stations.Set(id, "cpx_proto", pr);
                string pn = Stations.ProtocolNames[int.Parse(a[3])].ToLowerInvariant();
                Stations.LogEvent(id, "Capitano: protocollo " + pn + ((pr & bit) != 0 ? " in vigore" : " revocato")); Say(pg, (pr & bit) != 0 ? "Protocollo in vigore." : "Protocollo revocato."); return;
            }
            if (a[2] == "int")
            {
                if (ini < c.InterventionCost) { Say(pg, "Iniziativa insufficiente per un intervento."); return; }
                if (a[3] == "energy") { Stations.Set(id, "core_stress", Math.Max(0f, Stations.Get(id, "core_stress") - c.EmergencyRelief)); Say(pg, "Energia d'emergenza: il nucleo respira."); }
                else if (a[3] == "fire") { if (Stations.Get(id, "wpx_doc") <= 0) { Say(pg, "Le armi non hanno una dottrina attiva."); return; } Stations.Set(id, "wpx_q", 100); Say(pg, "Fuoco a volontà: soluzione di tiro completa."); }
                else if (a[3] == "shields") { if (Stations.Get(id, "scx_band") <= 0) { Say(pg, "La scienza non ha un'armonica attiva."); return; } Stations.Set(id, "scx_eff", 100); Say(pg, "Scudi al massimo: armonica ripristinata."); }
                Stations.Set(id, "cpx_ini", Math.Max(0.01f, ini - c.InterventionCost)); Service.Add("comando.interventi", 1);
            }
        }

        // Restituisce true se il clic era nostro (o va inghiottito perché la pagina copre lo schermo).
        public static bool Click(PLUIScreen sc, UIWidget b)
        {
            var pg = Of(sc); if (pg == null || b == null) return false;
            string n = b.name;
            if (n == null || !n.StartsWith(Prefix)) return pg.Open; // pagina aperta: i comandi sottostanti non rispondono
            var a = n.Split('|');
            var ship = sc.MyScreenHubBase?.OptionalShipInfo; var mine = Stations.MyShip;
            if (a[1] == "open") { if (ship != null && mine != null && ship.ShipID != mine.ShipID) return true; SetOpen(pg, !pg.Open); return true; }
            if (!pg.Open) return true;
            if (a[1] == "close") { SetOpen(pg, false); return true; }
            if (a[1] == "tab") { int i = int.Parse(a[2]); if (i < pg.Tabs.Count) { pg.Tab = i; for (int j = 0; j < pg.Tabs.Count; j++) pg.Tabs[j].go.SetActive(j == i); } Refresh(pg); return true; }
            // la banca dati la sfoglia chiunque
            if (a[1] == "cdx") { if (a[2] == "cat") { pg.CodexCat = Codex.Cats[int.Parse(a[3])]; pg.CodexIdx = 0; } else pg.CodexIdx += a[2] == "next" ? 1 : -1; Refresh(pg); return true; }
            if (mine == null || !Stations.CanEdit(pg.Station)) { Refresh(pg); return true; }
            if (a[1] == "p") Stations.ApplyPreset(mine.ShipID, Stations.Cfg.Presets[int.Parse(a[2])]);
            else if (a[1] == "core") CoreClick(pg, a, mine.ShipID);
            else if (a[1] == "sci") SciClick(pg, a, mine.ShipID);
            else if (a[1] == "wep") WepClick(pg, a, mine.ShipID);
            else if (a[1] == "plt") PilotClick(pg, a, mine.ShipID);
            else if (a[1] == "cap") CaptainClick(pg, a, mine.ShipID);
            else if (a[1] == "dmg") DamageClick(pg, a, mine.ShipID);
            else if (a[1] == "wk") WorkshopClick(pg, a);
            else if (a[1] == "bc") ContractsClick(pg, a);
            else if (a[1] == "pr") { if (a[2] == "lancia") { Probes.Request("lancia"); Say(pg, "Sonda in lancio..."); } else { int i = int.Parse(a[3]); var rows = Probes.Rows; if (i < rows.Count) { Probes.Request("rotta", rows[i].sector); Say(pg, $"Rotta verso il settore {rows[i].sector}."); } } }
            else if (a[1] == "rc")
            {
                var pr = Research.Projects[Math.Clamp(int.Parse(a[3]), 0, Research.Projects.Length - 1)];
                Research.Request("avvia", pr.id); Say(pg, "Progetto richiesto...");
            }
            else if (a[1] == "wr") { Wear.Request(a[2] == "revisione" ? "revisione" : "ripara", a.Length > 3 ? a[3] : ""); Say(pg, "Ordine all'officina..."); }
            else if (a[1] == "fb") { Fabrication.Request(a[2], a.Length > 3 ? a[3] : ""); Say(pg, a[2] == "annulla" ? "Annullo l'ultima lavorazione..." : "Lavorazione richiesta..."); }
            else if (a[1] == "cc") { CrewMind.Request(a[2], a.Length > 3 ? a[3] : ""); Say(pg, "Ordine trasmesso..."); }
            else if (a[1] == "pax")
            {
                var p = GalaxyView.Current?.pax ?? new Passengers.Panel(); int i = a.Length > 3 && int.TryParse(a[3], out var x) ? x : 0;
                if (i < p.rows.Count) { Passengers.Request(a[2], p.rows[i].id.ToString()); Say(pg, "Richiesta inviata..."); }
            }
            else if (a[1] == "ind")
            {
                var p = GalaxyView.Current?.mystery ?? new Mysteries.Panel(); int i = a.Length > 3 && int.TryParse(a[3], out var x) ? x : 0;
                if (a[2] == "prev") pg.MystPage = Math.Max(0, pg.MystPage - 1);
                else if (a[2] == "next") pg.MystPage++;
                else if (a[2] is "decifra" or "sonda" or "rotta") { if (i < p.signals.Count) { Mysteries.Request(a[2], p.signals[i].id.ToString()); Say(pg, "Richiesta alla Scienza..."); } }
                else if (a[2] == "scavo") { if (p.digSectors.Count > 0) Mysteries.Request("scavo", p.digSectors[0].ToString()); }
                else { int idx = pg.MystPage * 3 + i; if (idx < p.relics.Count) { Mysteries.Request(a[2], p.relics[idx].id.ToString()); Say(pg, "Richiesta inviata..."); } }
            }
            else if (a[1] == "mk")
            {
                var g = Market.Goods[Math.Clamp(int.Parse(a[3]), 0, Market.Goods.Length - 1)];
                if (a[2] == "compra") Market.Request("compra", g.id + ",5");
                else if (a[2] == "vendi") Market.Request("vendi", g.id + ",999");
                else if (a[2] == "rotta") Market.Request("rotta", g.id);
                else if (a[2] == "scorte") Market.Request("scorte", g.id);
                else if (a[2] == "rimborsa") Market.Request("rimborsa", g.id);
            }
            else if (a[1] == "bs")
            {
                var kinds = Bases.Kinds; var rows = GalaxyView.Current?.bases?.bases ?? new List<Bases.View>();
                if (a[2] == "prev") pg.BaseKind = (pg.BaseKind + kinds.Length - 1) % kinds.Length;
                else if (a[2] == "next") pg.BaseKind = (pg.BaseKind + 1) % kinds.Length;
                else if (a[2] == "fonda") { Bases.Request("fonda", kinds[pg.BaseKind].id); Say(pg, "Richiesta di fondazione..."); }
                else if (a[2] == "migliora" || a[2] == "difese") { Bases.Request(a[2]); Say(pg, "Lavori richiesti..."); }
                else if (a[2] == "rotta") { int i = int.Parse(a[3]); if (i < rows.Count) Bases.Request("rotta", rows[i].sector.ToString()); }
            }
            else if (a[1] == "yd") { Shipyard.Request(a[2]); Say(pg, "Richiesta al cantiere..."); }
            else if (a[1] == "enc") { Encounters.Request(int.Parse(a[2]), Encounters.Serial); Say(pg, "Ordine trasmesso."); }
            else if (a[1] == "c")
            {
                var c = Stations.Find(a[2]); if (c == null) return true; float v = Stations.Get(mine.ShipID, c.Id);
                string err = Stations.TrySet(mine.ShipID, c.Id, a[3] == "+" ? v + c.Step : a[3] == "-" ? v - c.Step : 0f);
                if (err != null) Say(pg, err);
            }
            RefreshAll();
            return true;
        }
    }

    [HarmonyPatch]
    static class PanelButtons
    {
        static IEnumerable<System.Reflection.MethodBase> TargetMethods() =>
            Stations.Cfg.Panels.Keys.Select(n => typeof(PLUIScreen).Assembly.GetType(n)).Where(t => t != null)
                .Select(t => t.GetMethod("SetupUI", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.DeclaredOnly)).Where(m => m != null);

        static void Postfix(PLUIScreen __instance)
        {
            try
            {
                if (!Stations.Cfg.Enabled) return;
                if (Stations.Cfg.Panels.TryGetValue(__instance.GetIl2CppType().Name, out int station)) Panels.Build(__instance, station);
            }
            catch (Exception e) { Plugin.L.LogWarning($"Pagina regolazioni non creata su {__instance.GetIl2CppType().Name}: {e.Message}"); }
        }
    }

    [HarmonyPatch]
    static class PanelClicks
    {
        static IEnumerable<System.Reflection.MethodBase> TargetMethods() =>
            Stations.Cfg.Panels.Keys.Select(n => typeof(PLUIScreen).Assembly.GetType(n)).Where(t => t != null)
                .Select(t => t.GetMethod("OnButtonClick", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.DeclaredOnly)
                          ?? typeof(PLUIScreen).GetMethod("OnButtonClick", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.DeclaredOnly))
                .Where(m => m != null).Distinct();

        static bool Prefix(PLUIScreen __instance, UIWidget inButton)
        {
            try { return !Panels.Click(__instance, inButton); }
            catch (Exception e) { Plugin.L.LogWarning("Clic sul pannello non gestito: " + e.Message); return true; }
        }
    }
}
