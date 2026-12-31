#!/usr/bin/env bash
# Esegue tutto il catalogo degli incontri nel mondo finto (Finto.cs) e ne scrive la traccia: testi, pesi, scelte ed effetti in dodici situazioni.
# Uso: traccia.sh <file di uscita> [revisione git]   senza revisione si usa la cartella di lavoro.
#      Per vedere che cosa cambia rispetto a una versione:  traccia.sh prima.txt 9dfd253; traccia.sh dopo.txt; diff prima.txt dopo.txt
set -euo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"; ROOT="$(cd "$HERE/../../.." && pwd)"; FUORI="$(realpath -m "${1:?indica il file di uscita}")"; REV="${2:-}"
DOTNET="${DOTNET:-$HOME/.dotnet/dotnet}"; CSC="$(ls "$(dirname "$DOTNET")"/sdk/*/Roslyn/bincore/csc.dll | tail -1)"; REF="$(ls -d "$(dirname "$DOTNET")"/shared/Microsoft.NETCore.App/* | tail -1)"
T="$(mktemp -d)"; trap 'rm -rf "$T"' EXIT; mkdir -p "$T/src" "$T/incontri"
if [ -n "$REV" ]; then
  for f in $(git -C "$ROOT" ls-tree --name-only "$REV" mod/Melchior.Core/ | grep -E '/(Encounter|Formula)[A-Za-z]*\.cs$'); do git -C "$ROOT" show "$REV:$f" > "$T/src/$(basename "$f")"; done
  if git -C "$ROOT" cat-file -e "$REV:mod/incontri" 2>/dev/null; then git -C "$ROOT" archive "$REV" mod/incontri | tar -x -C "$T/incontri" --strip-components=2; fi
else cp "$ROOT"/mod/Melchior.Core/{Encounter,Formula}*.cs "$T/src/" 2>/dev/null || true; [ -d "$ROOT/mod/incontri" ] && cp -r "$ROOT/mod/incontri/." "$T/incontri/"; fi
sed -i 's/static readonly System.Random rng = new();/static System.Random rng = new();/' "$T"/src/*.cs # la sonda deve poter fissare il caso
refs=(); for f in "$REF"/System*.dll "$REF"/mscorlib.dll "$REF"/netstandard.dll; do case "$f" in *Native*) ;; *) refs+=("-r:$f") ;; esac; done
"$DOTNET" "$CSC" -noconfig -nostdlib -nologo -target:exe -langversion:latest -nowarn:CS1701,CS1702,CS8632,CS0649,CS0414,CS0169 "${refs[@]}" -out:"$T/Sonda.dll" "$HERE/Finto.cs" "$HERE/Sonda.cs" "$ROOT/mod/Melchior.Core/SafeFile.cs" "$T"/src/*.cs
echo "{\"runtimeOptions\":{\"framework\":{\"name\":\"Microsoft.NETCore.App\",\"version\":\"$(basename "$REF")\"}}}" > "$T/Sonda.runtimeconfig.json"
"$DOTNET" "$T/Sonda.dll" "$T/incontri" ${GIOCATORI:+"$GIOCATORI"} > "$FUORI"
