// Schermi delle stazioni: manutenzione, fabbricazione, equipaggio, passeggeri, mercato, basi e cantiere.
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
        // Manutenzione: stato dei sette sistemi, efficienza, ricambi, manutenzione e revisione in porto.
        static void BuildWear(Kit k)
        {
            k.Section(-4f, "Usura e manutenzione", "I sistemi si consumano con l'uso: sotto l'80% rendono meno, sotto il 25% si guastano da soli.");
            var head = k.Text(Kit.L, -42f, Kit.W, "", 10, cWhite);
            k.Rule(-56f);
            string[] sys = Wear.Systems; int N = sys.Length; var nm = new UILabel[N]; var l2 = new UILabel[N]; var bar = new Action<float, Color>[N]; var bt = new (UITexture box, UILabel label)[N];
            for (int i = 0; i < N; i++)
            {
                float y = -64f - i * 38f;
                nm[i] = k.Text(Kit.L, y, 220f, Wear.Name(sys[i]), 10, cWhite); l2[i] = k.Text(Kit.L + 224f, y, 150f, "", 9, cGrey, NGUIText.Alignment.Right);
                bar[i] = k.Meter(Kit.L, y - 16f, 374f, 7f);
                bt[i] = k.Button("wr|ripara|" + sys[i], Kit.L + 384f, y + 2f, 88f, 20f, "", cPanel, cWhite, 8);
            }
            k.Rule(-334f);
            var foot = k.Text(Kit.L, -342f, 300f, "", 9, cGrey);
            var rev = k.Button("wr|revisione|0", Kit.L + 306f, -340f, 166f, 22f, "", cPanel, cWhite, 9);
            k.pg.Updaters.Add((id, now) =>
            {
                var p = GalaxyView.Current?.wear ?? new Wear.Panel();
                head.text = $"Ricambi in stiva: {(p.parts > 0 ? Good : Bad)}{p.parts}{End}   manutenzioni {p.maint} · guasti da usura {p.failures}";
                for (int i = 0; i < N; i++)
                {
                    float c = p.cond.TryGetValue(sys[i], out var v) ? v : 100f; float e = Wear.Eff(c);
                    l2[i].text = (c <= 0f ? Bad + "IN AVARIA" + End : c <= 25f ? Bad + $"{c:0}%" + End : c < 80f ? Amber + $"{c:0}%" + End : Good + $"{c:0}%" + End) + $" · resa {e:P0}";
                    bar[i](c / 100f, c <= 25f ? cBad : c < 80f ? cWarn : cGood);
                    int need = Math.Max(1, (int)Math.Ceiling((100f - c) / 20f)); bool can = c < 99f && p.parts > 0;
                    bt[i].label.text = c >= 99f ? "IN ORDINE" : $"RIPARA ({Math.Min(need, Math.Max(1, p.parts))})"; bt[i].box.color = can ? k.accent : cPanel; bt[i].label.color = can ? cInk : cGrey;
                }
                foot.text = p.port ? "In porto: il cantiere può revisionare tutta la nave." : "La revisione completa si fa in un cantiere di porto. I ricambi si comprano in borsa.";
                rev.label.text = p.cost <= 0 ? "NAVE IN ORDINE" : $"REVISIONE · {p.cost} CR"; bool cr = p.port && p.cost > 0; rev.box.color = cr ? k.accent : cPanel; rev.label.color = cr ? cInk : cGrey;
            });
        }

        // Fabbricazione: ricette con materie prime della stiva, coda di quattro lavorazioni, avanzamento della prima.
        static void BuildFabrication(Kit k)
        {
            k.Section(-4f, "Fabbricazione", "L'officina lavora le materie prime della stiva. Più veloce con un ingegnere alla stazione; ferma in battaglia.");
            var head = k.Text(Kit.L, -42f, Kit.W, "", 9, cGrey);
            k.Rule(-56f);
            var rs = Fabrication.Recipes; int N = rs.Length; var nm = new UILabel[N]; var l2 = new UILabel[N]; var tm = new UILabel[N]; var bt = new (UITexture box, UILabel label)[N];
            for (int i = 0; i < N; i++)
            {
                float y = -62f - i * 32f;
                nm[i] = k.Text(Kit.L, y, 250f, rs[i].name, 10, cWhite); tm[i] = k.Text(Kit.L + 250f, y, 128f, "", 9, cGrey, NGUIText.Alignment.Right);
                l2[i] = k.Text(Kit.L, y - 13f, 378f, "", 8, cGrey);
                bt[i] = k.Button("fb|fabbrica|" + rs[i].id, Kit.L + 384f, y + 1f, 88f, 20f, "", cPanel, cWhite, 8);
            }
            k.Rule(-322f);
            var q = k.Text(Kit.L, -330f, 374f, "", 9, cWhite);
            var bar = k.Meter(Kit.L, -348f, 374f, 6f);
            var cancel = k.Button("fb|annulla|0", Kit.L + 384f, -330f, 88f, 22f, "ANNULLA", cPanel, cWhite, 9);
            k.pg.Updaters.Add((id, now) =>
            {
                var p = GalaxyView.Current?.fab ?? new Fabrication.Panel();
                head.text = $"Stiva: {p.stock}   capsule {p.fuelCaps}" + (p.probes > 0 ? $"   sonde pronte {Good}{p.probes}{End}" : "") + $"   velocità {(p.speed >= 1f ? Good : Amber)}{p.speed:0.0}×{End}";
                for (int i = 0; i < N && i < p.recipes.Count; i++)
                {
                    var r = p.recipes[i];
                    l2[i].text = r.unlocked ? $"{r.inputs}  →  {r.output}" : $"{Amber}Richiede la ricerca «{r.needs}»{End}";
                    int secs = (int)Math.Ceiling(r.seconds / Math.Max(0.1f, p.speed)); tm[i].text = secs >= 60 ? $"{secs / 60}m {secs % 60:00}s" : $"{secs}s";
                    bool can = r.unlocked && r.afford && p.queue.Count < 4;
                    bt[i].label.text = !r.unlocked ? "BLOCCATA" : !r.afford ? "MANCA MATERIA" : p.queue.Count >= 4 ? "CODA PIENA" : "FABBRICA";
                    bt[i].box.color = can ? k.accent : cPanel; bt[i].label.color = can ? cInk : cGrey;
                }
                q.text = p.queue.Count == 0 ? Grey + "Officina ferma: nessuna lavorazione in coda." + End : $"In lavorazione: {Good}{p.queue[0]}{End} {p.progress:P0}" + (p.queue.Count > 1 ? $"   poi: {string.Join(", ", p.queue.Skip(1))}" : "");
                bar(p.queue.Count == 0 ? -1f : p.progress, cGood);
                bool c = p.queue.Count > 0; cancel.box.color = c ? cPanel : cPanel; cancel.label.color = c ? cWhite : cGrey;
            });
        }

        // Comando dell'equipaggio: dottrina di squadra, ordini individuali (postura, specializzazione), regole d'ingaggio, rapporto.
        static void BuildCrewCommand(Kit k)
        {
            k.Section(-4f, "Comando dell'equipaggio", "Dottrina di squadra, ordini a ogni ufficiale e regole d'ingaggio: la mente dell'equipaggio li rispetta.");
            string[] docs = CrewMind.Doctrines; string[] dl = { "EQUILIBRIO", "BATTAGLIA", "DIFESA", "DANNI", "SCORTA", "RIPOSO" };
            float dw = (Kit.W - 5 * 4f) / 6f; var db = new (UITexture box, UILabel label)[docs.Length];
            for (int i = 0; i < docs.Length; i++) db[i] = k.Button("cc|dottrina|" + docs[i], Kit.L + i * (dw + 4f), -40f, dw, 20f, dl[i], cPanel, cWhite, 8);
            var status = k.Text(Kit.L, -66f, Kit.W, "", 9, cGrey);
            k.Rule(-78f);
            const int N = 5; var nm = new UILabel[N]; var act = new UILabel[N]; var l2 = new UILabel[N]; var hp = new Action<float, Color>[N]; var bp = new (UITexture box, UILabel label)[N]; var bf = new (UITexture box, UILabel label)[N];
            string[] stn = { "COMANDO", "TIMONE", "SCIENZA", "ARMI", "INGEGNERIA" };
            for (int i = 0; i < N; i++)
            {
                float y = -86f - i * 50f;
                nm[i] = k.Text(Kit.L, y, 196f, "", 10, cWhite); act[i] = k.Text(Kit.L + 198f, y, 104f, "", 9, cGrey, NGUIText.Alignment.Right);
                l2[i] = k.Text(Kit.L, y - 13f, 302f, "", 8, cGrey); hp[i] = k.Meter(Kit.L, y - 29f, 302f, 5f);
                bp[i] = k.Button("cc|postura|" + i, Kit.L + 308f, y + 2f, 84f, 20f, "", cPanel, cWhite, 8);
                bf[i] = k.Button("cc|specialita|" + i, Kit.L + 396f, y + 2f, 76f, 20f, "", cPanel, cWhite, 8);
            }
            k.Rule(-336f);
            var br = k.Button("cc|ritirata|0", Kit.L, -344f, 150f, 22f, "", cPanel, cWhite, 9);
            var bb = k.Button("cc|abbordaggio|0", Kit.L + 156f, -344f, 196f, 22f, "", cPanel, cWhite, 9);
            k.Button("cc|rapporto|0", Kit.L + 358f, -344f, 114f, 22f, "RAPPORTO", k.accent, cInk, 10);
            k.pg.Updaters.Add((id, now) =>
            {
                var p = GalaxyView.Current?.crewCmd ?? new CrewMind.Panel();
                for (int i = 0; i < docs.Length; i++) { bool on = p.doctrine == docs[i]; db[i].box.color = on ? k.accent : cPanel; db[i].label.color = on ? cInk : cWhite; }
                status.text = $"Dottrina: {Amber}{CrewMind.DoctrineName(p.doctrine)}{End} · situazione a bordo: {p.gravity} · ordini impartiti {p.given}";
                for (int i = 0; i < N && i < p.rows.Count; i++)
                {
                    var r = p.rows[i];
                    nm[i].text = !r.present ? Grey + stn[i] + " · stazione vuota" + End : (r.bot ? $"{Amber}{stn[i]}{End} {r.rank} {r.name}" : $"{Good}{stn[i]}{End} {r.name} (giocatore)");
                    act[i].text = r.activity;
                    l2[i].text = !r.present ? "" : (r.hp >= 0 ? $"salute {(r.hp < 0.35f ? Bad : r.hp < 0.7f ? Amber : Good)}{r.hp:P0}{End}" : "") + (r.loyalty >= 0 ? $" · lealtà {r.loyalty}" : "") + (r.best.Length > 0 ? $" · {r.best}" : "") + (r.trait.Length > 0 ? $" · {r.trait}" : "") + (r.injured ? $" · {Bad}ferito{End}" : "");
                    hp[i](r.present && r.hp >= 0 ? r.hp : -1f, r.hp < 0.35f ? cBad : r.hp < 0.7f ? cWarn : cGood);
                    bool ctl = r.present && r.bot; 
                    bp[i].label.text = ctl ? CrewMind.StanceName(r.stance).ToUpperInvariant() : "—"; bp[i].box.color = ctl && r.stance != "auto" ? k.accent : cPanel; bp[i].label.color = ctl && r.stance != "auto" ? cInk : ctl ? cWhite : cGrey;
                    bf[i].label.text = ctl ? (r.focus.Length > 0 ? r.focus.ToUpperInvariant() : "SPECIALITÀ") : "—"; bf[i].box.color = ctl && r.focus.Length > 0 ? k.second : cPanel; bf[i].label.color = ctl && r.focus.Length > 0 ? cInk : ctl ? cWhite : cGrey;
                }
                br.label.text = $"RITIRATA SOTTO IL {p.retreat}%";
                bb.label.text = "ABBORDAGGI: " + (p.boarding == "armi" ? "ARMI E COMANDO" : p.boarding == "tutti" ? "TUTTI" : "NESSUNO");
            });
        }

        // Passeggeri: cabine, gruppi a bordo con destinazione, scadenza, compenso e umore; rotta e sbarco.
        static void BuildPassengers(Kit k)
        {
            k.Section(-4f, "Passeggeri", "Si imbarcano nei porti o da altre navi. Battaglie, incendi, fame e ritardi li scontentano; all'arrivo pagano secondo l'umore.");
            var head = k.Text(Kit.L, -42f, Kit.W, "", 11, cWhite); var stats = k.Text(Kit.L, -58f, Kit.W, "", 8, cGrey);
            k.Rule(-70f);
            const int N = 6; var nm = new UILabel[N]; var l2 = new UILabel[N]; var bars = new Action<float, Color>[N]; var br = new (UITexture box, UILabel label)[N]; var bs = new (UITexture box, UILabel label)[N];
            for (int i = 0; i < N; i++)
            {
                float y = -78f - i * 48f;
                nm[i] = k.Text(Kit.L, y, 300f, "", 10, cWhite); l2[i] = k.Text(Kit.L, y - 13f, 330f, "", 8, cGrey);
                bars[i] = k.Meter(Kit.L, y - 29f, 300f, 5f);
                br[i] = k.Button("pax|rotta|" + i, Kit.L + 336f, y + 2f, 66f, 20f, "ROTTA", cPanel, cWhite, 9);
                bs[i] = k.Button("pax|sbarca|" + i, Kit.L + 406f, y + 2f, 66f, 20f, "SBARCA", cPanel, cGrey, 9);
            }
            var empty = k.Text(Kit.L, -86f, Kit.W, "", 10, cGrey);
            void Show((UITexture box, UILabel label) b, bool on) { if (b.box.gameObject.activeSelf != on) { b.box.gameObject.SetActive(on); b.label.gameObject.SetActive(on); } }
            k.pg.Updaters.Add((id, now) =>
            {
                var p = GalaxyView.Current?.pax ?? new Passengers.Panel();
                head.text = $"Cabine occupate: {(p.aboard >= p.capacity ? Amber : Good)}{p.aboard}/{p.capacity}{End}" + (p.port ? "   " + Grey + "in porto: si può sbarcare" + End : "");
                stats.text = p.stats;
                empty.text = p.rows.Count == 0 ? "Nessun passeggero a bordo. Le offerte d'imbarco arrivano all'attracco." : "";
                for (int i = 0; i < N; i++)
                {
                    var r = i < p.rows.Count ? p.rows[i] : null; Show(br[i], r != null); Show(bs[i], r != null);
                    if (r == null) { nm[i].text = l2[i].text = ""; bars[i](-1f, cPanel); continue; }
                    int left = r.deadline - p.jumps;
                    nm[i].text = (r.illegal ? Bad : r.here ? Good : "") + Mysteries.Cap(r.label) + (r.illegal || r.here ? End : "");
                    l2[i].text = $"→ settore {r.dest}" + (r.here ? " (siamo arrivati)" : "") + $" · {(left >= 0 ? $"entro {left} salti" : Bad + $"in ritardo di {-left}" + End)} · {r.pay} cr · {Passengers.Mood(r.mood)}";
                    bars[i](r.mood / 100f, r.mood >= 65 ? cGood : r.mood >= 35 ? cWarn : cBad);
                    bs[i].label.color = p.port ? cWhite : cGrey;
                }
            });
        }

        // Mercato: borsa delle merci, una riga per merce con prezzi del porto, stiva e miglior vendita nota.
        static void BuildMarket(Kit k)
        {
            k.Section(-4f, "Borsa delle merci", "In porto: COMPRA imbarca 5 unità, VENDI scarica tutto. → traccia la rotta verso il miglior prezzo noto.");
            k.Text(Kit.L, -40f, 150f, "MERCE", 8, cGrey); k.Text(Kit.L + 152f, -40f, 40f, "STIVA", 8, cGrey, NGUIText.Alignment.Right);
            k.Text(Kit.L + 196f, -40f, 52f, "COMPRA", 8, cGrey, NGUIText.Alignment.Right); k.Text(Kit.L + 252f, -40f, 52f, "VENDE", 8, cGrey, NGUIText.Alignment.Right);
            int N = Market.Goods.Length; var nm = new UILabel[N]; var hv = new UILabel[N]; var by = new UILabel[N]; var sl = new UILabel[N]; var bt = new UILabel[N];
            var bb = new (UITexture box, UILabel label)[N]; var sb = new (UITexture box, UILabel label)[N];
            for (int i = 0; i < N; i++)
            {
                float y = -54f - i * 31f;
                nm[i] = k.Text(Kit.L, y, 150f, "", 10, cWhite); bt[i] = k.Text(Kit.L, y - 13f, 300f, "", 8, cGrey);
                hv[i] = k.Text(Kit.L + 152f, y, 40f, "", 10, cWhite, NGUIText.Alignment.Right);
                by[i] = k.Text(Kit.L + 196f, y, 52f, "", 10, cWhite, NGUIText.Alignment.Right); sl[i] = k.Text(Kit.L + 252f, y, 52f, "", 10, cWhite, NGUIText.Alignment.Right);
                bb[i] = k.Button("mk|compra|" + i, Kit.L + 314f, y + 2f, 66f, 20f, "COMPRA", k.accent, cInk, 9);
                sb[i] = k.Button("mk|vendi|" + i, Kit.L + 384f, y + 2f, 62f, 20f, "VENDI", cPanel, cWhite, 9);
                k.Button("mk|rotta|" + i, Kit.L + 450f, y + 2f, 22f, 20f, "→", cPanel, cWhite, 10);
            }
            k.Rule(-332f);
            var foot = k.Text(Kit.L, -338f, Kit.W, "", 10, cWhite); var foot2 = k.Text(Kit.L, -352f, Kit.W, "", 9, cGrey);
            var sup = k.Text(Kit.L, -368f, 258f, "", 9, cWhite); var rp = k.Button("mk|rimborsa|0", Kit.L + 264f, -364f, 100f, 20f, "RIMBORSA", cPanel, cGrey, 9); var rs = k.Button("mk|scorte|0", Kit.L + 370f, -364f, 102f, 20f, "RIFORNISCI", cPanel, cWhite, 9);
            k.pg.Updaters.Add((id, now) =>
            {
                var p = GalaxyView.Current?.market ?? new Market.Panel();
                for (int i = 0; i < N && i < p.rows.Count; i++)
                {
                    var r = p.rows[i];
                    nm[i].text = (r.contraband ? Bad : "") + r.name + (r.contraband ? End : "");
                    bt[i].text = (r.best.Length > 0 ? $"miglior vendita nota {r.best}" : "nessun prezzo noto altrove") + (r.have > 0 ? $" · pagato {r.paid}" : "");
                    hv[i].text = r.have > 0 ? r.have.ToString() : Grey + "-" + End;
                    by[i].text = p.port ? r.buy.ToString() : Grey + "-" + End;
                    sl[i].text = !p.port ? Grey + "-" + End : r.have > 0 ? (r.sell >= r.paid ? Good : Bad) + r.sell + End : r.sell.ToString();
                    bool canBuy = p.port && p.load < p.cap, canSell = p.port && r.have > 0;
                    bb[i].box.color = canBuy ? k.accent : cPanel; bb[i].label.color = canBuy ? cInk : cGrey;
                    sb[i].box.color = canSell ? k.second : cPanel; sb[i].label.color = canSell ? cInk : cGrey;
                }
                foot.text = $"Stiva {p.load}/{p.cap}   valore del carico {p.value:N0} cr   guadagno totale {(p.profit >= 0 ? Good : Bad)}{p.profit:N0}{End} cr".Replace(",", ".");
                foot2.text = (p.portLine.Length > 0 ? p.portLine + ". " : p.port ? $"In porto al settore {p.where}. " : "Fuori dai porti si guarda soltanto. ") + (p.orders.Length > 0 ? Amber + p.orders + End : p.npc.Length > 0 ? "Ultime: " + p.npc + "." : "");
                sup.text = p.bank.Length > 0 ? Bad + p.bank + End : p.supplies; bool debt = p.bank.Length > 0 && p.port; rp.box.color = debt ? cBad : cPanel; rp.label.color = debt ? cInk : cGrey; rs.box.color = p.port ? k.second : cPanel; rs.label.color = p.port ? cInk : cGrey;
            });
        }

        // Basi: atti di fondazione posseduti, fondazione nel settore corrente, elenco delle basi, lavori sul posto.
        static void BuildBases(Kit k)
        {
            k.Section(-4f, "Atti di fondazione", "Con un atto, in un settore libero, si fonda una base. Le basi crescono, rendono e vanno difese.");
            var deeds = k.Text(Kit.L, -42f, Kit.W, "", 10, cWhite);
            k.Button("bs|prev", Kit.L, -60f, 30f, 22f, "<", cPanel, cWhite, 12); var kindLbl = k.Text(Kit.L + 36f, -62f, 220f, "", 11, k.accent); k.Button("bs|next", Kit.L + 260f, -60f, 30f, 22f, ">", cPanel, cWhite, 12);
            var found = k.Button("bs|fonda", Kit.L + 300f, -60f, 172f, 22f, "FONDA QUI", k.accent, cInk, 11);
            var hint = k.Text(Kit.L, -88f, Kit.W, "", 9, cGrey);
            k.Rule(-106f); k.Section(-114f, "Le nostre basi", "");
            const int N = 6; var nm = new UILabel[N]; var ln = new UILabel[N]; var rb = new (UITexture box, UILabel label)[N];
            for (int i = 0; i < N; i++) { float y = -138f - i * 30f; nm[i] = k.Text(Kit.L, y, 300f, "", 10, cWhite); ln[i] = k.Text(Kit.L, y - 13f, 380f, "", 9, cGrey); rb[i] = k.Button("bs|rotta|" + i, Kit.L + 392f, y, 80f, 22f, "ROTTA", cPanel, cWhite, 10); }
            k.Rule(-322f); var here = k.Text(Kit.L, -330f, Kit.W, "", 10, cWhite);
            var up = k.Button("bs|migliora", Kit.L, -350f, 230f, 22f, "", k.accent, cInk, 10); var df = k.Button("bs|difese", Kit.L + 242f, -350f, 230f, 22f, "", k.accent, cInk, 10);
            k.pg.Updaters.Add((id, now) =>
            {
                var pg = k.pg; var p = GalaxyView.Current?.bases ?? new Bases.Panel(); var kind = Bases.Kinds[pg.BaseKind];
                deeds.text = p.deeds.Count == 0 ? Grey + "Nessun atto: si comprano all'ufficio del catasto dei porti o si ottengono come ricompensa." + End : "Atti: " + string.Join("  ·  ", p.deeds.Select(x => $"{Bases.K(x.Key)?.name.ToLowerInvariant()} ×{x.Value}"));
                int have = p.deeds.TryGetValue(kind.id, out var c) ? c : 0;
                kindLbl.text = kind.name + (have > 0 ? $" ×{have}" : Grey + " (nessun atto)" + End);
                string why = p.canHere.TryGetValue(kind.id, out var w) ? w : ""; bool ok = why.StartsWith("si può");
                found.box.color = ok ? k.accent : cPanel; found.label.color = ok ? cInk : cGrey;
                hint.text = (ok ? Good : Grey) + kind.desc + ". " + char.ToUpper(why.Length > 0 ? why[0] : ' ') + (why.Length > 1 ? why[1..] : "") + "." + End;
                for (int i = 0; i < N; i++)
                {
                    var b = i < p.bases.Count ? p.bases[i] : null; bool on = b != null;
                    if (rb[i].box.gameObject.activeSelf != on) { rb[i].box.gameObject.SetActive(on); rb[i].label.gameObject.SetActive(on); }
                    if (!on) { nm[i].text = i == 0 && p.bases.Count == 0 ? Grey + "Nessuna base, per ora." + End : ""; ln[i].text = ""; continue; }
                    nm[i].text = (b.raid ? Bad + "SOTTO ATTACCO " + End : "") + (b.here ? Amber : "") + b.name + (b.here ? " · qui" + End : "") + Grey + $"  settore {b.sector} ({b.jumps} salti)" + End;
                    ln[i].text = b.line;
                }
                here.text = p.here.Length > 0 ? p.here : Grey + "Lavori, migliorie e difese si fanno sul posto, alla base." + End;
                bool atBase = p.here.Length > 0;
                up.label.text = !atBase ? "MIGLIORA" : p.upCost < 0 ? "LIVELLO MASSIMO" : $"MIGLIORA · {p.upCost:N0} CR".Replace(",", ".");
                df.label.text = !atBase ? "DIFESE" : p.defCost < 0 ? "DIFESE AL MASSIMO" : $"DIFESE · {p.defCost:N0} CR".Replace(",", ".");
                bool canUp = atBase && p.upCost > 0 && p.credits >= p.upCost, canDf = atBase && p.defCost > 0 && p.credits >= p.defCost;
                up.box.color = canUp ? k.accent : cPanel; up.label.color = canUp ? cInk : cGrey;
                df.box.color = canDf ? k.accent : cPanel; df.label.color = canDf ? cInk : cGrey;
            });
        }

        // Cantiere navale: sette migliorie permanenti in tre livelli, acquistabili solo in porto.
        static void BuildShipyard(Kit k)
        {
            var defs = Shipyard.Defs; int n = defs.Length;
            k.Section(-4f, "Cantiere navale", "Migliorie permanenti della nave. Il cantiere lavora solo in porto.");
            var name = new UILabel[n]; var eff = new UILabel[n]; var lvl = new UILabel[n]; var btn = new (UITexture box, UILabel label)[n];
            for (int i = 0; i < n; i++)
            {
                float y = -44f - i * 42f;
                name[i] = k.Text(Kit.L, y, 220f, defs[i].name, 12, cWhite);
                lvl[i] = k.Text(Kit.L + 222f, y, 90f, "", 11, k.accent);
                eff[i] = k.Text(Kit.L, y - 17f, 320f, defs[i].effect, 9, cGrey);
                btn[i] = k.Button("yd|" + defs[i].id, Kit.L + 322f, y - 2f, 150f, 24f, "", k.accent, cInk, 10);
            }
            var foot = k.Text(Kit.L, -344f, Kit.W, "", 10, cWhite);
            k.pg.Updaters.Add((id, now) =>
            {
                bool port = Shipyard.InPort(); int credits = 0; try { credits = PLServer.Instance.CurrentCrewCredits; } catch { }
                for (int i = 0; i < n; i++)
                {
                    int l = Shipyard.Level(defs[i].id);
                    lvl[i].text = new string('|', l) + Grey + new string('.', 3 - l) + End + $"  liv. {l}";
                    if (l >= 3) { btn[i].label.text = "COMPLETO"; btn[i].box.color = cPanel; btn[i].label.color = cGrey; continue; }
                    int cost = Shipyard.CostOf(l); bool ok = port && credits >= cost;
                    btn[i].label.text = $"MIGLIORA · {cost:N0} CR".Replace(",", "."); btn[i].box.color = ok ? k.accent : cPanel; btn[i].label.color = ok ? cInk : cGrey;
                }
                foot.text = port ? Good + "In porto: il cantiere è aperto." + End + $"   Crediti disponibili: {credits:N0}".Replace(",", ".") : Grey + "In navigazione: il cantiere apre al prossimo attracco." + End;
            });
        }
    }
}
