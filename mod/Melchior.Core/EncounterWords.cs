// Il vocabolario degli incontri: tutto ciò che un file JSON può nominare. Valori e funzioni per formule e testi, effetti per gli esiti.
// Ogni parola nuova si aggiunge qui e si spiega in mod/incontri/GUIDA.md: la prova automatica controlla che la guida le contenga tutte.
using System;
using System.Collections.Generic;
using System.Linq;

namespace Melchior
{
    public static partial class Encounters
    {
        // ---- nomi leggibili al posto dei codici del gioco
        static readonly Dictionary<string, int> FactionIds = new() { ["colonial_union"] = 0, ["gentlemen"] = 1, ["wd"] = 2, ["infetti"] = 4, ["polytechnic"] = 5 };
        static readonly Dictionary<string, string> SystemIds = new() { ["scudi"] = "shields", ["armi"] = "weapons", ["motori"] = "engines", ["sensori"] = "sensors", ["curvatura"] = "warp", ["supporto_vitale"] = "life" };
        static readonly string[] SeasonIds = { "regata", "fiera", "franco", "tempeste", "tregua", "caccia" }, CargoIds = { "trasporto", "contrabbando", "ambasciata", "taglia" };
        static readonly string[] CallingIds = { "esplorazione", "commercio", "caccia", "diplomazia", "corsari", "guardiani", "coloni" }, SpeciesIds = { "velnari", "kethri", "ossidiani", "coro" }, NewsIds = { "commercio", "dicerie", "flotta", "fronte", "scienza", "taglie" };
        static readonly string[] LaterIds = { "gratitudine", "informatore", "sabotaggio", "scoperta" };

        static int EnemyOf(Ctx c) => c.enemy ??= c.fac < 0 ? -1 : Enemy(c.fac);
        static LegacyEntry LegendOf(Ctx c) => c.legend ??= Legacy.Pick() ?? new LegacyEntry { ship = "senza nome", deed = "nessuno ricorda" };
        static Species.Def Alien(Ctx c) => c.species == null ? null : Species.Get(c.species);
        static string FacName(int f) => f < 0 ? "nessuna fazione" : GalaxyWar.Name(f);
        static string Known(string x, string or) => string.IsNullOrEmpty(x) ? or : x;
        static bool Civil(Ctx c) => c.fac >= 0 && c.fac != 4;
        static string PostOf(Officer o) => o == null ? "" : o.cls switch { 1 => "pilota", 2 => "scienza", 3 => "armi", 4 => "ingegneria", _ => "comando" };

