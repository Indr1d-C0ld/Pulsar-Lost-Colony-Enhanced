#!/usr/bin/env bash
# chiude solo le copie di prova, riconosciute dal loro WINEPREFIX
for p in $(pgrep -f "PULSAR_LostColony.exe"); do tr '\0' '\n' < /proc/$p/environ 2>/dev/null | grep -q "^WINEPREFIX=.*prova-tmp" && kill $p 2>/dev/null; done; sleep 3
