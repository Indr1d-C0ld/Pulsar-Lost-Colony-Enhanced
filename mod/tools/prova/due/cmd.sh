#!/usr/bin/env bash
# cmd.sh <istanza> <attesa> "comando"... : comandi alla console di sviluppo di una copia, con le risposte
P="$(cd "$(dirname "$0")" && pwd)"; I=$1; W=$2; shift 2; G=$P/gioco; [ "$I" = 9 ] && [ -d "$P/gioco2" ] && G=$P/gioco2; declare -A N; for l in $G/BepInEx/LogOutput*.log; do N[$l]=$(wc -l < "$l"); done
printf '%s\n' "$@" > $G/BepInEx/config/melchior.cmd.$I; for i in $(seq 1 120); do [ -e $G/BepInEx/config/melchior.cmd.$I ] || break; sleep 0.5; done; sleep $W
for l in $G/BepInEx/LogOutput*.log; do tail -n +$((${N[$l]:-0}+1)) "$l"; done | grep -a "\[console$I\]" -A40 | grep -av '\[net\]\|\[bot\]\|\[notiziario\]\|\[flotte\]\|\[equipaggio\]' | cut -c1-400