        // ---- valori e funzioni
        static readonly FormulaWords<Ctx> Words = MakeWords();
        static FormulaWords<Ctx> MakeWords()
        {
            var w = new FormulaWords<Ctx>();
            // la nave e il viaggio
            w.Num("livello", c => c.tier); w.Num("forza", c => c.power); w.Str("nostra_nave", _ => Ship()); w.Str("settore", c => Places.Of(c.sector)); w.Str("porto", c => Port(c));
            w.Num("crediti", _ => PLServer.Instance.CurrentCrewCredits); w.Num("scafo", c => c.ship.MyStats.HullCurrent / c.ship.MyStats.HullMax * 100); w.Num("salti", _ => Obscured.Jumps()); w.Num("salti_senza_porto", _ => Saga.State.sinceRest);
            w.Num("onore", _ => Saga.State.onore); w.Num("infamia", _ => Saga.State.infamia); w.Yes("regole_scelte", _ => Saga.State.rules.Length > 0);
            // la fazione del settore e la sua nemica
            w.Str("fazione", c => FacName(c.fac)); w.Str("fazione.sigla", c => Factions.Abbr(c.fac)); w.Str("fazione.codice", c => FactionIds.FirstOrDefault(x => x.Value == c.fac).Key ?? "nessuna"); w.Num("fazione.rapporti", c => Factions.Level(c.fac)); w.Yes("fazione.presente", c => c.fac >= 0); w.Yes("fazione.civile", c => Civil(c));
            w.Str("nemico", c => FacName(EnemyOf(c))); w.Str("nemico.sigla", c => Factions.Abbr(EnemyOf(c))); w.Yes("nemico.presente", c => EnemyOf(c) >= 0);
            // seguiti di scelte precedenti
            w.Str("argomento", c => c.v.TryGetValue("arg", out var a) ? a : ""); w.Str("argomento.fazione", c => FacName(Carried(c)));
            // il personaggio ricorrente
            w.Yes("personaggio.presente", c => c.fig != null); w.Str("personaggio", c => c.fig?.Full ?? "uno sconosciuto"); w.Str("personaggio.nome", c => c.fig?.first ?? "qualcuno"); w.Str("personaggio.cognome", c => c.fig?.last ?? ""); w.Str("personaggio.ruolo", c => c.fig?.role ?? ""); w.Num("personaggio.grado", c => c.fig?.rank ?? 0); w.Num("personaggio.rancore", c => c.fig?.grudge ?? 0);
            // gli ufficiali coinvolti
            foreach (var (n, get) in new (string, Func<Ctx, Officer>)[] { ("ufficiale", c => c.off), ("ufficiale2", c => c.off2) })
            {
                w.Yes(n + ".presente", c => get(c) != null); w.Str(n, c => get(c) is { } o ? Officers.Full(o) : "un membro dell'equipaggio"); w.Str(n + ".cognome", c => get(c)?.last ?? "un membro dell'equipaggio"); w.Str(n + ".esteso", c => get(c) is { } o ? Off(o)[..^1] : "un membro dell'equipaggio");
                w.Str(n + ".ruolo", c => get(c) is { } o ? Officers.At(o.cls) : ""); w.Str(n + ".stazione", c => PostOf(get(c))); w.Num(n + ".grado", c => get(c)?.rank ?? 0);
            }
            // l'equipaggio concorrente
            w.Yes("concorrente.presente", c => c.comp != null); w.Str("concorrente", c => c.comp?.ship ?? "senza nome"); w.Str("concorrente.capitano", c => c.comp?.captain ?? "uno sconosciuto"); w.Str("concorrente.stile", c => c.comp != null && Competitors.Styles.TryGetValue(c.comp.style, out var s) ? s : "equipaggio"); w.Num("concorrente.rapporto", c => c.comp?.relation ?? 0); w.Yes("concorrente.conosciuto", c => c.comp?.met ?? false);
            // la specie aliena (solo negli incontri che ne chiedono una)
            w.Str("specie", c => Alien(c)?.name ?? "gli sconosciuti"); w.Str("specie.aspetto", c => Alien(c)?.look ?? ""); w.Str("specie.saluto", c => Alien(c)?.greet ?? ""); w.Str("specie.dono", c => Alien(c)?.gift ?? "un dono"); w.Num("specie.comprensione", c => c.species == null ? 0 : Species.Of(c.species).understanding); w.Num("specie.simpatia", c => c.species == null ? 0 : Species.Of(c.species).attitude);
            // luoghi, carichi, conti in sospeso
            w.Str("luogo", c => Known(c.poiName, "il luogo")); w.Num("atlante.da_vendere", _ => Saga.State.discovered - Saga.State.atlasSold); w.Str("carico", _ => Known(Saga.State.contract?.target, "il carico")); w.Yes("carico.a_bordo", _ => Contracts.Carrying());
            w.Num("merci.valore", _ => Market.Value); w.Yes("merci.vietate", _ => Market.Contraband()); w.Num("stiva_protetta", _ => Shipyard.Less("stiva"));
            w.Num("rischio_dogana", _ => Shipyard.Less("stiva") * (1 - 0.15 * Talents.Ours("contrabbandiere")) * Math.Max(0.1, 1 - global::Melchior.Loot.Mine("dogane") + global::Melchior.Loot.Mine("rumore")));
            w.Num("ricercati", _ => Wanted.Level); w.Num("ricercati.taglia", _ => Wanted.Bounty); w.Num("ricercati.calore", _ => Saga.State.wanted?.heat ?? 0); w.Yes("taglie.possibili", _ => Nemesis.Alive.Any());
            // la galassia
            w.Str("crisi", _ => Crises.Cur?.kind ?? ""); w.Str("minaccia", _ => Threat.T.name); w.Num("minaccia.fase", _ => Threat.T.stage);
            w.Yes("casa.presente", _ => Home.Has); w.Yes("casa.qui", _ => Home.AtHome()); w.Str("casa", _ => Home.H?.name ?? "casa"); w.Num("casa.prosperita", _ => Home.H?.prosperity ?? 0);
            w.Yes("base.qui", _ => Bases.Here() is { state: 1 }); w.Str("base", _ => Bases.Here()?.name ?? "la base");
            w.Yes("leggenda.presente", _ => Legacy.Any); w.Str("leggenda.nave", c => LegendOf(c).ship); w.Str("leggenda.impresa", c => LegendOf(c).deed);

            // funzioni
            const FormulaKind N = FormulaKind.Numero, T = FormulaKind.Testo;
            w.Fun("se", _ => throw new FormulaError("«se» si usa come se(condizione, valore, altrimenti)")); // la legge il lettore di formule, per non calcolare il ramo scartato
            w.Fun("min", a => FormulaNode<Ctx>.N(c => Math.Min(a[0].num(c), a[1].num(c))), N, N); w.Fun("max", a => FormulaNode<Ctx>.N(c => Math.Max(a[0].num(c), a[1].num(c))), N, N);
            w.Fun("intero", a => FormulaNode<Ctx>.N(c => Math.Truncate(a[0].num(c))), N); w.Fun("numero", a => FormulaNode<Ctx>.N(c => double.TryParse(a[0].str(c), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var d) ? d : 0), T);
            w.Fun("maiuscola", a => FormulaNode<Ctx>.S(c => { var s = a[0].str(c); return s.Length == 0 ? s : char.ToUpper(s[0]) + s[1..]; }), T); w.Fun("caso", a => FormulaNode<Ctx>.B(c => rng.NextDouble() < a[0].num(c)), N);
            void Key(string name, string[] allowed, Func<Func<Ctx, string>, FormulaNode<Ctx>> make) => w.Fun(name, a => { if (a[0].literal is string l && allowed != null && Array.IndexOf(allowed, l) < 0) throw new FormulaError($"«{name}» non conosce «{l}»: valgono {string.Join(", ", allowed)}"); return make(a[0].str); }, T);
            Key("stagione", SeasonIds, k => FormulaNode<Ctx>.B(c => Calling.Is(k(c)))); Key("vocazione", CallingIds, k => FormulaNode<Ctx>.N(c => Calling.Bonus(k(c)))); Key("contratto", CargoIds, k => FormulaNode<Ctx>.B(c => Contracts.Carrying(k(c)))); Key("accordo", SpeciesIds, k => FormulaNode<Ctx>.B(c => Species.Accord(k(c))));
            Key("storia", null, k => FormulaNode<Ctx>.B(c => Saga.State.stories.Contains(k(c))));
            return w;
        }
        static int Carried(Ctx c) => c.v.TryGetValue("argf", out var f) && int.TryParse(f, out int n) ? n : -1;

