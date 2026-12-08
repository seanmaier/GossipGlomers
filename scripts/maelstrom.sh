#!/usr/bin/env bash
# Baut ein Modul (ein ausführbares Projekt unter src/) und testet es mit Maelstrom.
#
#   scripts/maelstrom.sh list                       Module und ihre Maelstrom-Argumente anzeigen
#   scripts/maelstrom.sh test <Modul> [args...]     bauen + testen; args ergänzen/überschreiben die Defaults
#   scripts/maelstrom.sh build <Modul>              nur bauen, gibt den Pfad zum Binary aus
#   scripts/maelstrom.sh serve                      Ergebnis-Browser auf http://localhost:8080
#
# Ein neues Modul wird testbar, indem man in seinem Projektordner eine Datei
# `maelstrom.args` anlegt, z. B. src/UniqueIds/maelstrom.args:
#
#     -w unique-ids --time-limit 30 --rate 1000 --node-count 3
#     --availability total --nemesis partition
#
# (Zeilen mit # sind Kommentare; --bin wird vom Skript gesetzt.)
# Der Modulname ist der Ordnername unter src/, Groß-/Kleinschreibung egal.
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
SRC_DIR="$ROOT/src"
BUILD_DIR="$ROOT/.build"
ARGS_FILE="maelstrom.args"

export PATH="$HOME/.local/bin:$HOME/.dotnet:$HOME/.local/opt/jre/bin:$PATH"
export DOTNET_ROOT="${DOTNET_ROOT:-$HOME/.dotnet}"
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1

die()  { printf '\033[1;31merror:\033[0m %s\n' "$*" >&2; exit 1; }
info() { printf '\033[1;34m==>\033[0m %s\n' "$*" >&2; }

usage() { sed -n '2,17s/^# \{0,1\}//p' "${BASH_SOURCE[0]}"; }

require() {
    for tool in "$@"; do
        command -v "$tool" >/dev/null || die "'$tool' nicht gefunden. Erst scripts/setup.sh ausführen."
    done
}

# Alle Projekte unter src/ mit <OutputType>Exe</OutputType>
modules() {
    local csproj
    for csproj in "$SRC_DIR"/*/*.csproj; do
        grep -qi '<OutputType>\s*Exe\s*</OutputType>' "$csproj" && basename "$(dirname "$csproj")"
    done
}

resolve_module() {
    local wanted="${1:-}" m
    [[ -n "$wanted" ]] || die "Kein Modul angegeben. Verfügbar: $(modules | tr '\n' ' ')"
    while read -r m; do
        if [[ "${m,,}" == "${wanted,,}" ]]; then echo "$m"; return; fi
    done < <(modules)
    die "Modul '$wanted' nicht gefunden. Verfügbar: $(modules | tr '\n' ' ')"
}

# Argumente aus maelstrom.args lesen (ohne Kommentare, auf Whitespace getrennt)
default_args() {
    local file="$SRC_DIR/$1/$ARGS_FILE"
    [[ -f "$file" ]] || return 0
    sed -e 's/#.*//' -e 's/\r$//' "$file" | tr -s '[:space:]' '\n' | sed '/^$/d'
}

build() {
    local module="$1" csproj out name
    require dotnet
    csproj="$(ls "$SRC_DIR/$module"/*.csproj | head -n1)"
    out="$BUILD_DIR/$module"
    info "Baue $module (Release)"
    dotnet publish "$csproj" -c Release -o "$out" --nologo -v quiet -clp:ErrorsOnly >&2 \
        || die "Build von $module fehlgeschlagen"
    name="$(dotnet msbuild "$csproj" -getProperty:AssemblyName 2>/dev/null)"
    [[ -x "$out/${name:-$module}" ]] || die "Binary $out/${name:-$module} nicht gefunden"
    echo "$out/${name:-$module}"
}

cmd_list() {
    local m args
    while read -r m; do
        args="$(default_args "$m" | tr '\n' ' ')"
        printf '%-20s %s\n' "$m" "${args:-(keine $ARGS_FILE: Argumente beim Aufruf angeben)}"
    done < <(modules)
}

cmd_test() {
    local module bin
    module="$(resolve_module "${1:-}")"; shift || true
    require maelstrom java
    command -v gnuplot >/dev/null \
        || info "⚠️  gnuplot fehlt: Maelstrom kann die Latenz-Plots nicht erstellen, das Ergebnis wird ':unknown' (sudo apt-get install -y gnuplot)."

    local -a args
    mapfile -t args < <(default_args "$module")
    args+=("$@")   # bei Maelstrom gewinnt bei doppelten Optionen die letzte Angabe
    (( ${#args[@]} )) || die "Keine Maelstrom-Argumente: src/$module/$ARGS_FILE anlegen oder z. B. '-w echo' angeben."

    bin="$(build "$module")"
    info "maelstrom test ${args[*]} --bin $bin"
    cd "$ROOT"   # Maelstrom schreibt seine Ergebnisse nach ./store
    set +e
    maelstrom test "${args[@]}" --bin "$bin"
    local status=$?
    set -e
    echo
    if (( status == 0 )); then
        info "✅ $module: alle Checks bestanden. Details: store/latest/  (Browser: scripts/maelstrom.sh serve)"
    else
        info "❌ $module: Test fehlgeschlagen (Exit $status). Logs: store/latest/node-logs/, Ergebnis: store/latest/results.edn"
    fi
    return "$status"
}

cmd_serve() {
    require maelstrom java
    cd "$ROOT"
    [[ -d store ]] || die "Noch keine Ergebnisse in store/. Erst einen Test laufen lassen."
    info "Ergebnisse unter http://localhost:8080 (Strg+C beendet)"
    exec maelstrom serve
}

case "${1:-}" in
    list)            cmd_list ;;
    test)            shift; cmd_test "$@" ;;
    build)           shift; build "$(resolve_module "${1:-}")" ;;
    serve)           cmd_serve ;;
    ""|-h|--help|help) usage ;;
    *)               usage; exit 1 ;;
esac
