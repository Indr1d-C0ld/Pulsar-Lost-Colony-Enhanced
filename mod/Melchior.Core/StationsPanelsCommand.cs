// Schermi delle stazioni: galassia, officina e bacheca dei contratti.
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
        // Galassia: reputazione presso le fazioni, crisi in corso, personaggi ricercati.
        static void BuildGalaxy(Kit k)
        {
            const int NF = 5, NP = 3;
            k.Section(-4f, "Reputazione presso le fazioni", "");
            var fname = new UILabel[NF]; var fbar = new Action<float, float, float, Color>[NF]; var flvl = new UILabel[NF]; var fwar = new UILabel[NF];
            for (int i = 0; i < NF; i++)
            {
                float y = -26f - i * 19f;
                fname[i] = k.Text(Kit.L, y, 140f, "", 10, cWhite);
                fbar[i] = k.Bipolar(Kit.L + 142f, y - 5f, 100f, 6f);
                flvl[i] = k.Text(Kit.L + 250f, y, 110f, "", 10, cWhite);
                fwar[i] = k.Text(Kit.L + 360f, y, 112f, "", 10, cGrey, NGUIText.Alignment.Right);
            }
            k.Rule(-124f);
            k.Section(-132f, "Crisi", "");
            var ctitle = k.Text(Kit.L + 60f, -132f, Kit.W - 60f, "", 11, cWhite, NGUIText.Alignment.Right);
            var cstage = k.Text(Kit.L, -154f, 230f, "", 10, cGrey);
            var cmeter = k.Meter(Kit.L + 236f, -159f, Kit.W - 236f, 6f);
            var chint = k.Text(Kit.L, -170f, Kit.W, "", 10, cGrey); var chint2 = k.Text(Kit.L, -184f, Kit.W, "", 10, cGrey);
            k.Rule(-204f);
            k.Section(-212f, "Ricercati", "");
            var pname = new UILabel[NP]; var pinfo = new UILabel[NP]; var pmem = new UILabel[NP];
            for (int i = 0; i < NP; i++)
            {
                float y = -236f - i * 34f;
                pname[i] = k.Text(Kit.L, y, 300f, "", 11, cWhite);
                pinfo[i] = k.Text(Kit.L + 300f, y, 172f, "", 10, cGrey, NGUIText.Alignment.Right);
                pmem[i] = k.Text(Kit.L, y - 15f, Kit.W, "", 10, cGrey);
            }
            var crew = k.Text(Kit.L, -342f, Kit.W, "", 10, cWhite);
            var atlas = k.Text(Kit.L, -360f, Kit.W, "", 10, cBlue);
            k.pg.Updaters.Add((id, now) =>
            {
                var v = GalaxyView.Current;
                atlas.text = v.atlas;
                crew.text = $"Morale: {(v.morale >= 60 ? Good : v.morale < 40 ? Bad : "")}{v.morale} · {Morale.Level(v.morale).ToLowerInvariant()}{(v.morale >= 60 || v.morale < 40 ? End : "")}   ·   Nei porti: " + Amber + v.fame + End + (v.wantedLevel > 0 ? "   " + Bad + $"RICERCATI {v.wantedLevel}/5" + End : "");
                for (int i = 0; i < NF; i++)
                {
                    var f = i < v.factions.Count ? v.factions[i] : null;
                    if (f == null) { fname[i].text = flvl[i].text = fwar[i].text = ""; fbar[i](0, -100, 100, cTrack); continue; }
                    fname[i].text = Hex(f.color) + f.name + End;
                    var col = f.standing <= -25 ? cBad : f.standing >= 35 ? cGood : f.standing >= 10 ? k.accent : cGrey;
                    fbar[i](f.standing, -100, 100, col);
                    flvl[i].text = (f.standing <= -25 ? Bad : f.standing >= 35 ? Good : "") + f.level + (f.standing <= -25 || f.standing >= 35 ? End : "") + Grey + $" {f.standing:+0;-0;0}" + End;
                    fwar[i].text = f.offensive ? Bad + $"{f.sectors} settori, attacca" + End : $"{f.sectors} settori";
                }
                var c = v.crisis;
                if (c == null) { ctitle.text = string.IsNullOrEmpty(v.threat) ? Grey + "nessuna" + End : Hex("#9BE35B") + v.threat + End; cstage.text = Grey + "La galassia è tranquilla. Per ora." + End; var (d1, d2) = TwoLines(string.IsNullOrEmpty(v.diplo) ? "" : "Diplomazia: " + v.diplo, 78); chint.text = d1; chint2.text = d2; cmeter(0, cTrack); }
                else
                {
                    ctitle.text = Hex(c.color) + c.title + End;
                    cstage.text = $"Fase {c.stage + 1} di 3 · {c.progress}";
                    cmeter(c.frac, Crises.Kinds.TryGetValue(c.kind, out var kc) ? Color32(kc.color) : k.accent);
                    var (l1, l2) = TwoLines("Come aiutare: " + c.hint, 78); chint.text = l1; chint2.text = l2;
                }
                for (int i = 0; i < NP; i++)
                {
                    var p = i < v.wanted.Count ? v.wanted[i] : null;
                    if (p == null) { pname[i].text = i == 0 ? Grey + "Nessun nome sulla bocca di tutti." + End : ""; pinfo[i].text = pmem[i].text = ""; continue; }
                    string tier = p.rank >= 4 ? "#F2A65A" : p.rank >= 2 ? "#C58AF9" : "#9DB4FF";
                    pname[i].text = Hex(tier) + p.name + End + Grey + "  " + p.role + End + (p.hunted ? Bad + "  TAGLIA IN CORSO" + End : "");
                    pinfo[i].text = $"grado {p.rank}/5 · settore {p.sector} ({p.jumps} salti)";
                    pmem[i].text = p.memory;
                }
            });
        }
        static Color Color32(string hex) { ColorUtility.TryParseHtmlString(hex, out var c); return c; }

        // Officina: pezzi in stiva ordinati per grado; si sceglie una riga, poi si smonta o si potenzia (conferma col secondo clic).
        static void BuildWorkshop(Kit k)
        {
            const int Rows = 8;
            k.Section(-4f, "Officina di bordo", "Pezzi in stiva. Scegline uno, poi smontalo o tenta il potenziamento.");
            var rowBtn = new (UITexture box, UILabel label)[Rows]; var rowName = new UILabel[Rows]; var rowInfo = new UILabel[Rows];
            for (int i = 0; i < Rows; i++)
            {
                float y = -44f - i * 24f;
                rowBtn[i] = k.Button("wk|sel|" + i, Kit.L, y, Kit.W, 21f, "", cPanel, cWhite, 11);
                rowName[i] = k.Text(Kit.L + 8f, y - 3f, 330f, "", 11, cWhite);
                rowInfo[i] = k.Text(Kit.L + 340f, y - 3f, 124f, "", 10, cGrey, NGUIText.Alignment.Right);
            }
            k.Button("wk|prev", Kit.L, -238f, 60f, 20f, "<", cPanel, cWhite, 12); k.Button("wk|next", Kit.L + 66f, -238f, 60f, 20f, ">", cPanel, cWhite, 12);
            var page = k.Text(Kit.L + 134f, -240f, 200f, "", 10, cGrey);
            k.Rule(-264f);
            var det = new UILabel[5]; for (int i = 0; i < det.Length; i++) det[i] = k.Text(Kit.L, -272f - i * 17f, Kit.W, "", 10, cWhite);
            var bSalv = k.Button("wk|smonta", Kit.L, -360f, 150f, 22f, "SMONTA", cPanel, cWhite, 12);
            var bUp = k.Button("wk|potenzia", Kit.L + 158f, -360f, 150f, 22f, "POTENZIA", k.accent, cInk, 12);
            var sets = k.Text(Kit.L + 316f, -363f, 156f, "", 9, cGrey, NGUIText.Alignment.Right);

            k.pg.Updaters.Add((id, now) =>
            {
                var pg = k.pg; var ship = Stations.MyShip; pg.WorkRows.Clear();
                var cargo = new List<PLShipComponent>(); var equipped = new List<PLShipComponent>();
                try
                {
                    var all = ship?.MyStats?.m_AllComponents;
                    if (all != null) for (int i = 0; i < all.Count; i++) { var c = all[i]; if (c == null) continue; if (c.InCargoSlot()) cargo.Add(c); else if (c.IsEquipped) equipped.Add(c); }
                }
                catch { }
                int Tier(PLShipComponent c) => Rarity.Get(c.Pointer)?.Tier ?? 0;
                cargo = cargo.OrderByDescending(Tier).ThenBy(c => c.Name).ToList();
                int pages = Math.Max(1, (cargo.Count + Rows - 1) / Rows); pg.WorkPage = Math.Clamp(pg.WorkPage, 0, pages - 1);
                for (int i = 0; i < Rows; i++)
                {
                    int idx = pg.WorkPage * Rows + i; var c = idx < cargo.Count ? cargo[idx] : null;
                    bool on = rowBtn[i].box.gameObject.activeSelf; if (on != (c != null)) { rowBtn[i].box.gameObject.SetActive(c != null); }
                    if (c == null) { rowName[i].text = ""; rowInfo[i].text = ""; pg.WorkRows.Add(-1); continue; }
                    var tag = Rarity.Get(c.Pointer); var t = Rarity.Tier(tag?.Tier ?? 0); pg.WorkRows.Add(c.NetID);
                    rowBtn[i].box.color = c.NetID == pg.WorkSel ? Color.Lerp(cPanel, cWhite, 0.22f) : cPanel;
                    rowName[i].text = Hex(t.Color) + c.Name + End;
                    rowInfo[i].text = $"liv. {c.GetLevel()}   {t.Name.ToLowerInvariant()}";
                }
                page.text = cargo.Count == 0 ? Grey + "La stiva è vuota." + End : $"pagina {pg.WorkPage + 1} di {pages} · {cargo.Count} pezzi in stiva";
                var sel = cargo.FirstOrDefault(c => c.NetID == pg.WorkSel);
                for (int i = 0; i < det.Length; i++) det[i].text = "";
                if (sel == null) { pg.WorkSel = -1; det[0].text = Grey + "Nessun pezzo scelto." + End; }
                else
                {
                    var tag = Rarity.Get(sel.Pointer); int tier = tag?.Tier ?? 0; var t = Rarity.Tier(tier);
                    det[0].text = Hex(t.Color) + sel.Name + End + Grey + $"   {t.Name}" + (tag != null && tag.Bonus > 0 ? $", +{tag.Bonus} liv." : "") + End;
                    int line = 1;
                    if (tag != null) for (int i = 0; i < tag.Defs.Length && line < 4; i++, line++)
                    {
                        var a = tag.Defs[i]; string v = a.Mode == "add" ? $"{tag.Value[i]:+0;-0}" : $"{tag.Value[i] * 100:+0;-0}%";
                        string cond = a.Cond.Length > 0 && Loot.CondLabels.TryGetValue(a.Cond, out var cl) ? " (" + cl + ")" : "";
                        det[line].text = (a.Drawback ? Bad + "Difetto: " : Good) + (a.Label.Length > 0 ? a.Label : a.Key) + " " + v + cond + End;
                    }
                    int max = Rarity.Cfg.Tiers.Length - 2;
                    det[4].text = $"Smontaggio: +{Loot.SalvageValue(sel)} crediti   ·   " + (tier >= max ? Grey + "non potenziabile oltre questo grado" + End
                        : $"Potenziamento: {Loot.UpgradeCost(sel, tier)} crediti, riuscita {Loot.UpgradeChance(tier) * 100:0}%" + (tier >= 3 ? Bad + ", se fallisce il pezzo va perso" + End : ""));
                }
                bool armedS = pg.WorkArmed == "smonta" && now < pg.WorkArmedUntil, armedU = pg.WorkArmed == "potenzia" && now < pg.WorkArmedUntil;
                bSalv.label.text = armedS ? "CONFERMA" : "SMONTA"; bSalv.box.color = armedS ? cBad : cPanel; bSalv.label.color = armedS ? cInk : cWhite;
                bUp.label.text = armedU ? "CONFERMA" : "POTENZIA"; bUp.box.color = armedU ? cBad : k.accent;
                // set dei leggendari montati
                var setCount = equipped.Select(c => Rarity.Get(c.Pointer)).Where(x => x != null && x.Legend >= 0).Select(x => Rarity.Cfg.Legendaries[x.Legend].Set).Where(x => x.Length > 0).GroupBy(x => x).ToList();
                sets.text = setCount.Count == 0 ? "" : string.Join("  ", setCount.Select(g => $"{g.Key} {g.Count()}/4"));
            });
        }

        // Bacheca dei contratti: quattro offerte con committente, compenso, rischio e scadenza; accetta o rifiuta.
        static void BuildContracts(Kit k)
        {
            k.Section(-4f, "Bacheca dei contratti", "Scegli tu l'incarico. La fiducia dei committenti migliora le offerte.");
            var title = new UILabel[Contracts.Size]; var who = new UILabel[Contracts.Size]; var pay = new UILabel[Contracts.Size]; var desc = new UILabel[Contracts.Size]; var desc2 = new UILabel[Contracts.Size];
            var acc = new (UITexture box, UILabel label)[Contracts.Size]; var dec = new (UITexture box, UILabel label)[Contracts.Size]; var strip = new UITexture[Contracts.Size]; var rules = new UITexture[Contracts.Size];
            for (int i = 0; i < Contracts.Size; i++)
            {
                float y = -44f - i * 74f;
                strip[i] = k.Box(Kit.L, y, 4f, 64f, k.accent);
                title[i] = k.Text(Kit.L + 10f, y, 300f, "", 12, cWhite);
                pay[i] = k.Text(Kit.L + 312f, y, 70f, "", 12, cGood, NGUIText.Alignment.Right);
                who[i] = k.Text(Kit.L + 10f, y - 20f, 372f, "", 10, cGrey);
                desc[i] = k.Text(Kit.L + 10f, y - 34f, 372f, "", 10, cGrey); desc2[i] = k.Text(Kit.L + 10f, y - 48f, 372f, "", 10, cGrey);
                acc[i] = k.Button("bc|accetta|" + i, Kit.L + 390f, y, 82f, 26f, "ACCETTA", k.accent, cInk, 11);
                dec[i] = k.Button("bc|rifiuta|" + i, Kit.L + 390f, y - 32f, 82f, 22f, "RIFIUTA", cPanel, cWhite, 10);
                rules[i] = k.Box(Kit.L, y - 66f, Kit.W, 1f, cTrack);
            }
            var foot = k.Text(Kit.L, -337f, 382f, "", 10, cWhite); var quit = k.Button("bc|abbandona|0", Kit.L + 390f, -335f, 82f, 19f, "ABBANDONA", cPanel, cWhite, 10);
            var trust = k.Text(Kit.L, -347f, 382f, "", 9, cGrey);
            var standings = k.Text(Kit.L, -357f, Kit.W, "", 9, cBlue); // più in basso c'è la riga dei messaggi
            // incontro con scelta: sostituisce le offerte finché il capitano non decide
            const int EL = 6, EC = 4;
            var eTitle = k.Text(Kit.L + 10f, -44f, Kit.W - 10f, "", 13, k.accent); var eStrip = k.Box(Kit.L, -44f, 4f, 104f, k.accent);
            var eLine = new UILabel[EL]; for (int i = 0; i < EL; i++) eLine[i] = k.Text(Kit.L + 10f, -66f - i * 15f, Kit.W - 10f, "", 10, cWhite);
            var eBtn = new (UITexture box, UILabel label)[EC]; var eHint = new UILabel[EC];
            for (int i = 0; i < EC; i++) { float y = -164f - i * 42f; eBtn[i] = k.Button("enc|" + i, Kit.L, y, Kit.W, 24f, "", k.accent, cInk, 11); eHint[i] = k.Text(Kit.L + 8f, y - 26f, Kit.W - 8f, "", 9, cGrey); }
            void Show(GameObject g, bool on) { if (g.activeSelf != on) g.SetActive(on); }

            k.pg.Updaters.Add((id, now) =>
            {
                var enc = Encounters.Current; bool encOn = enc != null;
                Show(eTitle.gameObject, encOn); Show(eStrip.gameObject, encOn);
                for (int i = 0; i < EL; i++) Show(eLine[i].gameObject, encOn);
                for (int i = 0; i < EC; i++)
                {
                    var ch = encOn && i < enc.choices.Count ? enc.choices[i] : null; bool on = ch != null;
                    Show(eBtn[i].box.gameObject, on); Show(eBtn[i].label.gameObject, on); Show(eHint[i].gameObject, on);
                    if (!on) continue;
                    eBtn[i].label.text = ch.label.ToUpperInvariant(); eBtn[i].box.color = ch.ok ? k.accent : cPanel; eBtn[i].label.color = ch.ok ? cInk : cGrey;
                    eHint[i].text = ch.ok ? "" : "Non disponibile: " + ch.hint + ".";
                }
                for (int i = 0; i < Contracts.Size; i++) Show(rules[i].gameObject, !encOn);
                bool canQuit = !encOn && Contracts.Current != null; Show(quit.box.gameObject, canQuit); Show(quit.label.gameObject, canQuit);
                if (canQuit) { bool armed = k.pg.WorkArmed == "abbandona" && now < k.pg.WorkArmedUntil; quit.label.text = armed ? "CONFERMA" : "ABBANDONA"; quit.box.color = armed ? cBad : cPanel; }
                if (encOn)
                {
                    eTitle.text = "INCONTRO · " + enc.title.ToUpperInvariant();
                    var lines = Wrap(enc.text, 72, EL); for (int i = 0; i < EL; i++) eLine[i].text = lines[i];
                    for (int i = 0; i < Contracts.Size; i++) { title[i].text = pay[i].text = who[i].text = desc[i].text = desc2[i].text = ""; Show(acc[i].box.gameObject, false); Show(acc[i].label.gameObject, false); Show(dec[i].box.gameObject, false); Show(dec[i].label.gameObject, false); Show(strip[i].gameObject, false); }
                    foot.text = Amber + $"Decide il capitano: {enc.left} secondi, poi si sceglie l'opzione più prudente." + End; trust.text = ""; standings.text = "";
                    return;
                }
                var board = Contracts.Board;
                for (int i = 0; i < Contracts.Size; i++)
                {
                    var o = i < board.Count ? board[i] : null; bool on = o != null;
                    if (acc[i].box.gameObject.activeSelf != on) { acc[i].box.gameObject.SetActive(on); acc[i].label.gameObject.SetActive(on); dec[i].box.gameObject.SetActive(on); dec[i].label.gameObject.SetActive(on); strip[i].gameObject.SetActive(on); }
                    if (!on) { title[i].text = i == 0 && board.Count == 0 ? Grey + "Nessuna offerta: ne arriveranno al prossimo salto." + End : ""; pay[i].text = who[i].text = desc[i].text = desc2[i].text = ""; continue; }
                    strip[i].color = o.urgent ? cBad : k.accent;
                    title[i].text = (o.urgent ? Bad + "URGENTE " + End : "") + o.family.ToUpperInvariant() + Grey + " · " + End + o.title.Replace(o.family + ": ", "");
                    pay[i].text = $"{o.reward:N0} Cr".Replace(",", ".");
                    int left = Contracts.JumpsLeft(o);
                    who[i].text = Hex(o.color) + o.issuer + End + Grey + $"   rischio {new string('|', o.tier + 1)}{new string('.', 4 - o.tier)}   scade {(left <= 0 ? "a questo salto" : left == 1 ? "fra 1 salto" : $"fra {left} salti")}   fiducia {Contracts.Trust(o.issuer):+0;-0;0}" + End;
                    var (l1, l2) = TwoLines(o.desc, 64); desc[i].text = l1; desc2[i].text = l2;
                }
                var cur = Contracts.Current;
                string camp = GalaxyView.Current?.campaign ?? "";
                foot.text = cur != null ? Good + $"In corso: {cur.title} · {cur.reward:N0} Cr".Replace(",", ".") + (cur.kind.Length > 0 ? Contracts.JumpsLeft(cur) is var jl && jl <= 0 ? " · ultimo salto" : jl == 1 ? " · entro 1 salto" : $" · entro {jl} salti" : "") + End : camp.Length > 0 ? Amber + camp + End : Grey + "Nessun contratto in corso." + End;
                standings.text = Competitors.Standings();
                var tr = Saga.State.trust.Where(x => x.Value != 0).OrderByDescending(x => x.Value).Take(4).Select(x => $"{x.Key} {x.Value:+0;-0}");
                trust.text = tr.Any() ? "Fiducia: " + string.Join("   ", tr) : "";
            });
        }

        // Divide un testo in n righe a fine parola; l'ultima finisce con i puntini se avanza.
        static string[] Wrap(string text, int max, int n)
        {
            var r = new string[n]; for (int i = 0; i < n; i++) r[i] = "";
            var words = (text ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries); int line = 0;
            foreach (var w in words)
            {
                if (line >= n) { r[n - 1] = r[n - 1].TrimEnd('.') + "…"; break; }
                if (r[line].Length + w.Length + 1 > max && r[line].Length > 0) { line++; if (line >= n) { r[n - 1] += "…"; break; } }
                r[line] += (r[line].Length > 0 ? " " : "") + w;
            }
            return r;
        }

        // Divide un testo in due righe a fine parola; se avanza, la seconda finisce con i puntini.
        static (string, string) TwoLines(string text, int max)
        {
            text = (text ?? "").Trim(); if (text.Length <= max) return (text, "");
            int cut = text.LastIndexOf(' ', max); if (cut < max / 2) cut = max;
            string a = text[..cut].TrimEnd(), b = text[cut..].Trim();
            if (b.Length > max) { int c2 = b.LastIndexOf(' ', max - 1); b = b[..(c2 > max / 2 ? c2 : max - 1)].TrimEnd() + "…"; }
            return (a, b);
        }
    }
}
