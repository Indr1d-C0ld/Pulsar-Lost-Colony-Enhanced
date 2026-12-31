# Dalla traccia degli incontri (traccia.sh) un'impronta per incontro, in ordine di id: «id impronta». Uso: python3 -I impronte.py < traccia.txt > impronte.txt
# impronte.txt è registrato sulla versione 9dfd253, prima che gli incontri passassero dal codice ai file; da allora è cambiato di proposito solo
# mercato_nero (31/12/2026: anche il secondo esito fa pagare il prezzo scontato scritto sul pulsante). prova.sh lo confronta con il catalogo di
# oggi e dice quali incontri non fanno più le stesse cose. Se la differenza è voluta lo si registra di nuovo, con traccia.sh senza revisione.
import hashlib, sys
now = None
for line in sys.stdin.buffer:
    if line.startswith(b'# '):
        if now: print(name, now.hexdigest()[:16])
        name, now = line[2:].decode().strip(), hashlib.sha256()
    else: now.update(line)
if now: print(name, now.hexdigest()[:16])
