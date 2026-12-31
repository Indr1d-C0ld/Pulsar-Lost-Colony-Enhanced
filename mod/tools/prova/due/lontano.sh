#!/usr/bin/env bash
# lontano.sh : dà alla copia 9 una cartella e un profilo Wine suoi, e la collega al relay attraverso rete.js (ritardi irregolari), come un altro computer.
# Va lanciato dentro pre_assets/prova-tmp dopo prepara.sh. Il relay ascolta su 127.0.0.3, la rete finta su 127.0.0.2.
set -e; cd "$(dirname "$0")"; [ -e gioco2 ] && { echo "già fatto"; exit 1; }; cp -r gioco gioco2; cp -a prefisso prefisso2; rm -rf gioco2/BepInEx/config/melchior.{service,rivals,achievements.progress}.json* gioco2/BepInEx/config/melchior.cronache*
sed -i 's/^Host = .*/Host = 127.0.0.3/; s/^Fallback = .*/Fallback = 127.0.0.3/' gioco/BepInEx/config/melchior.core.cfg; sed -i 's/^Host = .*/Host = 127.0.0.2/; s/^Fallback = .*/Fallback = 127.0.0.2/' gioco2/BepInEx/config/melchior.core.cfg
sed -i 's/<PlayerName>.*<\/PlayerName>/<PlayerName>Lontano<\/PlayerName>/' gioco2/settings.xml
echo "{\"bind\":\"127.0.0.3\",\"publicHost\":\"auto\",\"masterPort\":4530,\"gamePort\":4531,\"adminBind\":\"127.0.0.3\",\"adminPort\":4580,\"dataDir\":\"$PWD/dati\"}" > relay.json; echo "pronto: ora relay, poi node rete.js"