        // ---- effetti
        sealed class Effect { public (string name, char kind, bool must)[] extra = Array.Empty<(string, char, bool)>(); public char kind; public Func<Args, Action<Ctx>> make; }
        // Tipi dei valori: n numero o formula, t testo con segnaposti, v vero o falso, i intervallo [da, a], m nome di memoria (variabile dell'incontro), s parola fra quelle ammesse.
        static readonly Dictionary<string, Effect> Effects = new();
        static void E(string name, char kind, Func<Args, Action<Ctx>> make, string extra = "") => Effects[name] = new Effect { kind = kind, make = make, extra = extra.Length == 0 ? Array.Empty<(string, char, bool)>() : extra.Split(' ').Select(x => { var must = x[0] == '!'; var p = x.TrimStart('!').Split(':'); return (p[0], p[1][0], must); }).ToArray() };

        static readonly string[] Who = { "primo", "secondo" }, FactionWords = FactionIds.Keys.Concat(new[] { "locale", "nemico", "argomento" }).ToArray();
        static Func<Ctx, Officer> Whose(Args a) => a.Word("ufficiale", Who, "primo") == "secondo" ? c => c.off2 : c => c.off;
        static Func<Ctx, int> Side(Args a, string key = "fazione") { string f = a.Word(key, FactionWords, "locale"); return f switch { "locale" => c => c.fac, "nemico" => EnemyOf, "argomento" => Carried, _ => FactionIds.TryGetValue(f, out int id) ? _ => id : _ => -1 }; }
        static void Mind(Ctx c, Action<Figure> f) { if (c.fig == null) return; f(c.fig); Saga.MarkDirty(); }
        static void Rival(Ctx c, Action<Competitor> f) { if (c.comp == null) return; f(c.comp); Saga.MarkDirty(); }

