// rete.js [ritardo ms] [variazione ms] : rete finta fra una copia (127.0.0.2) e il relay (127.0.0.3). Ogni pacco arriva in ordine ma in ritardo; ogni tanto tutto si ferma per mezzo secondo.
const net = require('net'); const base = +(process.argv[2] || 60), jit = +(process.argv[3] || 60); let bytes = 0, stalls = 0;
const FROM = Buffer.from('127.0.0.3'), TO = Buffer.from('127.0.0.2'); // il relay dice al client dove collegarsi per la partita: anche lì si passa da qui
function pipe(a, b, back) {
  let due = 0;
  a.on('data', d => {
    if (back) for (let i = d.indexOf(FROM); i >= 0; i = d.indexOf(FROM, i + 1)) TO.copy(d, i);
    bytes += d.length; let wait = base + Math.random() * jit; if (Math.random() < 0.002) { wait += 500; stalls++; }
    due = Math.max(due, Date.now() + wait); setTimeout(() => { if (!b.destroyed) b.write(d); }, due - Date.now());
  });
  a.on('close', () => setTimeout(() => b.destroy(), base)); a.on('error', () => {});
}
for (const port of [4530, 4531, 4580]) net.createServer(c => { const s = net.connect(port, '127.0.0.3'); c.setNoDelay(); s.setNoDelay(); pipe(c, s, false); pipe(s, c, true); }).listen(port, '127.0.0.2');
setInterval(() => console.log(new Date().toLocaleTimeString(), bytes, 'byte,', stalls, 'fermate'), 30000);
