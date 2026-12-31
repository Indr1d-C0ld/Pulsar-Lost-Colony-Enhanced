// Schermi delle stazioni: sonde, banca dati, ricerca e indagini.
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
        // Sonde di ricognizione: lancio e rapporto sui settori vicini, con la rotta a portata di clic.
        static void BuildProbes(Kit k)
        {
            k.Section(-4f, "Sonde di ricognizione", $"Una sonda costa {Probes.Cost} crediti ed esamina i settori vicini.");
            k.Button("pr|lancia", Kit.L, -44f, 220f, 26f, "LANCIA UNA SONDA", k.accent, cInk, 12);
            var from = k.Text(Kit.L + 230f, -48f, Kit.W - 230f, "", 10, cGrey, NGUIText.Alignment.Right);
            const int N = 8; var sec = new UILabel[N]; var txt = new UILabel[N]; var txt2 = new UILabel[N]; var btn = new (UITexture box, UILabel label)[N];
            for (int i = 0; i < N; i++)
            {
                float y = -84f - i * 36f;
                sec[i] = k.Text(Kit.L, y, 96f, "", 11, cWhite);
                txt[i] = k.Text(Kit.L + 100f, y, 286f, "", 9, cGrey); txt2[i] = k.Text(Kit.L + 100f, y - 13f, 286f, "", 9, cGrey);
                btn[i] = k.Button("pr|rotta|" + i, Kit.L + 392f, y + 2f, 80f, 22f, "ROTTA", cPanel, cWhite, 10);
            }
            k.pg.Updaters.Add((id, now) =>
            {
                var rows = Probes.Rows; int f = Probes.From;
                from.text = rows.Count == 0 ? "nessun rapporto" : $"rapporto dal settore {f}";
                for (int i = 0; i < N; i++)
                {
                    var r = i < rows.Count ? rows[i] : null; bool on = r != null;
                    if (btn[i].box.gameObject.activeSelf != on) { btn[i].box.gameObject.SetActive(on); btn[i].label.gameObject.SetActive(on); }
                    if (!on) { sec[i].text = txt[i].text = txt2[i].text = ""; continue; }
                    sec[i].text = (r.interesting ? Amber : "") + $"settore {r.sector}" + (r.interesting ? End : "");
                    var (a1, a2) = TwoLines(r.text, 58); txt[i].text = a1; txt2[i].text = a2;
                    btn[i].box.color = r.interesting ? k.accent : cPanel; btn[i].label.color = r.interesting ? cInk : cWhite;
                }
            });
        }

        // Banca dati: le voci dell'enciclopedia di bordo, per categoria.
        static void BuildCodex(Kit k)
        {
            var cats = Codex.Cats; var cb = new (UITexture box, UILabel label)[cats.Length];
            for (int i = 0; i < cats.Length; i++) { int row = i / 4, col = i % 4; cb[i] = k.Button("cdx|cat|" + i, Kit.L + col * 119f, -4f - row * 26f, 113f, 22f, cats[i].ToUpperInvariant(), cPanel, cWhite, 10); }
            var title = k.Text(Kit.L, -62f, 330f, "", 13, k.accent); var idx = k.Text(Kit.L + 330f, -64f, 142f, "", 10, cGrey, NGUIText.Alignment.Right);
            const int NL = 12; var line = new UILabel[NL]; for (int i = 0; i < NL; i++) line[i] = k.Text(Kit.L, -86f - i * 15f, Kit.W, "", 10, cWhite);
            k.Button("cdx|prev", Kit.L, -278f, 100f, 22f, "< PRECEDENTE", cPanel, cWhite, 10); k.Button("cdx|next", Kit.L + 372f, -278f, 100f, 22f, "SEGUENTE >", cPanel, cWhite, 10);
            k.Rule(-308f); var foot = k.Text(Kit.L, -316f, Kit.W, "", 9, cGrey); var foot2 = k.Text(Kit.L, -330f, Kit.W, "", 9, cGrey);
            k.pg.Updaters.Add((id, now) =>
            {
                var pg = k.pg; var all = Codex.Entries; var list = all.Where(e => e.cat == pg.CodexCat).ToList();
                for (int i = 0; i < cats.Length; i++) { bool on = cats[i] == pg.CodexCat; cb[i].box.color = on ? k.accent : cPanel; cb[i].label.color = on ? cInk : cWhite; }
                if (list.Count == 0) { title.text = Grey + "Nessuna voce, per ora." + End; idx.text = ""; for (int i = 0; i < NL; i++) line[i].text = ""; }
                else
                {
                    pg.CodexIdx = ((pg.CodexIdx % list.Count) + list.Count) % list.Count; var e = list[pg.CodexIdx];
                    title.text = e.title; idx.text = $"voce {pg.CodexIdx + 1} di {list.Count}";
                    var w = Wrap(e.text, 66, NL); for (int i = 0; i < NL; i++) line[i].text = w[i];
                }
                var counts = cats.Select(c => $"{c.ToLowerInvariant()} {all.Count(x => x.cat == c)}").ToList();
                foot.text = "Voci: " + string.Join(" · ", counts.Take(4)); foot2.text = string.Join(" · ", counts.Skip(4));
            });
        }

        // Ricerca: dati raccolti, progetto in corso, tecnologie disponibili e completate.
        static void BuildResearch(Kit k)
        {
            k.Section(-4f, "Ricerca scientifica", "Dati da esplorazioni, sonde, specie aliene, eventi rari, laboratori e analisi di routine.");
            var head = k.Text(Kit.L, -42f, Kit.W, "", 11, cWhite);
            var cur = k.Text(Kit.L, -60f, 300f, "", 10, cGrey); var bar = k.Meter(Kit.L + 310f, -64f, Kit.W - 310f, 6f);
            k.Rule(-78f);
            int N = Research.Projects.Length; var nm = new UILabel[N]; var ef = new UILabel[N]; var co = new UILabel[N]; var bt = new (UITexture box, UILabel label)[N];
            for (int i = 0; i < N; i++)
            {
                float y = -86f - i * 31f; var p = Research.Projects[i];
                nm[i] = k.Text(Kit.L, y, 280f, "", 10, cWhite); ef[i] = k.Text(Kit.L, y - 13f, 370f, p.effect, 8, cGrey);
                co[i] = k.Text(Kit.L + 284f, y, 96f, "", 9, cGrey, NGUIText.Alignment.Right);
                bt[i] = k.Button("rc|avvia|" + i, Kit.L + 392f, y + 2f, 80f, 20f, "AVVIA", k.accent, cInk, 9);
            }
            k.pg.Updaters.Add((id, now) =>
            {
                var r = GalaxyView.Current?.research ?? new Research.Panel();
                head.text = $"Dati di ricerca: {Good}{r.data}{End}   raccolti in tutto {r.total}   tecnologie {r.done.Count}/{N}";
                var cp = Research.P(r.current);
                cur.text = cp == null ? Grey + "Laboratorio libero: scegli un progetto." + End : $"In corso: {cp.name} ({r.progress}/{cp.jumps} salti)";
                bar(cp == null ? 0f : (float)r.progress / Math.Max(1, cp.jumps), k.accent);
                for (int i = 0; i < N; i++)
                {
                    var p = Research.Projects[i]; bool done = r.done.Contains(p.id), running = r.current == p.id, can = !done && r.current.Length == 0 && r.data >= p.cost;
                    nm[i].text = done ? Good + "✓ " + p.name + End : running ? Amber + "» " + p.name + End : p.name;
                    co[i].text = done ? Grey + "completata" + End : $"{p.cost} dati · {p.jumps} salti";
                    bt[i].label.text = done ? "FATTO" : running ? "IN CORSO" : "AVVIA";
                    bt[i].box.color = can ? k.accent : cPanel; bt[i].label.color = can ? cInk : cGrey;
                }
            });
        }

        // Indagini: segnali da triangolare e decifrare, scavo in corso, reperti (a pagine di tre), civiltà perdute.
        static void BuildMysteries(Kit k)
        {
            k.Section(-4f, "Indagini e archeologia", "Ogni salto con la Scienza in servizio dà un rilevamento: tre, o una sonda, localizzano il segnale.");
            k.Text(Kit.L, -40f, 120f, "SEGNALI", 8, cGrey); var stats = k.Text(Kit.L + 120f, -40f, Kit.W - 120f, "", 8, cGrey, NGUIText.Alignment.Right);
            const int NS = 3; var sn = new UILabel[NS]; var s2 = new UILabel[NS]; var s3 = new UILabel[NS]; var bd = new (UITexture box, UILabel label)[NS]; var bp = new (UITexture box, UILabel label)[NS]; var br = new (UITexture box, UILabel label)[NS];
            for (int i = 0; i < NS; i++)
            {
                float y = -54f - i * 40f;
                sn[i] = k.Text(Kit.L, y, 290f, "", 10, cWhite); s2[i] = k.Text(Kit.L, y - 12f, 290f, "", 8, cGrey); s3[i] = k.Text(Kit.L, y - 23f, 290f, "", 8, cGrey);
                bd[i] = k.Button("ind|decifra|" + i, Kit.L + 296f, y + 2f, 62f, 18f, "DECIFRA", k.accent, cInk, 8);
                bp[i] = k.Button("ind|sonda|" + i, Kit.L + 362f, y + 2f, 52f, 18f, "SONDA", cPanel, cWhite, 8);
                br[i] = k.Button("ind|rotta|" + i, Kit.L + 418f, y + 2f, 54f, 18f, "ROTTA", cPanel, cWhite, 8);
            }
            k.Rule(-176f);
            var dg = k.Text(Kit.L, -182f, 300f, "", 9, cWhite); var dbar = k.Meter(Kit.L + 306f, -186f, 80f, 6f); var dl = k.Text(Kit.L, -195f, 380f, "", 8, cGrey);
            var bs = k.Button("ind|scavo|0", Kit.L + 392f, -184f, 80f, 18f, "→ SCAVO", cPanel, cWhite, 8);
            k.Rule(-210f);
            k.Text(Kit.L, -216f, 120f, "REPERTI", 8, cGrey); var pgl = k.Text(Kit.L + 120f, -216f, 280f, "", 8, cGrey, NGUIText.Alignment.Right);
            k.Button("ind|prev|0", Kit.L + 410f, -212f, 28f, 16f, "«", cPanel, cWhite, 9); k.Button("ind|next|0", Kit.L + 444f, -212f, 28f, 16f, "»", cPanel, cWhite, 9);
            const int NR = 3; var rn = new UILabel[NR]; var r2 = new UILabel[NR]; var r3 = new UILabel[NR]; var rb = new (UITexture box, UILabel label)[NR, 4];
            string[] acts = { "studia", "dona", "vendi", "getta" }; string[] labels = { "STUDIA", "DONA", "VENDI", "GETTA" }; float[] bx = { 276f, 332f, 380f, 428f }, bw = { 52f, 44f, 44f, 44f };
            for (int j = 0; j < NR; j++)
            {
                float y = -232f - j * 46f;
                rn[j] = k.Text(Kit.L, y, 270f, "", 10, cWhite); r2[j] = k.Text(Kit.L, y - 12f, 270f, "", 8, cGrey); r3[j] = k.Text(Kit.L, y - 23f, Kit.W, "", 8, cGrey);
                for (int b = 0; b < 4; b++) rb[j, b] = k.Button($"ind|{acts[b]}|{j}", Kit.L + bx[b], y + 2f, bw[b], 18f, labels[b], cPanel, cWhite, 8);
            }
            var civ = k.Text(Kit.L, -372f, Kit.W, "", 8, cGrey);
            string[] rc = { "[c8ccd8]", "[7CD992]", "[9db4ff]", "[c39bff]", "[F2A65A]" };
            void Show((UITexture box, UILabel label) b, bool on) { if (b.box.gameObject.activeSelf != on) { b.box.gameObject.SetActive(on); b.label.gameObject.SetActive(on); } }
            k.pg.Updaters.Add((id, now) =>
            {
                var p = GalaxyView.Current?.mystery ?? new Mysteries.Panel();
                stats.text = p.stats;
                for (int i = 0; i < NS; i++)
                {
                    var s = i < p.signals.Count ? p.signals[i] : null; Show(bd[i], s != null); Show(bp[i], s != null); Show(br[i], s != null);
                    if (s == null) { sn[i].text = i == 0 && p.signals.Count == 0 ? Grey + "Nessun segnale. La Scienza ascolta a ogni salto." + End : ""; s2[i].text = s3[i].text = ""; continue; }
                    sn[i].text = (s.fix ? Good : s.decode >= 30 ? Amber : "") + Mysteries.Cap(s.name) + (s.fix || s.decode >= 30 ? End : "");
                    s2[i].text = $"decifrato {s.decode}% · rilevamenti {s.bearings} · " + (s.fix ? $"origine: settore {s.source}" : s.bearings == 0 ? "direzione ignota" : $"zona: {s.zone} settori") + $" · si spegne fra {s.fade} salti";
                    s3[i].text = s.hint.Length > 0 ? (s.hint.Length > 64 ? s.hint[..62] + "…" : s.hint) : "";
                    bool canDec = s.decode < 100 && p.data >= 4; bd[i].box.color = canDec ? k.accent : cPanel; bd[i].label.color = canDec ? cInk : cGrey; bd[i].label.text = s.decode >= 100 ? "LETTO" : "DECIFRA";
                    bp[i].label.text = s.fix ? "TROVATO" : "SONDA"; bp[i].label.color = s.fix ? cGrey : cWhite;
                    br[i].box.color = s.fix ? k.accent : cPanel; br[i].label.color = s.fix ? cInk : cWhite;
                }
                dg.text = p.dig.Length > 0 ? Amber + p.dig + End : p.digs.Count > 0 ? "Scavi noti" : Grey + "Nessuno scavo aperto." + End;
                dbar(p.dig.Length > 0 ? p.digProgress : 0f, k.accent); dl.text = string.Join(" · ", p.digs); Show(bs, p.digs.Count > 0);
                int pages = Math.Max(1, (p.relics.Count + NR - 1) / NR); k.pg.MystPage = Math.Clamp(k.pg.MystPage, 0, pages - 1);
                pgl.text = p.relics.Count == 0 ? "stiva dei reperti vuota" : $"pagina {k.pg.MystPage + 1} di {pages} · {p.relics.Count} reperti" + (p.port ? (p.shady ? " · ricettatore in porto" : " · museo in porto") : "");
                for (int j = 0; j < NR; j++)
                {
                    int idx = k.pg.MystPage * NR + j; var r = idx < p.relics.Count ? p.relics[idx] : null;
                    for (int b = 0; b < 4; b++) Show(rb[j, b], r != null);
                    if (r == null) { rn[j].text = r2[j].text = r3[j].text = ""; continue; }
                    rn[j].text = rc[Math.Clamp(r.rarity, 0, 4)] + r.name + End;
                    r2[j].text = $"{new[] { "comune", "pregiato", "raro", "prezioso", "leggendario" }[Math.Clamp(r.rarity, 0, 4)]} · conservato {r.condition}% · {r.value} cr" + (r.curse.Length > 0 ? " · " + Bad + "inquieto" + End : "") + (r.studied ? " · studiato" : "");
                    r3[j].text = r.story;
                    rb[j, 0].label.color = r.studied ? cGrey : cWhite; rb[j, 1].label.color = rb[j, 2].label.color = p.port ? cWhite : cGrey;
                }
                civ.text = p.civs.Count == 0 ? "Civiltà perdute: nessuna traccia ancora." : "Civiltà perdute: " + string.Join(" · ", p.civs) + " capitoli";
            });
        }
    }
}