        static void MakeEffects()
        {
            // la nave
            E("crediti", 'n', a => { var n = a.Num(); return c => Cr(c, n(c)); });
            E("scafo", 'n', a => { var n = a.Real(); return c => { double p = Math.Clamp(n(c), -100, 100); if (p < 0) Hull(c, (float)(-p / 100)); else if (p > 0) Heal(c, (float)(p / 100)); }; });
            E("danni", 'n', a => { var n = a.Num(); string s = a.Word("sistema", SystemIds.Keys.Append("a_caso").ToArray(), null); return s == "a_caso" ? c => Sys(c, Stations.SysIds[rng.Next(Stations.SysIds.Length)], n(c)) : c => Sys(c, SystemIds[s], n(c)); }, "!sistema:s");
            E("ripara_sistemi", 'n', a => { var n = a.Num(); return c => { foreach (var s in Stations.SysIds) Stations.Set(c.ship.ShipID, "dmx_" + s, Math.Max(0.01f, Stations.Get(c.ship.ShipID, "dmx_" + s) - n(c))); }; });
            E("stress_nucleo", 'n', a => { var n = a.Num(); return c => { int d = n(c); Stations.Set(c.ship.ShipID, "core_stress", Math.Clamp(Stations.Get(c.ship.ShipID, "core_stress") + d, 0f, 95f)); c.notes.Add($"stress del nucleo {d:+0;-0}"); }; });
            E("bottino", 'i', a => { var (lo, hi) = a.Range(0, 7); return c => Loot(c, lo, hi); });
            // fama, reputazione, morale
            E("onore", 'n', a => { var n = a.Num(); return c => Fame(c, n(c), 0); }); E("infamia", 'n', a => { var n = a.Num(); return c => Fame(c, 0, n(c)); });
            E("reputazione", 'n', a => { var n = a.Num(); var f = Side(a); return c => Rep(c, f(c), n(c)); }, "fazione:s"); E("reputazione_tutte", 'n', a => { var n = a.Num(); return c => { foreach (var f in GalaxyWar.Factions) if (f != 4) Factions.Change(f, n(c), null); }; });
            E("morale", 'n', a => { var n = a.Num(); var why = a.Text("motivo"); return c => Morale.Change(n(c), why?.Invoke(c)); }, "motivo:t"); E("rinomanza", 'n', a => { var n = a.Num(); return c => Competitors.Renown(n(c)); }); E("vocazione", 's', a => { string k = a.Word(null, CallingIds, null); var n = a.Num("punti", 1); return c => Calling.Add(k, n(c)); }, "punti:n");
            E("trofeo", 't', a => { var t = a.Text(); var from = a.Text("origine"); return c => Trophies.Add(t(c), from(c)); }, "!origine:t"); E("nota", 't', a => { var t = a.Text(); return c => c.notes.Add(t(c)); }); E("ricorda", 'm', a => { string k = a.Name(); var t = a.Text("valore"); return c => c.v[k] = t(c); }, "!valore:t");
            // navi e battaglie
            E("navi_ostili", 'n', a => { var n = a.Num(); var name = a.Text("nome"); var sh = a.Num("forza", 0); return c => Foes(c, Math.Clamp(n(c), 0, 8), Math.Clamp(sh(c), -4, 4), name(c)); }, "!nome:t forza:n");
            E("sfidante", 't', a => { var name = a.Text(); bool elite = a.Yes("scelto"), low = a.Yes("senza_scudi"); return c => Duel(c, name(c), elite, low); }, "scelto:v senza_scudi:v");
            E("fronte", 'n', a => { var n = a.Num(); var f = Side(a); return c => { if (f(c) >= 0) GalaxyWar.Shift(f(c), n(c)); }; }, "fazione:s");
            // conseguenze che arrivano dopo, notizie, storie
            E("piu_avanti", 's', a => { string k = a.Word(null, LaterIds, null); var (lo, hi) = a.Range(0, 50, "salti"); var name = a.Text("nome"); var n = a.Num("quantita", 0); return c => Saga.Later(k, lo, hi, name?.Invoke(c) ?? "", "", n(c)); }, "!salti:i nome:t quantita:n");
            E("incontro", 's', a => { string id = a.Encounter(); var (lo, hi) = a.Range(0, 50, "salti"); var arg = a.Text("argomento"); bool with = a.Has("fazione"); var f = Side(a); return c => Saga.Later("incontro", lo, hi, id, arg?.Invoke(c) ?? "", with ? f(c) : 0); }, "!salti:i argomento:t fazione:s");
            E("notizia", 't', a => { var t = a.Text(); string k = a.Word("sezione", NewsIds, null); return c => News.Post(k, t(c)); }, "!sezione:s"); E("voce", 'v', a => _ => News.Rumor());
            E("storia", 's', a => { string id = a.Raw(); return c => Story(c, id); }); E("storia_conclusa", 't', a => { var t = a.Text(); bool good = a.Yes("lieto_fine"); return c => EndStory(c, t(c), good); }, "lieto_fine:v");
            // contratti, merci, legge
            E("taglia", 'v', a => { bool rumor = a.Yes("altrimenti_voce"); return c => { if (Contracts.PostBounty(c.power)) c.notes.Add("taglia sulla bacheca"); else if (rumor) News.Rumor(); }; }, "altrimenti_voce:v");
            E("offerta_trasporto", 's', a => { bool smuggle = a.Word(null, new[] { "contrabbando", "trasporto" }, null) == "contrabbando"; return c => c.notes.Add(Contracts.ForceTransport(smuggle).Split(':')[0]); });
            E("perdi_carico", 't', a => { var t = a.Text(); return c => Contracts.LoseCargo(t(c)); }); E("fiducia", 'n', a => { var n = a.Num(); var who = a.Text("committente"); return c => { string w = who(c); Saga.State.trust[w] = Contracts.Trust(w) + n(c); Saga.MarkDirty(); }; }, "!committente:t");
            E("sequestra_merci", 'm', a => { string k = a.Name(); return c => c.v[k] = Market.Confiscate(); }); E("perdi_merci", 'n', a => { var n = a.Real(); var why = a.Text("motivo"); string k = a.Name("in_memoria"); return c => { string l = Market.LoseShare(Math.Clamp(n(c), 0, 100) / 100, why(c)); if (k != null) c.v[k] = l; }; }, "!motivo:t in_memoria:m");
            E("ricercati", 'n', a => { var n = a.Num(); return c => Wanted.Heat(n(c)); }); E("fedina", 'n', a => { var n = a.Num(); return c => Wanted.Clear(n(c)); });
            // la galassia
            E("crisi", 'n', a => { var n = a.Num(); var why = a.Text("motivo"); return c => Crises.Contribute(n(c), why(c)); }, "!motivo:t"); E("minaccia", 'n', a => { var n = a.Real(); var why = a.Text("motivo"); return c => Threat.Add((float)n(c), why?.Invoke(c)); }, "motivo:t"); E("evacuazione", 'v', a => _ => Wonders.Evacuated());
            E("casa", 'v', a => _ => Home.Adopt()); E("prosperita", 'n', a => { var n = a.Num(); var why = a.Text("motivo"); return c => Home.Prosper(n(c), why?.Invoke(c)); }, "motivo:t"); E("regole", 's', a => { string k = a.Word(null, new[] { "tranquilla", "frontiera", "spietata" }, null); return c => Rules.Set(k); });
            E("rotta_porto", 'v', a => c => { int port = NearestPort(); if (port >= 0) { Contracts.Plot(port); c.notes.Add($"rotta verso il settore {Places.Of(port)}"); } });
            // esplorazione
            E("atlante", 'v', a => c => { if (c.poi != null) Disc(c); }); E("atlante_venduto", 'v', a => c => { Saga.State.atlasSold = Saga.State.discovered; Saga.MarkDirty(); }); E("frammento", 'n', a => { var n = a.Real(); return c => Frag(c, n(c) / 100); }); E("frammento_da", 't', a => { var t = a.Text(); return c => c.notes.Add(Exploration.Fragment(t(c))); });
            // personaggi, ufficiali, equipaggi concorrenti, specie
            E("rancore", 'n', a => { var n = a.Num(); return c => Mind(c, f => f.grudge = Math.Max(0, f.grudge + n(c))); });
            E("personaggio", 's', a => a.Word(null, new[] { "attacca", "in_debito", "ucciso" }, null) switch
            {
                "attacca" => c => { if (c.fig != null) Nemesis.Appear(c.ship, c.power, c.fig); },
                "in_debito" => c => Mind(c, f => { f.grudge = 0; f.memory = "debito"; }),
                _ => c => Mind(c, f => { f.alive = false; f.memory = "abbattuto"; if (Saga.State.contract is { kind: "taglia" } t && t.target == f.Full) Contracts.OnHunt(true, f); }),
            });
            E("ribelle", 'm', a => { string k = a.Name(); return c => { var f = Nemesis.Recruit(c.fac); c.v[k] = f?.Full ?? ""; if (f != null) c.notes.Add("nuovo personaggio: " + f.Full); }; });
            E("merito", 'n', a => { var n = a.Num(); var o = Whose(a); return c => { if (o(c) != null) Officers.Credit(o(c).cls, n(c)); }; }, "ufficiale:s"); E("infermeria", 'n', a => { var n = a.Num(); var o = Whose(a); return c => { if (o(c) == null) return; Officers.Wound(o(c), n(c)); c.notes.Add(o(c).last + " in infermeria"); }; }, "ufficiale:s");
            E("promozione", 's', a => { var o = a.Word(null, Who, null) == "secondo" ? (Func<Ctx, Officer>)(c => c.off2) : c => c.off; return c => { if (o(c) != null) Officers.Promote(o(c)); }; }); E("congedo", 's', a => { var o = a.Word(null, Who, null) == "secondo" ? (Func<Ctx, Officer>)(c => c.off2) : c => c.off; return c => { if (o(c) == null) return; Officers.Replace(o(c)); }; });
            E("concorrente_conosciuto", 'v', a => c => Rival(c, k => k.met = true)); E("concorrente_rapporto", 'n', a => { var n = a.Num(); return c => Rival(c, k => k.relation += n(c)); }); E("concorrente_punteggio", 'n', a => { var n = a.Num(); return c => Rival(c, k => k.score = Math.Max(0, k.score + n(c))); });
            E("comprensione", 'n', a => { var u = a.Num(); var s = a.Num("simpatia", 0); return c => { if (c.species != null) Species.Change(c.species, u(c), s(c)); }; }, "simpatia:n"); E("visita_specie", 'v', a => c => { if (c.species != null) { Species.Of(c.species).visits++; Saga.MarkDirty(); } });
        }
        // Uno sfidante solo: scelto (più forte) o colto di sorpresa, con gli scudi a terra.
        static void Duel(Ctx c, string name, bool elite, bool low)
        {
            var s = Director.Spawn(c.ship, Director.PickShip(c.power, 1), Director.Modifiers(c.power) | (elite ? 1 << (int)EShipModifierType.ELITE : 0), name); if (s == null) return;
            if (!low) c.notes.Add("duello"); else if (s.MyStats != null) { s.MyStats.ShieldsCurrent = 0; c.notes.Add("scudi nemici a zero"); }
        }
    }
}
