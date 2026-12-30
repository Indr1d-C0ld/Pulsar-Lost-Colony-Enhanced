#!/usr/bin/env bash
# Collaudo fuori dal gioco: compila il mod in una cartella temporanea (senza installarlo) e prova salvataggi, battaglie e stazioni.
set -euo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"; ROOT="$HERE/../.."
GAME="$(cd "${GAME:-$ROOT/pre_assets/Pulsar.Lost.Colony.v1.2.10}" && pwd)"; DOTNET="${DOTNET:-$HOME/.dotnet/dotnet}"
TMP="$(mktemp -d)"; trap 'rm -rf "$TMP"' EXIT
OUT="$TMP" "$ROOT/mod/Melchior.Core/build.sh"
CSC="$(ls "$(dirname "$DOTNET")"/sdk/*/Roslyn/bincore/csc.dll | tail -1)"; REF="$(ls -d "$(dirname "$DOTNET")"/shared/Microsoft.NETCore.App/* | tail -1)"
refs=(); for f in "$REF"/System*.dll "$REF"/mscorlib.dll "$REF"/netstandard.dll; do case "$f" in *Native*) ;; *) refs+=("-r:$f") ;; esac; done
"$DOTNET" "$CSC" -noconfig -nostdlib -nologo -target:exe -langversion:latest -nowarn:CS1701,CS1702 "${refs[@]}" -out:"$TMP/Prova.dll" "$HERE/Prova.cs"
echo "{\"runtimeOptions\":{\"framework\":{\"name\":\"Microsoft.NETCore.App\",\"version\":\"$(basename "$REF")\"}}}" > "$TMP/Prova.runtimeconfig.json"
"$DOTNET" "$TMP/Prova.dll" "$TMP/Melchior.Core.dll" "$GAME" "$(cd "$ROOT/server" && pwd)/server.js" "$TMP"
