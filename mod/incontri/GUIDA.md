# Scrivere incontri per il mod Melchior

Un **incontro** è una situazione che il capitano risolve dalla Bacheca: un titolo, un testo, da una a quattro scelte, e per ogni scelta uno o più esiti possibili. Ogni incontro è un file JSON che si apre con il Blocco note. Per aggiungerne uno basta un file; non serve compilare niente.

- [In cinque minuti](#in-cinque-minuti)
- [Le cartelle](#le-cartelle)
- [Chi deve avere i file](#chi-deve-avere-i-file)
- [L'incontro](#lincontro)
- [Le scelte](#le-scelte)
- [Gli esiti](#gli-esiti)
- [I testi](#i-testi)
- [Le formule](#le-formule)
- [I valori](#i-valori)
- [Le funzioni](#le-funzioni)
- [Gli effetti](#gli-effetti)
- [Storie in più parti](#storie-in-più-parti)
- [Modificare o togliere un incontro di serie](#modificare-o-togliere-un-incontro-di-serie)
- [Se qualcosa non va](#se-qualcosa-non-va)
- [Gli incontri che restano nel codice](#gli-incontri-che-restano-nel-codice)

## In cinque minuti

1. Avvia il gioco una volta con il mod: nasce la cartella `BepInEx/config/melchior.incontri`, con questa guida e la cartella `esempi`.
2. Copia `esempi/1-boa.json` **fuori** da `esempi`, cioè direttamente in `melchior.incontri`. Gli esempi, finché restano lì dentro, non entrano in gioco.
3. Cambia l'`id` (il nome dell'incontro: minuscole, cifre e `_`), il titolo, il testo e le scelte.
4. Riavvia il gioco. Se c'è un errore lo trovi spiegato in `melchior.incontri/errori.txt`, e un avviso compare sullo schermo quando inizi una partita.

```json
{
  "id": "la_mia_boa",
  "titolo": "Una boa alla deriva",
  "testo": "Una vecchia boa trasmette sempre la stessa parola: «Aspettatemi».",
  "scelte": [
    {
      "testo": "Recuperare la boa",
      "esiti": [
        { "peso": 0.7, "effetti": [{ "bottino": [0, 2] }], "testo": "Dentro c'è ancora qualcosa di utile." },
        { "peso": 0.3, "effetti": [{ "scafo": -5 }], "testo": "La boa urta la chiglia." }
      ]
    },
    { "testo": "Lasciarla dov'è", "esiti": [{ "testo": "Chiunque aspetti, non siamo noi." }] }
  ]
}
```

Rispetto al JSON più severo qui si possono scrivere i commenti (`// così`) e lasciare una virgola in più alla fine di un elenco. Le voci che cominciano con `_` sono appunti: il mod le salta.

## Le cartelle

| Cartella | Che cosa contiene |
| --- | --- |
| `BepInEx/config/melchior.incontri` | **I tuoi incontri.** Gli aggiornamenti del mod non li toccano. Puoi organizzarli in sottocartelle, con i nomi che vuoi |
| `BepInEx/config/melchior.incontri/esempi` | Esempi da copiare. A ogni avvio tornano com'erano, quindi non modificarli lì |
| `BepInEx/plugins/Melchior/incontri` | Gli incontri di serie. Sono i migliori esempi: leggili e copiali, ma non modificarli lì, perché ogni aggiornamento li riscrive |

Un file contiene un incontro, oppure un elenco di incontri fra parentesi quadre. Il nome del file è libero: conta l'`id`.

## Chi deve avere i file

Solo **chi guida la partita** (l'host). È il suo gioco a scegliere l'incontro, a tirare i dadi e ad applicare gli effetti; gli altri ricevono il titolo, il testo e le scelte già pronti. Perciò gli incontri non entrano nel controllo che confronta la configurazione dei giocatori all'ingresso: un compagno con incontri diversi, o senza, gioca con i tuoi e nessuno riceve avvisi. Quando guida un altro, valgono i suoi.

## L'incontro

| Voce | Valore |
| --- | --- |
| `id` | Il nome, unico: minuscole, cifre e `_`. **Obbligatorio** |
| `titolo` | Compare in alto. **Obbligatorio** |
| `testo` | La situazione, vedi [I testi](#i-testi). **Obbligatorio** |
| `scelte` | Da una a quattro sempre visibili, più quelle con un `se`; se ne mostrano al massimo quattro, le prime. **Obbligatorio** |
| `dove` | `"spazio"` (se non si scrive niente): in viaggio, in un settore aperto. `"porto"`: all'attracco. `"bordo"`: vita di bordo, ovunque ma mai in curvatura o in battaglia |
| `peso` | Quanto è frequente rispetto agli altri: 1 è la norma (se non si scrive niente), 2 il doppio. Con `0` non capita mai da solo e si può solo chiamare da un altro incontro. Può essere una formula. Per `"bordo"` non conta: lì gli incontri possibili hanno tutti la stessa probabilità |
| `quando` | La condizione perché possa capitare, per esempio `"crediti >= 1000 e fazione.civile"` |
| `stagioni` | Moltiplica il peso nelle stagioni della galassia: `{ "fiera": 2, "tregua": 0.3 }`. Le stagioni sono `regata`, `fiera`, `franco`, `tempeste`, `tregua`, `caccia` |
| `specie` | Serve una specie aliena: `"sconosciuta"` (mai incontrata), `"tranquilla"` o `"ostile"`. Se non ce n'è una adatta l'incontro non capita |
| `variabili` | Testi da decidere una volta sola all'apertura. Se il valore è un elenco se ne estrae uno a caso: `{ "nave": ["Santa Lucia", "Colibrì"] }`. Poi si scrive `{nave}` nei testi e `nave` nelle formule |
| `senza_risposta` | Che cosa succede se in due minuti nessuno decide: il numero di una scelta (1 è la prima) oppure `"nessuna"`, l'occasione sfuma. Se non si scrive, vale l'ultima scelta possibile che non chieda requisiti, crediti o cattive azioni |
| `si_ripresenta` | `true`: se la nave salta via prima di rispondere, l'incontro torna al salto dopo. Adatto ai seguiti di una storia |
| `disattivato` | `true` toglie l'incontro di serie con questo `id` |

Dopo un incontro, lo stesso non torna finché non ne sono passati altri sei.

Se il posto di capitano è di un bot, dopo 25 secondi sceglie lui: preferisce le scelte affidate a una stazione e quelle con `tono` `onore`.

I sette luoghi da esplorare sono incontri con un `id` fisso, che capitano solo quando la Scienza ne trova uno: `luogo_relitto`, `luogo_rovine`, `luogo_giacimento`, `luogo_anomalia`, `luogo_cimitero`, `luogo_faro`, `luogo_deposito`. Si possono riscrivere, non aggiungere.

## Le scelte

| Voce | Valore |
| --- | --- |
| `testo` | Che cosa si legge sul pulsante. **Obbligatorio** |
| `esiti` | Uno o più. **Obbligatorio**, tranne con `non_disponibile` |
| `richiede` | Una stazione occupata e in ordine: `scienza`, `armi`, `ingegneria`, `pilota`. Oppure `alleati` (alleanza con la fazione del settore), `onore` (almeno 6), `infamia` (almeno 3). Con il `+` servono tutti insieme: `"scienza+pilota"` è una manovra combinata |
| `costo` | Un prezzo in crediti, numero o formula. Compare sul pulsante, si può scegliere solo se bastano, e **si addebita da sé** |
| `addebito` | `false`: il prezzo si mostra e si controlla, ma a togliere i crediti pensano gli effetti |
| `tono` | `"onore"` alza il morale e la rinomanza, `"infamia"` abbassa il morale (o lo alza, se siamo più infami che onorati). L'onore e l'infamia veri si danno con gli effetti |
| `se` | La scelta compare solo a questa condizione |
| `non_disponibile` | La scelta si vede ma non si può prendere, e questo testo dice perché |

## Gli esiti

| Voce | Valore |
| --- | --- |
| `testo` | Che cosa si racconta dopo la scelta. **Obbligatorio** |
| `effetti` | Un elenco, vedi [Gli effetti](#gli-effetti). Si applicano nell'ordine, prima di scrivere il testo |
| `peso` | La probabilità rispetto agli altri esiti della stessa scelta. Se non si scrive vale 1 |

I pesi non devono fare 1: con `3` e `1` il primo esito capita tre volte su quattro.

## I testi

Fra graffe si scrive un valore o una formula: `"Paghiamo {200 + livello * 100} crediti a {personaggio}."`. I numeri si scrivono senza decimali.

Un testo che cambia si scrive come elenco di pezzi, che vengono uniti così come sono (attenzione agli spazi):

```json
"testo": [
  "Il porto è affollato.",
  { "se": "infamia >= 3", "testo": " Qualcuno ci riconosce.", "altrimenti": " Nessuno fa caso a noi." }
]
```

`altrimenti` si può omettere.

## Le formule

Una formula si scrive fra virgolette, per esempio `"1200 + livello * 800"`.

- **Conti**: `+` `-` `*` `/` e parentesi. I decimali hanno il punto: `0.5`. Dividere per zero dà zero.
- **Confronti**: `<` `>` `<=` `>=` `==` (uguale) `!=` (diverso).
- **Condizioni**: `e`, `o`, `non`, con le parentesi. `e` si calcola prima di `o`.
- **Testi**: fra apostrofi semplici, `"crisi == 'epidemia'"`. Un testo si può solo confrontare con `==` e `!=`.

Quando serve un numero intero, come i crediti, la parte dopo il punto si taglia.

## I valori

Nella colonna **Tipo**: *numero*, *testo* o *sì/no*. Un *sì/no* si usa così com'è: `"casa.presente e non casa.qui"`.

**La nave e il viaggio**

| Valore | Tipo | Che cos'è |
| --- | --- | --- |
| `livello` | numero | Quanto è forte la nave, da 0 a 4. È la misura giusta per premi e prezzi: `"500 + livello * 300"` |
| `forza` | numero | La stessa misura, più fine: 4 punti per ogni livello |
| `nostra_nave`, `settore`, `porto` | testo | I nomi della nave, del settore e del porto |
| `crediti` | numero | Quelli dell'equipaggio |
| `scafo` | numero | In percentuale, da 0 a 100 |
| `salti`, `salti_senza_porto` | numero | Dall'inizio, e dall'ultima sosta |
| `onore`, `infamia` | numero | La nostra fama |
| `regole_scelte` | sì/no | Il tipo di viaggio è già stato scelto |

**La fazione del settore**

| Valore | Tipo | Che cos'è |
| --- | --- | --- |
| `fazione`, `fazione.sigla` | testo | Nome e sigla |
| `fazione.codice` | testo | `'colonial_union'`, `'gentlemen'`, `'wd'`, `'polytechnic'`, `'infetti'` oppure `'nessuna'`: si usa nei confronti |
| `fazione.rapporti` | numero | Da -3 (guerra) a 3; da 2 in su siamo alleati |
| `fazione.presente` | sì/no | Il settore è di qualcuno |
| `fazione.civile` | sì/no | È di qualcuno, e non degli infetti |
| `nemico`, `nemico.sigla` | testo | La fazione che combatte di più con quella del settore |
| `nemico.presente` | sì/no | Ce n'è una |

**Le persone**

| Valore | Tipo | Che cos'è |
| --- | --- | --- |
| `personaggio` | testo | Un personaggio ricorrente, con nome e soprannome. Anche a pezzi: `personaggio.nome`, `personaggio.cognome`, `personaggio.ruolo` |
| `personaggio.presente` | sì/no | Ce n'è uno. Da mettere in `quando` se il testo lo nomina |
| `personaggio.grado`, `personaggio.rancore` | numero | Quanto conta e quanto ce l'ha con noi |
| `ufficiale` | testo | Un nostro ufficiale bot. Anche `ufficiale.cognome`, `ufficiale.esteso` (nome, grado e stazione), `ufficiale.ruolo` («alle Armi»), `ufficiale.stazione` (`'pilota'`, `'scienza'`, `'armi'`, `'ingegneria'`) |
| `ufficiale.presente` | sì/no | Ce n'è uno |
| `ufficiale.grado` | numero | Da 0 in su |
| `ufficiale2` | testo | Un secondo ufficiale, diverso dal primo, con le stesse voci: `ufficiale2.presente`, `ufficiale2.cognome`, `ufficiale2.esteso`, `ufficiale2.ruolo`, `ufficiale2.stazione`, `ufficiale2.grado` |
| `concorrente` | testo | La nave di un equipaggio concorrente. Anche `concorrente.capitano` e `concorrente.stile` |
| `concorrente.presente`, `concorrente.conosciuto` | sì/no | Ce n'è uno; lo abbiamo già incontrato |
| `concorrente.rapporto` | numero | Positivo se siamo amici |
| `specie` | testo | La specie aliena, solo se l'incontro ha la voce `specie`. Anche `specie.aspetto`, `specie.saluto`, `specie.dono` |
| `specie.comprensione`, `specie.simpatia` | numero | Quanto li capiamo (0-100) e quanto ci apprezzano (da -100 a 100) |

**Carichi, legge, esplorazione**

| Valore | Tipo | Che cos'è |
| --- | --- | --- |
| `carico`, `carico.a_bordo` | testo, sì/no | Il carico del contratto in corso, e se è nella stiva |
| `merci.valore`, `merci.vietate` | numero, sì/no | Le merci comprate alla borsa |
| `stiva_protetta` | numero | Quanto resta del rischio con la stiva rinforzata: 1 senza, meno con il potenziamento |
| `rischio_dogana` | numero | Quanto è facile che la dogana ci trovi: 1 è la norma. Si usa con `caso(...)` |
| `ricercati` | numero | Il livello di ricerca, da 0 a 5. `ricercati.calore` è la misura fine (20 punti per livello), `ricercati.taglia` la somma sulla nostra testa |
| `taglie.possibili` | sì/no | C'è qualcuno a cui dare la caccia |
| `luogo` | testo | Il nome del luogo esplorato (incontri `luogo_…`) |
| `atlante.da_vendere` | numero | Le scoperte non ancora vendute |

**La galassia**

| Valore | Tipo | Che cos'è |
| --- | --- | --- |
| `crisi` | testo | `'epidemia'`, `'guerra'`, `'anomalia'`, `'blocco'`, oppure `''` se non ce n'è |
| `minaccia`, `minaccia.fase` | testo, numero | Il nome della grande minaccia e la sua fase, da 0 a 4 |
| `casa`, `casa.presente`, `casa.qui`, `casa.prosperita` | testo, sì/no, sì/no, numero | Il porto di casa; la prosperità va da 0 a 100 |
| `base`, `base.qui` | testo, sì/no | La nostra base in questo settore |
| `leggenda.presente`, `leggenda.nave`, `leggenda.impresa` | sì/no, testo, testo | Una nave di cui si racconta: le imprese degli altri equipaggi, raccolte sul relay |
| `argomento`, `argomento.fazione` | testo | Ciò che ha lasciato l'incontro precedente, vedi [Storie in più parti](#storie-in-più-parti) |

## Le funzioni

| Funzione | Che cosa dà |
| --- | --- |
| `se(condizione, a, b)` | `a` se è vera, altrimenti `b` |
| `min(a, b)`, `max(a, b)` | Il più piccolo, il più grande |
| `intero(a)` | Taglia i decimali: `"1 + intero(livello / 2)"` |
| `numero(testo)` | Legge un numero da un testo, per esempio `numero(argomento)` |
| `maiuscola(testo)` | Con l'iniziale maiuscola, per cominciare una frase |
| `caso(0.3)` | Vero tre volte su dieci. In `quando` rende raro un incontro; ogni volta che si legge si ritira |
| `stagione('fiera')` | È in corso quella stagione (stesse parole di `stagioni`) |
| `vocazione('commercio')` | Il vantaggio della nostra vocazione: 1 se non ne abbiamo, poi 0.12 in più per livello. Vocazioni: `esplorazione`, `commercio`, `caccia`, `diplomazia`, `corsari`, `guardiani`, `coloni` |
| `contratto('trasporto')` | Il contratto in corso è di quel tipo: `trasporto`, `contrabbando`, `ambasciata`, `taglia` |
| `accordo('kethri')` | Abbiamo un accordo con quella specie: `velnari`, `kethri`, `ossidiani`, `coro` |
| `storia('nome')` | L'effetto `storia` ha già segnato quel nome in questa galassia |

## Gli effetti

Ogni effetto sta fra le sue graffe, e si applicano in ordine:

```json
"effetti": [{ "onore": 2 }, { "crediti": "500 + livello * 300" }, { "navi_ostili": 2, "nome": "Predoni" }]
```

Ogni effetto può avere un `se`. Per più effetti alla stessa condizione si scrive un gruppo, con `altrimenti` facoltativo:

```json
{ "se": "fazione.civile", "effetti": [{ "reputazione": 5 }], "altrimenti": [{ "morale": 1 }] }
```

Dove si chiede un numero va bene anche una formula, tranne che negli intervalli `[da, a]`. *Facoltativo* vuol dire che si può omettere.

**La nave**

| Effetto | Che cosa fa |
| --- | --- |
| `{ "crediti": 500 }` | Dà crediti, o li toglie se negativo (mai sotto zero) |
| `{ "scafo": -15 }` | Punti percentuali dello scafo: negativo danneggia (senza distruggere), positivo ripara |
| `{ "danni": 30, "sistema": "scudi" }` | Danni a un sistema, da 0 a 100: `scudi`, `armi`, `motori`, `sensori`, `curvatura`, `supporto_vitale`, `a_caso` |
| `{ "ripara_sistemi": 40 }` | Toglie quei danni da tutti i sistemi |
| `{ "stress_nucleo": 25 }` | Stress del nucleo, in più o in meno |
| `{ "bottino": [2, 5] }` | Un componente di grado fra i due: 0 Standard, 1 Raffinato, 2 Avanzato, 3 Sperimentale, 4 Prototipo, 5 Reliquia, 6 Anomalo, 7 Leggendario |

**Fama ed equipaggio**

| Effetto | Che cosa fa |
| --- | --- |
| `{ "onore": 2 }`, `{ "infamia": 1 }` | La nostra fama |
| `{ "reputazione": 8 }` | Con la fazione del settore. *Facoltativo* `"fazione"`: un codice (`"wd"`…), `"locale"`, `"nemico"` o `"argomento"` |
| `{ "reputazione_tutte": 2 }` | Con tutte le fazioni, infetti esclusi |
| `{ "morale": 4 }` | *Facoltativo* `"motivo"`: un testo |
| `{ "rinomanza": 10 }` | Il punteggio nella classifica degli equipaggi |
| `{ "vocazione": "commercio" }` | Un passo in quella vocazione. *Facoltativo* `"punti"` |
| `{ "trofeo": "Bandiera strappata", "origine": "duello" }` | Un cimelio nella bacheca dei trofei |
| `{ "nota": "una pista nuova" }` | Una nota fra parentesi nel riepilogo. Molti effetti scrivono già la loro |
| `{ "merito": 2 }` | Esperienza all'ufficiale. *Facoltativo* `"ufficiale"`: `"primo"` o `"secondo"` |
| `{ "infermeria": 3 }` | L'ufficiale resta ferito per tanti salti. *Facoltativo* `"ufficiale"` |
| `{ "promozione": "primo" }`, `{ "congedo": "secondo" }` | Promuove l'ufficiale, o lo sostituisce con un altro |

**Navi e battaglie**

| Effetto | Che cosa fa |
| --- | --- |
| `{ "navi_ostili": 2, "nome": "Predoni" }` | Fa arrivare fino a 8 navi. *Facoltativo* `"forza"`, da -4 a 4: quanto è più forte la prima |
| `{ "sfidante": "Il Falco" }` | Una nave sola. *Facoltativi* `"scelto": true` (più forte) e `"senza_scudi": true` (colta di sorpresa) |
| `{ "fronte": 4 }` | Sposta la guerra a favore di una fazione. *Facoltativo* `"fazione"` |

**Conseguenze e notizie**

| Effetto | Che cosa fa |
| --- | --- |
| `{ "piu_avanti": "gratitudine", "salti": [2, 5], "nome": "i coloni", "quantita": 800 }` | Qualcosa succede dopo quel numero di salti. `gratitudine`: ci mandano dei crediti (`quantita`). `informatore`: una taglia sulla bacheca. `sabotaggio`: un sistema danneggiato. `scoperta`: comincia una storia della galassia. *Facoltativi* `nome` e `quantita` |
| `{ "incontro": "altro_id", "salti": [3, 6] }` | Apre un altro incontro più avanti. *Facoltativi* `"argomento"` (un testo) e `"fazione"` |
| `{ "notizia": "Grano alle stelle a {settore}", "sezione": "commercio" }` | Una notizia nel giornale: `commercio`, `dicerie`, `flotta`, `fronte`, `scienza`, `taglie` |
| `{ "voce": true }` | Una diceria da porto, scelta dal mod |
| `{ "storia": "mio_nome" }` | Segna un fatto che resta per tutta la galassia, da leggere con `storia('mio_nome')` |
| `{ "storia_conclusa": "Titolo", "lieto_fine": true }` | Chiude una storia nella cronaca; con il lieto fine arrivano un trofeo, rinomanza e morale |
| `{ "ricorda": "nome", "valore": "{carico}" }` | Mette da parte un testo com'è adesso, da usare dopo come `{nome}` in questo incontro |

**Contratti, merci, legge**

| Effetto | Che cosa fa |
| --- | --- |
| `{ "taglia": true }` | Una taglia sulla bacheca. *Facoltativo* `"altrimenti_voce": true`: se non si può, una diceria |
| `{ "offerta_trasporto": "trasporto" }` | Un'offerta sulla bacheca: `trasporto` o `contrabbando` |
| `{ "perdi_carico": "gettato nello spazio" }` | Si perde il carico del contratto, per il motivo scritto |
| `{ "fiducia": 1, "committente": "Gilda dei Mercanti" }` | La fiducia di chi affida i contratti |
| `{ "perdi_merci": 30, "motivo": "rubate" }` | Si perde quella percentuale delle merci della borsa. *Facoltativo* `"in_memoria": "nome"`: l'elenco di ciò che si è perso, da usare come `{nome}` |
| `{ "sequestra_merci": "nome" }` | La dogana prende le merci vietate; `{nome}` ne è l'elenco |
| `{ "ricercati": 15 }`, `{ "fedina": 40 }` | Aumenta il calore della ricerca, o lo diminuisce |

**La galassia**

| Effetto | Che cosa fa |
| --- | --- |
| `{ "crisi": 30, "motivo": "medicine" }` | Aiuta a risolvere la crisi in corso |
| `{ "minaccia": 5 }` | Fa crescere la grande minaccia, o la rallenta se negativo. *Facoltativo* `"motivo"` |
| `{ "evacuazione": true }` | Conta come evacuazione riuscita durante una supernova |
| `{ "casa": true }` | Fa di questo porto la nostra casa |
| `{ "prosperita": 5 }` | La prosperità del porto di casa. *Facoltativo* `"motivo"` |
| `{ "regole": "frontiera" }` | Il tipo di viaggio: `tranquilla`, `frontiera`, `spietata` |
| `{ "rotta_porto": true }` | Traccia la rotta verso il porto più vicino |
| `{ "atlante": true }` | Registra nell'atlante il luogo esplorato (solo `luogo_…`) |
| `{ "atlante_venduto": true }` | Segna come vendute tutte le scoperte |
| `{ "frammento": 70 }` | La probabilità di partenza, in percentuale, di trovare un frammento di mappa: vocazione, sensori, basi e ricerche la alzano |
| `{ "frammento_da": "un vecchio navigatore" }` | Un frammento sicuro, e da dove viene |

**Personaggi, concorrenti, specie**

| Effetto | Che cosa fa |
| --- | --- |
| `{ "rancore": 2 }` | Il rancore del personaggio ricorrente, in più o in meno |
| `{ "personaggio": "attacca" }` | `attacca`: arriva con la sua nave. `in_debito`: dimentica il rancore e ci deve un favore. `ucciso`: esce di scena |
| `{ "ribelle": "nome" }` | Nasce un nuovo personaggio ricorrente; `{nome}` è come si chiama |
| `{ "concorrente_conosciuto": true }` | Da ora lo conosciamo |
| `{ "concorrente_rapporto": 10 }`, `{ "concorrente_punteggio": -5 }` | Il suo rapporto con noi, il suo punteggio in classifica |
| `{ "comprensione": 12, "simpatia": 8 }` | Quanto capiamo la specie aliena; *facoltativo* `simpatia`, quanto ci apprezza |
| `{ "visita_specie": true }` | Conta come una visita di quella specie |

## Storie in più parti

Il primo incontro ne chiama un altro con l'effetto `incontro`, e gli lascia un testo in `argomento`:

```json
{ "incontro": "medico_2", "salti": [2, 4], "argomento": "{nave}" }
```

Il secondo ha `"peso": 0`, così non capita da solo, e `"si_ripresenta": true`. Nei suoi testi `{argomento}` è ciò che gli è stato lasciato; se si è indicata anche una `"fazione"`, la trova in `{argomento.fazione}`. Se quando è ora la situazione non lo permette (siamo in porto, in battaglia, o il suo `quando` è falso) si riprova ai salti successivi, poi si rinuncia. L'esempio completo è `esempi/3-storia-in-due-parti.json`.

Per fare in modo che una storia cominci una volta sola: `"quando": "non storia('mio_nome')"` e, nell'esito, `{ "storia": "mio_nome" }`.

## Modificare o togliere un incontro di serie

- **Modificare**: copia il file da `BepInEx/plugins/Melchior/incontri` in `melchior.incontri` e cambialo, lasciando lo stesso `id`. Il tuo prende il posto di quello di serie; se contiene un errore, resta quello di serie.
- **Togliere**: un file con il solo `id` e `"disattivato": true`, come `esempi/4-disattivare.json`.
- **Tornare indietro**: cancella il tuo file.

Se togli un incontro che altri chiamano (per esempio la seconda parte di una storia) quel seguito semplicemente non arriva, e `errori.txt` lo segnala con un avviso.

## Se qualcosa non va

Il mod controlla tutti i file all'avvio: parole che non esistono, voci mancanti, formule sbagliate, numeri fuori posto. L'incontro con un errore viene scartato, gli altri funzionano. L'elenco è in `melchior.incontri/errori.txt` (che sparisce quando è tutto a posto) e nel registro `BepInEx/LogOutput.log`:

```text
ERRORE  boa.json, incontro «la_mia_boa», scelta 1, esito 2, effetto 1: l'effetto «scafi» non esiste (forse «scafo»)
ERRORE  dadi.json, riga 12, colonna 5: il file non si legge. Di solito manca una virgola, una virgoletta o una parentesi, qui o subito prima
```

Se un effetto non riesce durante il gioco si salta quello solo, e il registro lo dice.

Con `DevConsole = true` in `melchior.core.cfg` si può provare senza riavviare, scrivendo un comando in `BepInEx/config/melchior.cmd`:

| Comando | Che cosa fa |
| --- | --- |
| `enc ricarica` | Rilegge i file e dice che cosa ha trovato |
| `enc errori` | Ripete l'elenco |
| `enc start la_mia_boa` | Apre un incontro dello spazio; `enc port …` uno di porto, `enc bordo …` uno di bordo |
| `enc choose 0` | Prende la prima scelta |

## Gli incontri che restano nel codice

Questi 37 dipendono da un altro sistema del mod (passeggeri, indagini, campagne, prigionieri, abbordaggi…) e non si possono riscrivere da file. I loro `id` sono occupati:

`accademia_segnale`, `banca`, `campagna`, `campagna_dilemma`, `catasto`, `commercio_volo`, `indagine`, `indagine_canto`, `indagine_eco`, `indagine_faro`, `indagine_futuro`, `indagine_numeri`, `indagine_sos`, `nave_catturata`, `ordine_porto`, `pax_clandestino`, `pax_deviazione`, `pax_lite`, `pax_malato`, `pax_nascita`, `pax_offerta`, `pax_ricercato`, `pax_spia`, `pax_trasbordo`, `prestito`, `prigioniero`, `prigioniero_incursore`, `reclute`, `relitto`, `resa_offerta`, `scavo`, `scavo_origine`, `scorta`, `spedizione_rivale`, `taglia_capitano`, `udienza`, `vendetta`.

---

Per chi lavora sul mod: il vocabolario sta in `mod/Melchior.Core/EncounterWords.cs`, la lettura in `EncounterFiles.cs`, le formule in `Formula.cs`. Una parola nuova si aggiunge lì e si spiega qui: le prove automatiche controllano che questa guida nomini ogni valore, funzione ed effetto.
