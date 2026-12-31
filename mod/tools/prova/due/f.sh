# funzioni comuni, da caricare con source
cd "$(dirname "${BASH_SOURCE[0]}")"
C() { ./cmd.sh "$@"; }
relay() { for p in $(pgrep -f "server/server.js relay.json"); do [ "$(readlink /proc/$p/cwd)" = "$PWD" ] && kill $p; done; [ "$1" = spegni ] || { (setsid node ../../server/server.js relay.json > relay.log 2>&1 &); sleep 1; }; }
scafo() { local h c; h=$(C 8 1 ships | grep "(noi)" | grep -o "scafo [0-9]*/[0-9]* scudi [0-9]*"); c=$(C 9 1 ships | grep "(noi)" | grep -o "scafo [0-9]*/[0-9]* scudi [0-9]*"); echo "$1 | host $h | altro $c"; }
aperti() { local r=""; for i in 8 9; do for p in $(pgrep -f "PULSAR_LostColony.exe"); do tr '\0' '\n' < /proc/$p/environ 2>/dev/null | grep -q "^MELCHIOR_INSTANCE=$i" && { r="$r $i"; break; }; done; done; echo "copie aperte:$r"; }
arriva() { C 8 6 "jump $1" | tail -1; for i in $(seq 1 14); do C 8 1 skip >/dev/null; C 8 1 "enc why" | grep -q "curvatura False" && break; done; sleep ${2:-6}; }
