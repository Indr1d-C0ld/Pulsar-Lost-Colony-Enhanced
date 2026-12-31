// Gli incontri che restano nel codice: 37, tutti legati a un altro sistema del mod che li apre, ne fornisce i testi o ne esegue l'esito
// (passeggeri, indagini e scavi, relitti, commercio in volo, banca, udienze, ordini dei porti, cacce, reclute, abbordaggi, campagne,
// il traditore, le basi). Tutti gli altri sono nei file JSON di mod/incontri: un incontro nuovo si scrive lì.
using System;
using System.Collections.Generic;
using System.Linq;

namespace Melchior
{
    public static partial class Encounters
    {
        static readonly List<Def> Defs = new()
        {
            // ---- campagne delle fazioni
            new Def
            {
                id = "campagna", auto = _ => -1, title = "Una convocazione", weight = 2, when = c => Campaigns.Candidate() >= 0,
                setup = c => c.v["f"] = Campaigns.Candidate().ToString(),
                text = c => Campaigns.Stories[int.Parse(c.v["f"])].brief + $" «{Campaigns.Stories[int.Parse(c.v["f"])].title}» è un incarico in tre atti, e chi lo porta a termine riceve la più alta onorificenza della {GalaxyWar.Name(int.Parse(c.v["f"]))}.",
                choices = c => new[]
                {
                    C("Accettare l'incarico", "onore", O(1, x => { Campaigns.Begin(int.Parse(x.v["f"])); return "Si comincia. Il comando trasmette le coordinate."; })),
                    C("Chiedere tempo", "", O(1, x => "«Vi aspetteremo. Non troppo a lungo.»")),
                    C("Declinare", "", O(1, x => { int f = int.Parse(x.v["f"]); Saga.State.campaignsFailed.Add(f); Rep(x, f, -3); Saga.MarkDirty(); return "«Ci dispiace. Troveremo qualcun altro.»"; })),
                },
            },
            new Def
            {
                id = "campagna_dilemma", follow = true, auto = c => c.v["argf"] is "2" or "5" ? 1 : 0, title = "Il secondo atto", weight = 0,
                text = c => Campaigns.Stories.TryGetValue(int.Parse(c.v["argf"]), out var st) ? st.dilemma : "",
                choices = c =>
                {
                    int f = int.Parse(c.v["argf"]); string F = GalaxyWar.Name(f);
                    return f switch
                    {
                        0 => new[]
                        {
                            C("Consegnarlo al Comando", "", O(1, x => { Rep(x, f, 5); Campaigns.Act3(); return "Il Comando ringrazia. Troveremo il comandante da soli."; })),
                            C("Accettare lo scambio: libertà per l'informazione", "", O(1, x => { Fame(x, 1, 0); Campaigns.Act3(); return "L'ufficiale mantiene la parola: le coordinate sono giuste."; })),
                            C("Liberarlo senza condizioni", "onore", O(1, x => { Fame(x, 2, 0); Rep(x, f, -4); Campaigns.Act3(); return "«Perché?» chiede. «Perché la guerra finirà, un giorno.» Il Comando storce il naso, ma la campagna continua."; })),
                        },
                        1 => new[]
                        {
                            C("Rispettare la volontà del Commodoro", "", O(1, x => { Rep(x, f, 5); Campaigns.Act3(); return "Il figlio resta in cella. Il Commodoro non lo nomina più."; })),
                            C("Organizzare l'incontro fra padre e figlio", "onore", O(0.7, x => { Fame(x, 3, 0); Rep(x, f, 10); Campaigns.Act3(); return "Un'ora chiusi in una sala. Ne escono insieme, in silenzio, e il Commodoro vi stringe la mano più a lungo del necessario."; }), O(0.3, x => { Fame(x, 2, 0); Rep(x, f, -5); Campaigns.Act3(); return "L'incontro finisce male. Il Commodoro non vi perdona l'iniziativa, ma l'onore va servito."; })),
                        },
                        2 => new[]
                        {
                            C("Consegnare i dati alla W.D.", "infamia", O(1, x => { Rep(x, f, 6); Fame(x, 0, 1); Campaigns.Act3(); return "I dati spariscono negli archivi del Consiglio. Nessuno ne parlerà mai."; })),
                            C("Cancellarli", "", O(1, x => { Campaigns.Act3(); return "Cancellati. Non è giustizia, ma non è nemmeno complicità."; })),
                            C("Farli trapelare", "onore", O(1, x => { Fame(x, 4, 0); Rep(x, f, -20); Campaigns.Abort("i dati sono stati resi pubblici"); News.Post("fronte", "Scandalo alla W.D. Corporation: esperimenti su una colonia ignara. Le prove arrivano da un equipaggio indipendente."); return "La galassia saprà. La W.D. chiude il contratto e, per un po', anche le sue porte."; })),
                        },
                        _ => new[]
                        {
                            R("scienza", "Ricontrollare i calcoli", "onore", O(0.6, x => { Fame(x, 2, 0); Campaigns.Act3(); return "I calcoli reggono: Aurora è sicura. I sabotatori si sbagliavano, ma in buona fede."; }), O(0.4, x => { Fame(x, 3, 0); Rep(x, f, 5); Campaigns.Act3(); return "C'era un errore. Lo correggiamo insieme alla Polytechnic: Aurora sarà sicura davvero."; })),
                            C("Fidarsi della Polytechnic", "", O(1, x => { Campaigns.Act3(); return "La Polytechnic sa quello che fa. Si spera."; })),
                            C("Liberare i sabotatori", "", O(1, x => { Fame(x, 1, 0); Rep(x, f, -10); Campaigns.Abort("abbiamo liberato i sabotatori"); return "La Polytechnic considera chiusa la collaborazione."; })),
                        },
                    };
                },
            },
            new Def
            {
                id = "prigioniero", follow = true, title = "Un prigioniero a bordo", weight = 0, when = c => Nemesis.Find(Saga.State.captive) != null,
                setup = c => c.v["chi"] = Saga.State.captive,
                text = c => $"{c.v["chi"]} è nella cella di sicurezza. Il Comando di Flotta pagherebbe per la consegna; la sua banda pagherebbe di più per il ritorno. E poi c'è la coscienza del capitano.",
                choices = c => new[]
                {
                    C("Consegnare alle autorità", "onore", O(1, x => { var f = Nemesis.Find(x.v["chi"]); Cr(x, 1500 + f.rank * 1000); Fame(x, 2, 0); Trophies.Add($"Cattura di {f.Full}", "personaggio catturato"); News.Post("taglie", $"La «{Ship()}» ha consegnato {f.Full} alla giustizia. Senza sparare un colpo di troppo."); Saga.State.captive = ""; return "Il Comando ringrazia, e la galassia ha un problema in meno."; })),
                    C("Chiedere un riscatto alla sua banda", "infamia", O(1, x => { var f = Nemesis.Find(x.v["chi"]); Cr(x, 3000 + f.rank * 1500); Fame(x, 0, 2); Nemesis.Release(f, "sfregiato", f.grudge + 4); Saga.State.captive = ""; return $"Il riscatto arriva puntuale. Prima di andarsene, {f.first} ci guarda come si guarda un debito da riscuotere."; })),
                    C("Lasciare andare", "onore", O(1, x => { var f = Nemesis.Find(x.v["chi"]); Fame(x, 3, 0); Nemesis.Release(f, "debito", 0); Saga.State.captive = ""; return "Una capsula, coordinate di un porto, nessuna condizione. Forse un giorno ce ne ricorderemo entrambi."; })),
                },
            },
            // ---- passeggeri
            new Def
            {
                id = "pax_offerta", title = "Cercano un passaggio", weight = 2.2, portOnly = true, when = c => c.port && Passengers.Capacity - Passengers.Aboard > 0,
                setup = c => Passengers.PrepareOffers(),
                text = c => Passengers.Offers.Count == 0 ? "Al molo nessuno cerca un passaggio, oggi." : $"Al molo c'è chi cerca un passaggio (cabine libere: {Passengers.Capacity - Passengers.Aboard}). " + string.Join(" ", Passengers.Offers.Select((o, i) => $"{(char)('A' + i)}) {Passengers.Describe(o)}.")),
                choices = c =>
                {
                    var l = new List<Choice>();
                    for (int i = 0; i < Passengers.Offers.Count && i < 2; i++) { int k = i; var o = Passengers.Offers[i]; l.Add(C($"Imbarcare {(o.count == 1 ? o.leader : o.name)} ({o.pay} cr)", o.illegal ? "infamia" : o.kind is "profughi" or "pellegrini" ? "onore" : "", O(1, x => Passengers.Board(k)))); }
                    if (Passengers.Offers.Count == 2 && Passengers.Offers.Sum(o => o.count) <= Passengers.Capacity - Passengers.Aboard) l.Add(C("Imbarcare tutti", "", O(1, x => { var a = Passengers.Board(0); var b = Passengers.Board(0); return a + " " + b; })));
                    l.Add(C("Nessun passeggero, grazie", "", O(1, x => { Passengers.Offers.Clear(); return "Le cabine restano vuote."; })));
                    return l.ToArray();
                },
            },
            new Def
            {
                id = "pax_trasbordo", title = "Un trasbordo in volo", weight = 0, when = c => Passengers.TransferKind.Length > 0,
                text = c => Passengers.TransferKind == "profughi" ? "La nave che abbiamo chiamato è stracolma di profughi: chiedono se possiamo prenderne qualcuno a bordo fino a un porto sicuro. Pagano quel che possono." : "I pellegrini chiedono un passaggio per alcuni dei loro: la loro nave è lenta e la festa non aspetta.",
                choices = c => new[]
                {
                    C("Prenderli a bordo", "onore", O(1, x => { var g = Passengers.Transfer(Passengers.TransferKind); Passengers.TransferKind = ""; return g == null ? "Non abbiamo cabine libere per loro." : $"Trasbordo completato: {Passengers.Label(g)}, per il settore {Places.Of(g.dest)}."; })),
                    C("Non possiamo", "", O(1, x => { Passengers.TransferKind = ""; return "Ci salutano lo stesso, e ripartono."; })),
                },
            },
            new Def
            {
                id = "pax_malato", title = "Un passeggero sta male", weight = 0, when = c => Passengers.Focus != null,
                text = c => $"Uno dei passeggeri ({Passengers.Label(Passengers.Focus)}) ha la febbre alta, e gli altri hanno paura che sia contagioso.",
                choices = c => new[]
                {
                    C("Un medicinale dalla dispensa", "onore", O(1, x => Passengers.Treat("medicine"))),
                    R("scienza", "La Scienza lo visita", "", O(1, x => Passengers.Treat("scienza"))),
                    C("Che si arrangi", "infamia", O(1, x => Passengers.Treat("ignora"))),
                },
            },
            new Def
            {
                id = "pax_lite", title = "Lite in corridoio", weight = 0, when = c => Passengers.Focus != null,
                text = c => $"{Passengers.Focus.leader} ha litigato con un membro dell'equipaggio per una cabina, un pasto, un'occhiata. Ora tutti aspettano di vedere cosa farà il capitano.",
                choices = c => new[]
                {
                    C("Ascoltare tutti e mediare", "onore", O(1, x => Passengers.Quarrel("media"))),
                    C("Separarli e chiudere la questione", "", O(1, x => Passengers.Quarrel("separa"))),
                    C("Un giorno in cella per il passeggero", "infamia", O(1, x => Passengers.Quarrel("punisci"))),
                },
            },
            new Def
            {
                id = "pax_clandestino", title = "Un clandestino", weight = 0, when = c => true,
                text = c => "Fra le casse della stiva salta fuori qualcuno che non ha mai comprato un biglietto: magro, affamato, e molto spaventato.",
                choices = c => new[]
                {
                    C("Dargli un lavoro a bordo", "onore", O(1, x => Passengers.Stowaway("arruola"))),
                    C("Lasciarlo al prossimo porto", "", O(1, x => Passengers.Stowaway("porto"))),
                    C("Una capsula di salvataggio, e via", "infamia", O(1, x => Passengers.Stowaway("capsula"))),
                },
            },
            new Def
            {
                id = "pax_nascita", title = "Una nascita a bordo", weight = 0, when = c => Passengers.Focus != null,
                text = c => $"Fra i passeggeri ({Passengers.Label(Passengers.Focus)}) c'è una donna incinta, e il bambino ha deciso di non aspettare il porto.",
                choices = c => new[]
                {
                    C("Tutti in infermeria: festa grande dopo", "onore", O(1, x => Passengers.Birth("nome"))),
                    C("Il medico di bordo se ne occupa", "", O(1, x => Passengers.Birth("medico"))),
                },
            },
            new Def
            {
                id = "pax_deviazione", title = "Una richiesta speciale", weight = 0, when = c => Passengers.Focus != null,
                text = c => $"{Passengers.Focus.leader} chiede di cambiare destinazione: un affare urgente in un porto vicino. Offre un compenso più alto.",
                choices = c => new[]
                {
                    C("Accettare la deviazione", "", O(1, x => Passengers.Detour(true))),
                    C("Si va dove si era detto", "", O(1, x => Passengers.Detour(false))),
                },
            },
            new Def
            {
                id = "pax_ricercato", title = "Cercano il nostro passeggero", weight = 0, when = c => Passengers.Focus != null,
                text = c => $"Una nave di cacciatori di taglie ci chiama: sanno che a bordo c'è {Passengers.Focus.leader}, e vogliono che glielo consegniamo.",
                choices = c => new[]
                {
                    C("Consegnarlo e incassare la taglia", "", O(1, x => Passengers.Hunted("consegna"))),
                    C("Pagare perché se ne vadano (800 crediti)", "", O(1, x => Passengers.Hunted("paga"))),
                    C("Negare tutto", "onore", O(1, x => Passengers.Hunted("nega"))),
                },
            },
            new Def
            {
                id = "pax_spia", title = "Una spia a bordo", weight = 0, when = c => Passengers.Focus != null,
                text = c => $"La Scienza nota accessi notturni ai registri di navigazione: è {Passengers.Focus.leader}, uno dei passeggeri.",
                choices = c => new[]
                {
                    C("Arrestarlo e consegnarlo alle autorità", "onore", O(1, x => Passengers.Spy("arresta"))),
                    C("Farne un doppiogiochista", "infamia", O(1, x => Passengers.Spy("doppio"))),
                    C("Lasciargli copiare registri falsi", "", O(1, x => Passengers.Spy("finge"))),
                },
            },
            // ---- indagini: siti dei segnali, scavi, proposte dell'Accademia
            new Def
            {
                id = "indagine_sos", title = "La nave dell'SOS", weight = 0, when = c => Mysteries.Pending != null,
                text = c => $"Eccola: la «{Mysteries.Pending.ship}», alla deriva da anni, luci di emergenza ancora accese. " + (Mysteries.Pending.decode >= 100 ? "Abbiamo il codice d'accesso dal messaggio decifrato." : Mysteries.Pending.decode >= 60 ? "Il messaggio parlava di «dormienti» a bordo." : "Non sappiamo cosa ci sia dentro."),
                choices = c => new[]
                {
                    R("ingegneria", "Squadra d'abbordaggio, con calma", "", O(1, x => Mysteries.Resolve("metodico", (a, b) => Lt(a, b, "indagine"), cr => Cr(x, cr)))),
                    R("scienza", "Scansione dei criosonni prima di entrare", "", O(1, x => Mysteries.Resolve("metodico", (a, b) => Lt(a, b, "indagine"), cr => Cr(x, cr)))),
                    C("Entrata rapida: prendere quel che si può", "", O(1, x => Mysteries.Resolve("rapido", (a, b) => Lt(a, b, "indagine"), cr => Cr(x, cr)))),
                    C("Lasciarla riposare", "", O(1, x => { Mysteries.Pending = null; return "Certe navi è meglio lasciarle al loro silenzio."; })),
                },
            },
            new Def
            {
                id = "indagine_faro", title = "Il faro antico", weight = 0, when = c => Mysteries.Pending != null,
                text = c => $"Il faro {Mysteries.Of(Mysteries.Pending)} pulsa davanti a noi, come ha fatto per millenni. Sotto, nella roccia, si intravedono strutture sepolte.",
                choices = c => new[]
                {
                    R("scienza", "Registrare e studiare il faro", "", O(1, x => Mysteries.Resolve("metodico", (a, b) => Lt(a, b, "indagine"), cr => Cr(x, cr)))),
                    C("Avvicinarsi e attraccare subito", "", O(1, x => Mysteries.Resolve("rapido", (a, b) => Lt(a, b, "indagine"), cr => Cr(x, cr)))),
                },
            },
            new Def
            {
                id = "indagine_numeri", title = "Il deposito dei numeri", weight = 0, when = c => Mysteries.Pending != null,
                text = c => "All'origine dei numeri c'è un piccolo contenitore ancorato a un asteroide, con un tastierino e nessun nome. " + (Mysteries.Pending.decode >= 100 ? "Abbiamo la combinazione." : "La combinazione non l'abbiamo decifrata per intero."),
                choices = c => new[]
                {
                    R("ingegneria", "Disinnescare con cura e aprire", "", O(1, x => Mysteries.Resolve("metodico", (a, b) => Lt(a, b, "indagine"), cr => Cr(x, cr)))),
                    C("Forzare il deposito", "", O(1, x => Mysteries.Resolve("rapido", (a, b) => Lt(a, b, "indagine"), cr => Cr(x, cr)))),
                    C("Lasciarlo dov'è", "", O(1, x => { Mysteries.Pending = null; return "Qualcuno tornerà a prenderlo. O forse no."; })),
                },
            },
            new Def
            {
                id = "indagine_eco", title = "L'eco gravitazionale", weight = 0, when = c => Mysteries.Pending != null,
                text = c => "Lo spazio si piega davanti alla prua: le stelle sullo sfondo ondeggiano come sotto l'acqua. " + (Mysteries.Pending.decode >= 60 ? "Conosciamo la forma dell'anomalia." : "Non sappiamo quanto sia profonda."),
                choices = c => new[]
                {
                    R("pilota", "Manovrare ai margini e misurare", "", O(1, x => Mysteries.Resolve("metodico", (a, b) => Lt(a, b, "indagine"), cr => Cr(x, cr)))),
                    R("scienza", "Sonde e misure da lontano", "", O(1, x => Mysteries.Resolve("metodico", (a, b) => Lt(a, b, "indagine"), cr => Cr(x, cr)))),
                    C("Entrarci dentro per misure migliori", "", O(1, x => Mysteries.Resolve("rapido", (a, b) => Lt(a, b, "indagine"), cr => Cr(x, cr)))),
                },
            },
            new Def
            {
                id = "indagine_canto", title = "Il canto", weight = 0, when = c => Mysteries.Pending != null,
                text = c => "Il canto è ovunque: negli altoparlanti, nello scafo, nei denti. Ci sta chiedendo qualcosa.",
                choices = c => new[]
                {
                    R("scienza", "Rispondere con la grammatica che abbiamo decifrato", "", O(1, x => Mysteries.Resolve("metodico", (a, b) => Lt(a, b, "indagine"), cr => Cr(x, cr)))),
                    C("Rispondere d'istinto", "", O(1, x => Mysteries.Resolve("rapido", (a, b) => Lt(a, b, "indagine"), cr => Cr(x, cr)))),
                    C("Ascoltare in silenzio e andarsene", "", O(1, x => { Mysteries.Pending = null; Morale.Change(2, null); return "Ascoltiamo finché il canto non si spegne. Nessuno dimenticherà."; })),
                },
            },
            new Def
            {
                id = "indagine_futuro", title = "La trasmissione impossibile", weight = 0, when = c => Mysteries.Pending != null,
                text = c => "All'origine non c'è niente: solo un piccolo trasmettitore con il nostro stemma, consumato da anni che non abbiamo ancora vissuto.",
                choices = c => new[]
                {
                    C("Ascoltare il messaggio fino in fondo", "", O(1, x => Mysteries.Resolve("metodico", (a, b) => Lt(a, b, "indagine"), cr => Cr(x, cr)))),
                },
            },
            new Def
            {
                id = "scavo", title = "Rovine da scavare", weight = 0, when = c => Mysteries.PendingDig != null,
                text = c => $"{Mysteries.Cap(Mysteries.PendingDig.name)}: strutture sepolte, {3 - Mysteries.PendingDig.strata} strati ancora intatti. Scavare richiede tempo nel settore, e il rumore attira visite.",
                choices = c => new[]
                {
                    R("scienza", "Scavo metodico (circa due minuti)", "", O(1, x => Mysteries.BeginDig("metodico"))),
                    C("Scavo rapido (meno di un minuto, si rompe qualcosa)", "", O(1, x => Mysteries.BeginDig("rapido"))),
                    C("Non ora", "", O(1, x => Mysteries.BeginDig("via"))),
                },
            },
            new Def
            {
                id = "scavo_origine", title = "Il mondo d'origine", weight = 0, when = c => Mysteries.PendingDig != null,
                text = c => $"{Mysteries.Cap(Mysteries.PendingDig.name)}. Dopo tutto quello che abbiamo letto, essere qui fa un certo effetto. I custodi non ci lasceranno lavorare in pace.",
                choices = c => new[]
                {
                    R("scienza", "Scavo metodico, sotto la nostra protezione", "", O(1, x => Mysteries.BeginDig("metodico"))),
                    C("Scavo rapido, prima che arrivino altri custodi", "", O(1, x => Mysteries.BeginDig("rapido"))),
                    C("Prima ripulire il settore", "", O(1, x => Mysteries.BeginDig("via"))),
                },
            },
            new Def
            {
                id = "spedizione_rivale", title = "Una spedizione rivale", weight = 0,
                text = c => $"Mentre scaviamo arriva {Mysteries.rivalName}. Sono gentili, armati di scanner e di pazienza, e hanno tutta l'aria di voler restare.",
                choices = c => new[]
                {
                    C("Condividere il sito", "onore", O(1, x => Mysteries.Rivals("condividi"))),
                    C("Pagarli perché se ne vadano (600 crediti)", "", O(1, x => Mysteries.Rivals("paga"))),
                    C("Intimar loro di andarsene", "infamia", O(1, x => Mysteries.Rivals("intima"))),
                    C("Gareggiare: scavare più in fretta", "", O(1, x => Mysteries.Rivals("corsa"))),
                },
            },
            new Def
            {
                id = "accademia_segnale", title = "Un'indagine per l'Accademia", weight = 0,
                text = c => "I ricercatori dell'Accademia delle Scienze hanno captato un segnale che non riescono a rintracciare: le loro navi sono lente. Ci affidano i loro rilevamenti, e pagano bene.",
                choices = c => new[]
                {
                    C("Accettare l'indagine", "onore", O(1, x => { var r = Mysteries.AcademyOffer(); return r.Length > 0 ? $"Accettato: {r}. Il segnale è nella scheda Indagini della Scienza." : "Il segnale si è già spento. Peccato."; })),
                    C("Non abbiamo tempo", "", O(1, x => "I ricercatori annuiscono, delusi.")),
                },
            },
            // ---- relitti alla deriva
            new Def
            {
                id = "relitto", title = "Un relitto alla deriva", weight = 0, when = c => Derelicts.Pending != null,
                text = c => $"{Derelicts.Pending.name} galleggia davanti a noi: luci d'emergenza, squarci nello scafo, nessun segno di vita. Il teletrasporto è pronto. Come procediamo?",
                choices = c => new[]
                {
                    R("ingegneria", "Squadra d'ingegneria, con calma", "", O(1, x => Derelicts.Explore("ingegneria", (a, b) => { var g = global::Melchior.Loot.Grant(Stations.MyShip, a, b, "relitto"); return g != null ? g.Name : ""; }, cr => Cr(x, cr)))),
                    R("scienza", "Prima una scansione completa", "", O(1, x => Derelicts.Explore("scienza", (a, b) => { var g = global::Melchior.Loot.Grant(Stations.MyShip, a, b, "relitto"); return g != null ? g.Name : ""; }, cr => Cr(x, cr)))),
                    C("Assalto rapido: prendere e scappare", "", O(1, x => Derelicts.Explore("assalto", (a, b) => { var g = global::Melchior.Loot.Grant(Stations.MyShip, a, b, "relitto"); return g != null ? g.Name : ""; }, cr => Cr(x, cr)))),
                    C("Lasciarlo stare", "", O(1, x => { Derelicts.Pending = null; return "Certi relitti è meglio non svegliarli."; })),
                },
            },
            // ---- commercio in volo e banca della Gilda
            new Def
            {
                id = "commercio_volo", title = "Un affare in volo", weight = 0, when = c => Market.Deal != null,
                text = c => { var d = Market.Deal; return $"La «{d.ship}» affianca la nostra nave: «Abbiamo {d.qty} casse di {Market.Low(Market.G(d.good).name)}, {d.price} crediti l'una, meno che in porto.»" + (d.want.Length > 0 ? $" E comprerebbero il nostro carico di {Market.Low(Market.G(d.want).name)} a {d.buyBack} crediti la cassa." : ""); },
                choices = c => new[]
                {
                    C("Comprare tutto", "", O(1, x => Market.SkyBuy(99))),
                    C("Comprarne cinque casse", "", O(1, x => Market.SkyBuy(5))),
                    Market.Deal?.want.Length > 0 ? C("Vendere loro il nostro carico", "", O(1, x => Market.SkySell())) : null,
                    C("Niente affari oggi", "", O(1, x => { Market.Deal = null; return "«Peccato. Buona rotta!»"; })),
                },
            },
            new Def
            {
                id = "banca", title = "Lo sportello della Gilda", weight = 0.8, portOnly = true, when = c => c.port && (Saga.State.bank == null || Saga.State.bank.owed <= 0),
                text = c => "Allo sportello della Gilda dei Mercanti un impiegato sorride troppo: «Un prestito, capitano? Al due per cento a salto, scadenza fra quindici salti. Gli esattori, poi, non sono gente paziente.»",
                choices = c => new[]
                {
                    C("Chiedere 5.000 crediti", "", O(1, x => Market.Borrow(5000))),
                    C("Chiedere 15.000 crediti", "", O(1, x => Market.Borrow(15000))),
                    C("No, grazie", "", O(1, x => "«Torni quando vuole. La Gilda è sempre qui.»")),
                },
            },
            // ---- udienza con il capo di una fazione
            new Def
            {
                id = "udienza", title = "Un'udienza", weight = 0, when = c => Leaders.Pending != null,
                text = c => { var l = Leaders.Pending; return $"{l.name}, {Leaders.Title(l.faction).ToLowerInvariant()}, ci riceve nel suo ufficio al porto. È {Leaders.TemperName(l.temper)}, e si vede: " + (l.temper switch { "falco" => "parla solo di fronti e di nemici.", "mercante" => "parla di rotte, di prezzi, di porti affamati.", "zelota" => "parla degli Infetti come di una piaga da estirpare.", _ => "parla di tregue, di vertici, di guerre da evitare." }) + " Ha un incarico per noi."; },
                choices = c => new[] { C("Accettare l'incarico", "onore", O(1, x => Leaders.AcceptTask())), C("Declinare con rispetto", "", O(1, x => { Leaders.Pending = null; return "«Un'altra volta, capitano. La mia porta resta aperta.»"; })) },
            },
            // ---- ordini dei porti
            new Def
            {
                id = "ordine_porto", title = "Un ordine del porto", weight = 0, when = c => Ports.Offered != null,
                text = c => { var o = Ports.Offered; return $"Il capo del porto ha un lavoro per noi: {o.qty} casse di {Market.Low(Market.G(o.good).name)} da consegnare al porto del settore {Places.Of(o.to)} entro il salto {o.until}. Compenso: {o.reward} crediti, oltre al prezzo della merce. Se non arriviamo in tempo, se ne ricorderanno."; },
                choices = c => new[] { C("Accettare l'ordine", "", O(1, x => Ports.AcceptOrder())), C("Non ora", "", O(1, x => { Ports.Offered = null; return "«Peccato. Troverò qualcun altro.»"; })) },
            },
            // ---- taglie, vendette e prestiti nati dalle vite dei capitani
            new Def
            {
                id = "taglia_capitano", follow = true, title = "Una taglia sulla Frontiera", weight = 0, when = c => Saga.State.hunt != null && !Saga.State.hunt.accepted && !Saga.State.hunt.vendetta,
                text = c => { var h = Saga.State.hunt; return $"Il Comando di Flotta diffonde un avviso: la «{h.ship}» di {h.name}, pirata di livello {h.level}, è stata vista nei pressi del settore {Places.Of(h.sector)}. Taglia: {h.reward} crediti a chi la ferma."; },
                choices = c => new[] { C("Accettare la caccia", "onore", O(1, x => Lives.AcceptHunt())), C("Lasciarla ad altri", "", O(1, x => { Lives.DropHunt(); return "Qualcun altro riscuoterà quella taglia. O nessuno."; })) },
            },
            new Def
            {
                id = "vendetta", follow = true, title = "Vendetta", weight = 0, when = c => Saga.State.hunt != null && !Saga.State.hunt.accepted && Saga.State.hunt.vendetta,
                text = c => { var h = Saga.State.hunt; return $"Sul canale dei mercanti si sa già chi è stato: la «{h.ship}» di {h.name}. {h.friend} ci aveva aiutati. Ora la «{h.ship}» si nasconde nei pressi del settore {Places.Of(h.sector)}."; },
                choices = c => new[] { C("Dare la caccia all'assassino", "onore", O(1, x => Lives.AcceptHunt())), C("Lasciar perdere", "", O(1, x => { Lives.DropHunt(); Morale.Change(-2, null); return "L'equipaggio non dice niente, ma ci pensa."; })) },
            },
            new Def
            {
                id = "prestito", title = "Un amico in difficoltà", weight = 0, when = c => Lives.Pending != null,
                text = c => { var p = Lives.Pending; return $"{p.name} della «{p.ship}» ci chiama: «I predoni mi hanno svuotato la stiva. Mi servono crediti per ricominciare: ve li restituisco con gli interessi, parola di mercante.»"; },
                choices = c => new[]
                {
                    P(1000, "Prestare 1.000 crediti", "onore", O(1, x => Lives.Lend(1000))),
                    P(3000, "Prestare 3.000 crediti", "onore", O(1, x => Lives.Lend(3000))),
                    C("Non possiamo", "", O(1, x => { Lives.Pending = null; return "«Capisco. Buona rotta, comunque.»"; })),
                },
            },
            // ---- reclutamento: candidati in porto, anche capitani amici del traffico
            new Def
            {
                id = "reclute", title = "Candidati all'imbarco", weight = 1.2, portOnly = true, when = c => c.port && !Ports.NoRecruits(PLServer.GetCurrentSector()?.ID ?? -1),
                setup = c =>
                {
                    var cls = new[] { 1, 2, 3, 4 }.OrderBy(_ => rng.Next()).Take(3).ToList();
                    var traits = Officers.Traits.Keys.ToList(); float pw = Director.Power(c.ship, out _, out _);
                    for (int i = 0; i < 3; i++)
                    {
                        int rank = Math.Clamp((int)(rng.NextDouble() * (1.5 + pw / 6)) + (Ports.Trust(PLServer.GetCurrentSector()?.ID ?? -1) >= 15 ? 1 : 0), 0, 3);
                        c.v["c" + i] = cls[i].ToString(); c.v["n" + i] = Officers.RandomFirst() + " " + Officers.RandomLast(); c.v["t" + i] = traits[rng.Next(traits.Count)]; c.v["r" + i] = rank.ToString(); c.v["f" + i] = (400 + 700 * rank).ToString();
                    }
                    var v = Traffic.Volunteer();
                    if (v != null && rng.NextDouble() < 0.6) { int ci = new[] { 1, 2, 3, 4 }[rng.Next(4)]; c.v["c2"] = ci.ToString(); c.v["n2"] = v.captain; c.v["t2"] = "veterano"; c.v["r2"] = "2"; c.v["f2"] = "0"; c.v["vol"] = v.ship; }
                },
                text = c => "Alla bacheca del porto ci aspettano tre candidati: " + string.Join("; ", Enumerable.Range(0, 3).Select(i => $"{c.v["n" + i]}, {Officers.StationOf(int.Parse(c.v["c" + i])).ToLowerInvariant()}, grado {int.Parse(c.v["r" + i]) + 1}, {Officers.Traits[c.v["t" + i]]}" + (c.v.ContainsKey("vol") && i == 2 ? $" (il capitano del «{c.v["vol"]}», che vuole imbarcarsi con noi)" : ""))) + ". Chi assumiamo prende il posto dell'ufficiale attuale.",
                choices = c => Enumerable.Range(0, 3).Select(i =>
                {
                    int fee = int.Parse(c.v["f" + i]); string label = $"Assumere {c.v["n" + i].Split(' ')[0]} ({Officers.StationOf(int.Parse(c.v["c" + i])).ToLowerInvariant()})";
                    Func<Ctx, string> run = x =>
                    {
                        if (fee > 0) Cr(x, -fee);
                        var parts = x.v["n" + i].Split(' ', 2); var o = Officers.Hire(int.Parse(x.v["c" + i]), parts[0], parts.Length > 1 ? parts[1] : "", x.v["t" + i], int.Parse(x.v["r" + i]));
                        if (x.v.ContainsKey("vol") && i == 2) { var f = Traffic.Volunteer(); if (f != null) Traffic.Retire(f); Morale.Change(3, null); } Feats.Recruit(x.v.ContainsKey("vol") && i == 2);
                        return $"{o.first} {o.last} firma il ruolo e prende posto {Officers.At(o.cls)}. Chi c'era prima sbarca con una stretta di mano.";
                    };
                    return fee > 0 ? P(fee, label, "", O(1, run)) : C(label, "onore", O(1, run));
                }).Append(C("Nessuno, per ora", "", O(1, x => "I candidati tornano a sedersi alla bacheca. Ci saranno altri porti."))).ToArray(),
            },
            // ---- abbordaggi
            new Def
            {
                id = "nave_catturata", title = "Una nave catturata", weight = 0, when = c => EnemyAI.Ship(c.v["arg"]) != null,
                setup = c => { var s = EnemyAI.Ship(c.v["arg"]); c.v["nave"] = s == null ? "la nave" : "la «" + (string)s.ShipName + "»"; c.v["hull"] = (s == null ? 1000 : (int)s.MyStats.HullMax).ToString(); },
                text = c => $"La squadra d'abbordaggio ha preso {c.v["nave"]}: plancia occupata, equipaggio disarmato. Che ne facciamo?",
                choices = c => new[]
                {
                    C("Smontarla e vendere i pezzi", "", O(1, x => { var s = EnemyAI.Ship(x.v["arg"]); int cr = 800 + int.Parse(x.v["hull"]); Cr(x, cr); var got = global::Melchior.Loot.Grant(Stations.MyShip, 2, 4, "nave catturata"); if (s != null) { Boarding.Release(s); EnemyAI.Scuttle(s); } return "I tecnici smontano tutto quello che si può svitare." + (got != null ? $" Tra i pezzi c'è {got.Name}." : ""); })),
                    C("Svuotarne la stiva", "", O(1, x => { var s = EnemyAI.Ship(x.v["arg"]); var g = Market.Goods[rng.Next(Market.Goods.Length)]; int n = Market.Add(g.id, 5 + rng.Next(6)); Cr(x, 300 + rng.Next(500)); if (s != null) { Boarding.Release(s); EnemyAI.Scuttle(s); } return n > 0 ? $"Nella stiva c'erano {n} casse di {Market.Low(g.name)}: ora sono nostre." : "La stiva era piena, ma la nostra pure: prendiamo solo la cassa di bordo."; })),
                    C("Cercare prigionieri a bordo", "onore", O(0.45, x => { var s = EnemyAI.Ship(x.v["arg"]); Fame(x, 2, 0); Morale.Change(4, null); News.Post("flotta", $"La «{Ship()}» ha liberato dei prigionieri tenuti a bordo di {x.v["nave"]}."); if (s != null) { Boarding.Release(s); EnemyAI.Scuttle(s); } return "Nella cella di poppa ci sono coloni rapiti. Piangono, ringraziano, salgono a bordo: li porteremo al primo porto."; }), O(0.55, x => { var s = EnemyAI.Ship(x.v["arg"]); Cr(x, 300); if (s != null) { Boarding.Release(s); EnemyAI.Scuttle(s); } return "Nessun prigioniero: solo celle vuote e una cassa dimenticata."; })),
                    C("Consegnarla alla fazione del settore", "", O(1, x => { var s = EnemyAI.Ship(x.v["arg"]); if (x.fac >= 0 && x.fac != 4) Rep(x, x.fac, 3); Cr(x, 700); if (s != null) { Boarding.Release(s); EnemyAI.Scuttle(s); } return x.fac >= 0 && x.fac != 4 ? $"La {x.fname} ringrazia e manda un rimorchiatore. Ci pagano il disturbo." : "Nessuna fazione la reclama: la lasciamo alla deriva con un segnale d'avviso."; })),
                },
            },
            new Def
            {
                id = "prigioniero_incursore", follow = true, title = "Un incursore catturato", weight = 0,
                text = c => "Uno degli incursori è ancora vivo: ferito, disarmato, chiuso in infermeria sotto scorta. Sa cose che potrebbero esserci utili.",
                choices = c => new[]
                {
                    C("Interrogarlo", "", O(0.6, x => { var lair = Saga.State.lairs.FirstOrDefault(); if (lair != null) { Course.Plot(lair.sector); return $"Parla: la sua banda risponde a {lair.owner}, e il covo è nel settore {Places.Of(lair.sector)}. Rotta tracciata."; } return Contracts.PostBounty(Director.Power(Stations.MyShip, out _, out _)) ? "Parla, e il nome che fa vale una taglia: nuova offerta sulla bacheca." : "Parla poco: sapeva solo di essere pagato bene."; }), O(0.4, x => "Non dice una parola. Prima del porto sarà lui a stancarsi, o noi.")),
                    C("Consegnarlo alle autorità", "onore", O(1, x => { Cr(x, 400); if (x.fac >= 0 && x.fac != 4) Rep(x, x.fac, 1); return "Al primo controllo lo prendono in consegna, con una piccola ricompensa."; })),
                    C("Liberarlo con un messaggio per i suoi", "", O(1, x => { Fame(x, 1, 1); return "«Dite ai vostri che la prossima volta non saremo così gentili.» Lo lasciamo in una capsula."; })),
                },
            },
            // ---- scorta richiesta da una nave del traffico
            new Def
            {
                id = "scorta", title = "Una richiesta di scorta", weight = 0, when = c => Traffic.EscortPlan(c.v["arg"]).dest >= 0,
                setup = c => { var p = Traffic.EscortPlan(c.v["arg"]); c.v["nave"] = p.ship; c.v["dest"] = p.dest.ToString(); c.v["paga"] = p.reward.ToString(); c.v["dist"] = p.dist.ToString(); },
                text = c => $"Dal «{c.v["nave"]}»: «Capitano, dobbiamo arrivare al settore {Places.Of(int.Parse(c.v["dest"]))}, {c.v["dist"]} salti da qui. Con i predoni che girano non ci arriviamo da soli. Ci fate da scorta? Paghiamo {c.v["paga"]} crediti all'arrivo.»",
                choices = c => new[]
                {
                    C("Accettare la scorta", "onore", O(1, x => Traffic.AcceptEscort(x.v["arg"], int.Parse(x.v["dest"]), int.Parse(x.v["paga"]), int.Parse(x.v["dist"])))),
                    C("Chiedere un compenso più alto", "", O(0.5, x => Traffic.AcceptEscort(x.v["arg"], int.Parse(x.v["dest"]), int.Parse(x.v["paga"]) * 3 / 2, int.Parse(x.v["dist"])) + " Hanno accettato di pagare la metà in più, a denti stretti."), O(0.5, x => "«Allora ci arrangiamo.» Il canale si chiude.")),
                    C("Rifiutare", "", O(1, x => "«Capiamo. Buon viaggio a voi.»")),
                },
            },
            // ---- resa spontanea di una nave nemica (IA nemica)
            new Def
            {
                id = "resa_offerta", title = "Il nemico chiede la resa", weight = 0, when = c => EnemyAI.Ship(c.v["arg"]) != null,
                setup = c => { var s = EnemyAI.Ship(c.v["arg"]); c.v["nave"] = s == null ? "dalla nave nemica" : "dalla «" + (string)s.ShipName + "»"; },
                text = c => $"Il canale si apre con un crepitio. {char.ToUpper(c.v["nave"][0]) + c.v["nave"][1..]}, rimasta sola e con lo scafo in pezzi, una voce stanca: «Basta così. Ci arrendiamo, capitano. Diteci cosa volete.»",
                choices = c => new[]
                {
                    C("Accettare la resa e prendere il carico", "onore", O(1, x => { var s = EnemyAI.Ship(x.v["arg"]); if (s == null) return "La nave è già esplosa: troppo tardi per le parole."; EnemyAI.Scuttle(s); var got = global::Melchior.Loot.Grant(Stations.MyShip, 1, 4, "resa"); Cr(x, 300 + rng.Next(500)); Fame(x, 1, 0); Morale.Change(2, null); Service.Add("comando.rese", 1); Feats.Surrender(); return "L'equipaggio abbandona la nave nelle capsule; prima che si autodistrugga, la stiva passa a noi" + (got != null ? $": c'era anche {got.Name}" : "") + "."; })),
                    C("Pretendere un riscatto e lasciarli andare", "", O(1, x => { var s = EnemyAI.Ship(x.v["arg"]); if (s == null) return "La nave è già esplosa: troppo tardi per le parole."; Cr(x, (int)((800 + rng.Next(900)) * Rules.Reward)); EnemyAI.LetGo(s); Calling.Add("corsari"); return "Il riscatto arriva in pochi secondi. La nave accende i motori e sparisce in curvatura, con un capitano che non dimenticherà il nostro nome."; })),
                    C("Rifiutare: fuoco a volontà", "infamia", O(1, x => { Fame(x, 0, 1); return "Il capitano chiude il canale senza rispondere. Le torrette tornano a cantare."; })),
                },
            },
            // ---- il traditore a bordo
            new Def
            {
                id = "indagine", follow = true, title = "L'indagine", weight = 0, when = c => Mole.Active,
                text = c => { var s = Mole.Suspects(); return s.Count <= 1 ? $"Gli indizi non lasciano dubbi: i sabotaggi portano tutti a {s.FirstOrDefault()?.first} {s.FirstOrDefault()?.last}." : $"I sabotaggi lasciano tracce: accessi ai terminali, turni scambiati, un messaggio cifrato. Gli indizi puntano a {string.Join(" e a ", s.Select(o => $"{o.first} {o.last}, {Officers.At(o.cls)}"))}. Uno di loro lavora per qualcun altro."; },
                choices = c =>
                {
                    var s = Mole.Suspects(); var l = new List<Choice>();
                    foreach (var o in s) { var who = o; l.Add(C($"Accusare {who.first} {who.last}", "", O(1, x => Mole.Accuse(who)))); }
                    if (s.Count > 1) l.Add(R("scienza", "Cercare altre prove prima di accusare", "", O(1, x => { Saga.State.mole.clues++; Saga.MarkDirty(); Saga.Later("incontro", 1, 2, "indagine"); return "La Scienza incrocia i registri degli accessi. Ci vorrà ancora un po', ma la rete si stringe."; })));
                    if (l.Count < 4) l.Add(C("Aspettare e osservare", "", O(1, x => "Per ora nessuno viene accusato. I sabotaggi, forse, continueranno.")));
                    return l.ToArray();
                },
            },
            // ---- atti di fondazione (basi)
            new Def
            {
                id = "catasto", title = "L'ufficio del catasto", weight = 1.5, portOnly = true, when = c => c.port,
                setup = c => { var k = Bases.Kinds.OrderBy(_ => rng.Next()).Take(3).ToList(); for (int i = 0; i < 3; i++) c.v["k" + i] = k[i].id; },
                text = c => $"All'ufficio del catasto della Gilda, un funzionario sfoglia un registro polveroso: «Atti di fondazione, capitano. Con uno di questi, in un settore libero, potete costruire qualcosa di vostro.» Offre: {string.Join(", ", Enumerable.Range(0, 3).Select(i => Bases.K(c.v["k" + i]).name.ToLowerInvariant() + " (" + Bases.K(c.v["k" + i]).brief + ")"))}.",
                choices = c => Enumerable.Range(0, 3).Select(i => { var k = Bases.K(c.v["k" + i]); return P(k.price, $"Atto: {k.name.ToLowerInvariant()}", "", O(1, x => { Cr(x, -k.price); Bases.GiveDeed(k.id, "acquistato al catasto"); return "Il funzionario timbra l'atto tre volte e ce lo consegna con una certa solennità."; })); }).Append(C("Non oggi", "", O(1, x => "«Il registro resta aperto.»"))).ToArray(),
            },
        };
    }
}
