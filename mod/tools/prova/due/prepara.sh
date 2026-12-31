#!/usr/bin/env bash
# prepara.sh : crea una copia temporanea del gioco (dal pacchetto in dist/), con relay locale, in pre_assets/prova-tmp. Non tocca il gioco installato.
set -e; R="$(cd "$(dirname "$0")/../../../.." && pwd)"; P=$R/pre_assets/prova-tmp; [ -e "$P" ] && { echo "esiste già: $P"; exit 1; }
mkdir -p "$P"; cp -r "$R/dist/PULSAR-Melchior" "$P/gioco"; cp -a "$R/wineprefix" "$P/prefisso"; cp "$(dirname "$0")"/{avvia,cmd,f,entra,chiudi,lotta,lontano}.sh "$(dirname "$0")/rete.js" "$P/"; chmod +x "$P"/*.sh
sed -i 's/^Host = .*/Host = 127.0.0.1/; s/^Fallback = .*/Fallback = 127.0.0.1/; s/^DevConsole = .*/DevConsole = true/; s/^Densita = .*/Densita = 0/' "$P/gioco/BepInEx/config/melchior.core.cfg"
echo "{\"bind\":\"127.0.0.1\",\"masterPort\":4530,\"gamePort\":4531,\"adminPort\":4580,\"dataDir\":\"$P/dati\"}" > "$P/relay.json"; echo "pronta: $P"
