#!/usr/bin/env bash
# lotta.sh <arma> [giri] : due copie, bot, nave nemica, tutti con la stessa arma, incursione a bordo
source "$(dirname "$0")/f.sh"; bash entra.sh | tail -1
C 8 8 "bots 1 2 3" | tail -1; C 8 6 "spawn E_DESTROYER" | tail -1 | cut -c1-120; C 9 1 "armi conta" >/dev/null; C 8 1 "armi conta" "armi dai tutti $1" | tail -1
C 8 1 "board raid 33" | tail -1; for i in $(seq 1 ${2:-10}); do echo "-- $(date +%T)"; C 8 0 "armi chi" | grep " in 1\* " | cut -c1-72; C 8 3 "armi colpi"; aperti | grep -q "8 9" || { aperti; head -8 gioco/BepInEx/ErrorLog.log; break; }; done
echo "== altra copia"; C 9 1 "armi colpi" "armi chi" | cut -c1-110; C 8 1 "board stat" errori | cut -c1-300; C 9 1 errori | cut -c1-300; aperti
