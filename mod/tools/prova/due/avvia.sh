#!/usr/bin/env bash
# avvia.sh <istanza> [risoluzione]
P="$(cd "$(dirname "$0")" && pwd)"; G=gioco; W=prefisso; [ "$1" = 9 ] && [ -d "$P/gioco2" ] && { G=gioco2; W=prefisso2; }; cd "$P/$G"; export WINEPREFIX=$P/$W WINEDEBUG=-all WINEDLLOVERRIDES="winhttp=n,b;mscoree,mshtml=" MELCHIOR_INSTANCE=$1
exec wine explorer "/desktop=PULSAR$1,${2:-${FINESTRA:-640x360}}" "$(winepath -w "$P/$G/PULSAR_LostColony.exe")" -nolog >/dev/null 2>&1
