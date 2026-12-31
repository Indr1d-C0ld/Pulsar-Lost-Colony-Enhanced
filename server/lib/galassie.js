'use strict';
// Archivio delle cronache: un file per galassia in «galassie/». Un salvataggio riscrive solo la galassia che è cambiata, e un file
// rovinato riguarda quella sola galassia. L'archivio unico delle versioni precedenti («sagas.json») si travasa all'avvio.
const fs = require('fs'); const path = require('path');
const NAME = /^(-?\d+)\.json$/;
const rev = (x) => Number((x || {}).rev) || 0;
const newer = (a, b) => (!b ? true : rev(a) !== rev(b) ? rev(a) > rev(b) : (Number(a.updated) || 0) > (Number(b.updated) || 0));

class Galassie {
  // recover(seed): la copia di sicurezza più recente di una galassia, o niente
  constructor(dataDir, log, recover = () => null) { this.dir = path.join(dataDir, 'galassie'); this.old = path.join(dataDir, 'sagas.json'); this.log = log; this.recover = recover; this.dirty = new Set(); this.all = Object.create(null); }
  file(seed) { return path.join(this.dir, `${seed}.json`); }
  load() {
    let names = []; try { names = fs.readdirSync(this.dir); } catch (e) { if (e.code !== 'ENOENT') throw e; } // cartella non leggibile: meglio non partire che ripartire da zero
    for (const n of names) {
      const m = NAME.exec(n); if (!m) continue; const f = path.join(this.dir, n); const text = fs.readFileSync(f, 'utf8');
      try { const x = JSON.parse(text); if (!x || typeof x !== 'object') throw new Error('contenuto non valido'); this.all[m[1]] = x; } catch (e) {
        const aside = `${f}.illeggibile-${new Date().toISOString().slice(0, 19).replace(/[:T]/g, '-')}`; fs.copyFileSync(f, aside);
        const x = this.recover(m[1]); if (x) { this.all[m[1]] = x; this.dirty.add(m[1]); }
        this.log(`[dati] galassia ${m[1]} illeggibile (${e.message}): messa da parte in ${path.basename(aside)}${x ? ', ripresa dalla copia più recente' : ', nessuna copia da cui riprenderla'}`);
      }
    }
    return this.all;
  }
  // Vale la versione più avanti: se per un periodo ha girato di nuovo un relay vecchio, le sue cronache più recenti non si perdono.
  migrate(sagas) {
    let n = 0; for (const [seed, x] of Object.entries(sagas || {})) if (NAME.test(`${seed}.json`) && x && newer(x, this.all[seed])) { this.all[seed] = x; this.dirty.add(seed); n++; }
    if (!this.flush()) return -1; // se qualcosa non si scrive, l'archivio vecchio resta al suo posto e si riprova al prossimo avvio
    fs.renameSync(this.old, `${this.old}.migrato-${Date.now()}`); this.log(`[dati] cronache: ${n} galassie passate dall'archivio unico a un file ciascuna`); return n;
  }
  touch(seed) { if (NAME.test(`${seed}.json`)) this.dirty.add(String(seed)); }
  // Scrive quelle cambiate e cancella quelle eliminate; ciò che non riesce resta in coda per il giro dopo.
  flush() {
    for (const seed of [...this.dirty]) {
      try {
        const f = this.file(seed), x = this.all[seed];
        if (x) { fs.mkdirSync(this.dir, { recursive: true }); fs.writeFileSync(f + '.tmp', JSON.stringify(x)); fs.renameSync(f + '.tmp', f); } else fs.rmSync(f, { force: true });
        this.dirty.delete(seed);
      } catch (e) { this.log(`[dati] galassia ${seed} non salvata:`, e.message); }
    }
    return this.dirty.size === 0;
  }
}
module.exports = { Galassie };
