#!/usr/bin/env bash
# entra.sh [sola] : riavvia le copie; la 8 ospita (ingegneria), la 9 entra come capitano. Con «sola» parte soltanto chi ospita.
source "$(dirname "$0")/f.sh"; bash chiudi.sh; for g in gioco gioco2; do rm -f $g/BepInEx/config/melchior.cmd.* $g/BepInEx/LogOutput*.log $g/BepInEx/ErrorLog*.log; done
(setsid ./avvia.sh 8 >/dev/null 2>&1 &)
for i in $(seq 1 200); do grep -qa 'Missioni procedurali registrate' gioco/BepInEx/LogOutput.log 2>/dev/null && break; sleep 1; done; [ "$1" = sola ] || (setsid ./avvia.sh 9 >/dev/null 2>&1 &); sleep 22
C 8 2 intro >/dev/null; C 8 2 "menu PLAY" >/dev/null; C 8 3 "menu START_CREW" >/dev/null; C 8 15 "press AVVIA" >/dev/null
for i in $(seq 1 50); do C 8 2 ships | grep -q '(noi)' && break; done; C 8 2 "class 4" >/dev/null; C 8 5 "class ready" >/dev/null
[ "$1" = sola ] || { C 9 2 intro >/dev/null; C 9 2 "menu PLAY" >/dev/null; C 9 6 "menu JOIN_CREW" >/dev/null; C 9 5 "press Ufficiale's Game" | tail -1; for i in $(seq 1 60); do C 9 3 ships | grep -q '(noi)' && break; done; C 9 2 "class 0" >/dev/null; C 9 8 "class ready" >/dev/null; C 9 2 "class 0" >/dev/null; C 9 6 "class ready" >/dev/null; }
C 8 2 "class 4" >/dev/null; C 8 6 "class ready" >/dev/null; C 8 1 "armi assenti" | tail -2 # chi ospita deve ripetere la classe, se no non ha il personaggio
