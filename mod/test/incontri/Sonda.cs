// La sonda: mette ogni incontro del catalogo in una serie di mondi diversi, ne esegue ogni esito di ogni scelta e scrive che cosa è successo.
// Uso: Sonda.dll <cartella degli incontri di serie> [cartella dei giocatori]. Lavora sul catalogo già montato (Encounters.Defs), quindi vale
// allo stesso modo per gli incontri scritti nel codice e per quelli nei file. La lancia mod/test/incontri/traccia.sh.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using Melchior;

static class Sonda
{
    const BindingFlags F = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic; static readonly Type E = typeof(Encounters);
    static object Campo(object o, string f) => (o is Type t ? t : o.GetType()).GetField(f, F).GetValue(o is Type ? null : o);
    static object Chiama(object d, params object[] a) { try { return ((Delegate)d).DynamicInvoke(a); } catch (TargetInvocationException e) { return "ECCEZIONE " + e.InnerException.GetType().Name; } }
    static object Metodo(string m, params object[] a) => E.GetMethod(m, F).Invoke(null, a);
    static void Semina(int s) => E.GetField("rng", F).SetValue(null, new Random(s));

    static readonly int[] Fazioni = { 1, -1, 2, 0, 5, 4, 1, 0, 2, 5, 3, 1 }; static readonly string[] Stagioni = { "", "regata", "caccia", "fiera", "tregua", "franco", "", "", "", "fiera", "", "" };
    static void Imposta(int n)
    {
        Mondo.Fatti.Clear(); Mondo.Potenza = new[] { 5f, 0, 8.5f, 13, 17, 3, 9, 6, 21, 11, 4, 5 }[n]; Mondo.Rapporti = new[] { 1, 0, 2, -1, 1, 3, 0, 1, -3, 1, 0, 1 }[n]; Mondo.Stagione = Stagioni[n]; Mondo.Livello = n % 4; Mondo.Talento = n % 3; Mondo.Bonus = 1 + n % 2 * 0.15f; Mondo.Dogane = n % 2 * 0.2f; Mondo.Rumore = n % 3 * 0.1f;
        Mondo.Stazioni = n % 5 != 4; Mondo.Taglie = n % 2 == 0; Mondo.Fronte = n != 3; Mondo.Ricerche = n % 3 == 1; Mondo.Accordo = n % 4 == 2; Mondo.CasaMia = n % 2 == 1; Mondo.Traditore = true; Mondo.Contrabbando = n % 3 != 1; Mondo.Valore = n % 2 * 4000; Mondo.Ricercati = n % 3; Mondo.BaseQui = n != 1;
        Mondo.Personaggio = n % 4 == 3 ? null : new Figure { role = n % 2 == 0 ? "pirata" : "ribelle", rank = 1 + n % 4, grudge = n % 5 }; Mondo.Primo = n == 1 ? null : new Officer { cls = 1 + n % 4, rank = n % 4 }; Mondo.Secondo = n == 1 ? null : new Officer { cls = 1 + (n + 1) % 4, rank = n % 4, first = "Ivo", last = "Serra" };
        Mondo.Concorrente = n == 1 ? null : new Competitor { met = n % 3 != 0, relation = new[] { 0, 40, -40 }[n % 3], score = 3 + n * 4 };
        var s = Saga.State = new SagaState { onore = n * 2, infamia = n % 5, discovered = 4 + n * 3, sinceRest = n }; s.wanted.heat = 21 + n * 5; if (n % 3 == 2) s.stories.AddRange(new[] { "fantasma", "debito", "erede" }); string merce = new[] { "", "trasporto", "ambasciata", "contrabbando", "", "contrabbando", "", "", "contrabbando", "", "ambasciata", "" }[n]; if (merce.Length > 0) s.contract = new ContractOffer { kind = merce, target = "Un carico" }; if (n == 6 && Mondo.Personaggio != null) s.contract = new ContractOffer { kind = "taglia", target = Mondo.Personaggio.Full };
        if (Mondo.Personaggio != null) s.captive = Mondo.Personaggio.Full; s.hunt = new Caccia { vendetta = n % 2 == 0 }; if (n % 2 == 0) s.lairs.Add(new Lair()); if (n % 3 == 0) s.trust["Gilda dei Mercanti"] = 2;
        Crises.Cur = n % 3 == 0 ? new CrisisState { kind = n == 3 ? "guerra" : "epidemia" } : null; Threat.T = new ThreatState { stage = n % 3 }; Species.S = new SpeciesState { contact = n % 3 != 0, attitude = new[] { 0, 40, -50 }[n % 3], understanding = n * 9 };
        Leaders.Pending = new(); Ports.Offered = new(); Lives.Pending = new(); Market.Deal = new SkyDeal { want = n % 2 == 0 ? "b" : "" }; Derelicts.Pending = new(); Mysteries.Pending = new SignalState { decode = n * 10 }; Mysteries.PendingDig = new(); Passengers.Focus = new(); Passengers.TransferKind = n % 2 == 0 ? "profughi" : "pellegrini"; Passengers.PrepareOffers();
        Stations.V.Clear(); foreach (var x in Stations.SysIds) Stations.V["dmx_" + x] = 12 * (n % 4); Stations.V["core_stress"] = 20 + n * 8; Stations.Nave.MyStats = new PLShipStats { HullCurrent = 80 * (n + 1) }; PLServer.Instance.CurrentCrewCredits = n == 5 ? 500 : 20000; Director.Ultima = null;
        PLServer.Qui = new PLSectorInfo { MySPI = new PLPersistent { Faction = Fazioni[n] } }; var porto = new PLSectorInfo { ID = 77, VisualIndication = ESectorVisualIndication.PORTO }; var mezzo = new PLSectorInfo { ID = 76 }; mezzo.Neighbors.Add(porto); if (n != 7) PLServer.Qui.Neighbors.Add(mezzo);
    }
    static object Contesto(string id, int n)
    {
        Semina(n); object c = Metodo("NewCtx", Stations.Nave); var v = (Dictionary<string, string>)Campo(c, "v"); v["arg"] = id is "debito_2" or "debito_3" ? "8000" : id is "nave_catturata" or "scorta" or "resa_offerta" ? "5" : "Nuova Ravenna"; v["argf"] = Fazioni[n] is 3 or 4 or -1 ? "0" : Fazioni[n].ToString();
        void Set(string f, object x) => c.GetType().GetField(f, F).SetValue(c, x); Set("fig", Mondo.Personaggio); Set("port", true); if (id.StartsWith("luogo_")) { Set("poi", id[6..]); Set("poiName", "il Colosso"); }
        return c;
    }
    // Che cosa resta cambiato, oltre ai fatti annotati.
    static string Stato(object c)
    {
        var s = Saga.State; var f = Mondo.Personaggio; var k = Mondo.Concorrente;
        return $"crediti {PLServer.Instance.CurrentCrewCredits}; scafo {Stations.Nave.MyStats.HullCurrent:0.###}; onore {s.onore}; infamia {s.infamia}; storie {string.Join(",", s.stories)}; atlante {s.atlasSold}; prigioniero {s.captive}; indizi {s.mole.clues}; rifiutate {string.Join(",", s.campaignsFailed)}; fiducia {string.Join(",", s.trust.Select(x => x.Key + x.Value))}; " +
            $"sistemi {string.Join(",", Stations.V.Select(x => $"{x.Key}={x.Value:0.###}"))}; personaggio {(f == null ? "-" : $"{f.grudge} {f.memory} {f.alive}")}; concorrente {(k == null ? "-" : $"{k.met} {k.relation} {k.score}")}; visite {Species.S.visits}; scudi nemici {Director.Ultima?.MyStats.ShieldsCurrent}; note {string.Join("|", (List<string>)Campo(c, "notes"))}";
    }

    static int Main(string[] a)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture; var o = Console.Out;
        var carica = E.GetMethod("Load", F); if (carica != null) carica.Invoke(null, new object[] { a[0], a.Length > 1 ? a[1] : "" }); foreach (var x in Plugin.L.Avvisi) Console.Error.WriteLine("AVVISO " + x);
        var defs = ((IEnumerable)Campo(E, "Defs")).Cast<object>().OrderBy(d => (string)Campo(d, "id"), StringComparer.Ordinal).ToList();
        foreach (var d in defs)
        {
            string id = (string)Campo(d, "id"); o.WriteLine($"# {id}"); o.WriteLine($"titolo {Campo(d, "title")}; porto {Campo(d, "portOnly")}; bordo {Campo(d, "onboard")}; si ripresenta {Ripresenta(d, id)}");
            for (int n = 0; n < Fazioni.Length; n++)
            {
                object Nuovo() { Imposta(n); return Contesto(id, n); }
                var c = Nuovo(); o.WriteLine($"[{n}] peso {(double)Metodo("Wt", E.GetMethod("Wt", F).GetParameters().Length == 1 ? new[] { d } : new[] { d, c }):0.######}; in gioco {(Peso(d) > 0 ? "da solo" : "a richiesta")}");
                string quando = ""; for (int g = 0; g < 6; g++) { Semina(g * 7 + n); quando += Chiama(Campo(d, "when"), c) is true ? "s" : "n"; } o.WriteLine($"[{n}] quando {quando}"); if (!quando.Contains('s')) continue;
                Array Prepara(out object ctx) { ctx = Nuovo(); Semina(n + 50); Chiama(Campo(d, "setup"), ctx); return ((IEnumerable)Chiama(Campo(d, "choices"), ctx)).Cast<object>().Where(x => x != null).Take(4).ToArray(); }
                var scelte = Prepara(out c); Semina(n); string testo = (string)Chiama(Campo(d, "text"), c);
                // Prima il testo di questa visita si estraeva a ogni lettura e cambiava sotto gli occhi; ora si sceglie una volta: qui conta che sia uno dei tre.
                if (id == "base_visita") testo = Mondo.BaseQui && new[] { "Il responsabile di Avamposto Uno ci viene incontro con il rapporto in mano: i coloni lavorano sodo, ma chiedono qualcosa.", "A Avamposto Uno c'è aria di festa: è arrivata la nave che l'ha fondata.", "Avamposto Uno cresce: nuove famiglie, nuovi moduli, qualche problema nuovo." }.Contains(testo) ? "(uno dei tre)" : testo;
                o.WriteLine($"[{n}] testo {testo}"); var auto = (Delegate)Campo(d, "auto"); o.WriteLine($"[{n}] senza risposta {(auto == null ? "-" : Chiama(auto, c))}");
                for (int i = 0; i < scelte.Length; i++)
                {
                    var x = scelte.GetValue(i); var esiti = (Array)Campo(x, "outs"); o.WriteLine($"[{n}.{i}] «{Campo(x, "label")}» richiede [{Campo(x, "req")}] costo {Campo(x, "cost")} tono [{Campo(x, "tone")}] possibile {Metodo("Check", c, x)}"); if ((string)Campo(x, "req") == "nulla") continue; // si vede ma non si sceglie mai
                    for (int j = 0; j < esiti.Length; j++) for (int g = 0; g < 3; g++)
                    {
                        var e = ((Array)Campo(Prepara(out var c2).GetValue(i), "outs")).GetValue(j); Mondo.Fatti.Clear(); Semina(g * 13 + 1); var r = Chiama(Campo(e, "run"), c2);
                        o.WriteLine($"[{n}.{i}.{j}/{g}] {Campo(e, "w"):0.####} → {r} || {string.Join("; ", Mondo.Fatti)} || {Stato(c2)}");
                    }
                }
            }
        }
        return 0;
    }
    static double Peso(object d) => (double)Campo(d, "weight");
    static bool Ripresenta(object d, string id) { var f = d.GetType().GetField("follow", F); return f != null ? (bool)f.GetValue(d) : ((HashSet<string>)Campo(E, "Follow")).Contains(id); }
}
