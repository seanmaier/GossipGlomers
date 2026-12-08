#!/usr/bin/env bash
# Installiert alles, was zum Testen der Gossip-Glomers-Module mit Maelstrom nötig ist.
#
#   - .NET SDK 10        -> ~/.dotnet                (ohne sudo, via dotnet-install.sh)
#   - Java (Temurin 21)  -> ~/.local/opt/jre         (ohne sudo, nur falls kein Java >= 11 da ist)
#   - Maelstrom          -> ~/.local/opt/maelstrom   (ohne sudo, Link in ~/.local/bin)
#   - gnuplot, graphviz  -> apt                      (braucht sudo; fragt nach dem Passwort)
#
# Das Skript kann beliebig oft ausgeführt werden; bereits Installiertes wird übersprungen.
# Optionen:  --no-sudo   apt-Pakete nicht installieren, nur Hinweis ausgeben
set -euo pipefail

DOTNET_CHANNEL="10.0"
JAVA_MAJOR="21"
MAELSTROM_FALLBACK_VERSION="0.2.4"

OPT_DIR="$HOME/.local/opt"
BIN_DIR="$HOME/.local/bin"
DOTNET_DIR="$HOME/.dotnet"
USE_SUDO=1
[[ "${1:-}" == "--no-sudo" ]] && USE_SUDO=0

info()  { printf '\033[1;34m==>\033[0m %s\n' "$*"; }
ok()    { printf '\033[1;32m ok\033[0m %s\n' "$*"; }
warn()  { printf '\033[1;33m !!\033[0m %s\n' "$*" >&2; }

mkdir -p "$OPT_DIR" "$BIN_DIR"
export PATH="$BIN_DIR:$DOTNET_DIR:$OPT_DIR/jre/bin:$PATH"

case "$(uname -m)" in
    x86_64)        ARCH_JAVA="x64";     ARCH_DOTNET="x64" ;;
    aarch64|arm64) ARCH_JAVA="aarch64"; ARCH_DOTNET="arm64" ;;
    *) warn "Nicht unterstützte Architektur: $(uname -m)"; exit 1 ;;
esac

for tool in curl tar; do
    command -v "$tool" >/dev/null || { warn "'$tool' fehlt: sudo apt-get install -y $tool"; exit 1; }
done

# ---------------------------------------------------------------- .NET SDK
if dotnet --list-sdks 2>/dev/null | grep -q "^${DOTNET_CHANNEL%%.*}\."; then
    ok ".NET SDK $(dotnet --version) vorhanden"
else
    info "Installiere .NET SDK $DOTNET_CHANNEL nach $DOTNET_DIR"
    curl -fsSL https://dot.net/v1/dotnet-install.sh -o /tmp/dotnet-install.sh
    bash /tmp/dotnet-install.sh --channel "$DOTNET_CHANNEL" --install-dir "$DOTNET_DIR" --architecture "$ARCH_DOTNET"
    rm -f /tmp/dotnet-install.sh
    ok ".NET SDK $("$DOTNET_DIR/dotnet" --version) installiert"
fi

# ---------------------------------------------------------------- Java
java_major() {
    java -version 2>&1 | awk -F '"' '/version/ { split($2, v, "."); print (v[1] == "1" ? v[2] : v[1]) }'
}
if command -v java >/dev/null && [[ "$(java_major)" -ge 11 ]]; then
    ok "Java $(java_major) vorhanden"
else
    info "Installiere Temurin JRE $JAVA_MAJOR nach $OPT_DIR/jre"
    rm -rf "$OPT_DIR/jre" && mkdir -p "$OPT_DIR/jre"
    curl -fsSL "https://api.adoptium.net/v3/binary/latest/$JAVA_MAJOR/ga/linux/$ARCH_JAVA/jre/hotspot/normal/eclipse" \
        | tar -xz -C "$OPT_DIR/jre" --strip-components=1
    ok "Java $(java_major) installiert"
fi

# ---------------------------------------------------------------- Maelstrom
if [[ -x "$OPT_DIR/maelstrom/maelstrom" ]]; then
    ok "Maelstrom vorhanden ($OPT_DIR/maelstrom)"
else
    version="$(curl -fsSL https://api.github.com/repos/jepsen-io/maelstrom/releases/latest 2>/dev/null \
               | sed -n 's/.*"tag_name": *"v\{0,1\}\([^"]*\)".*/\1/p' | head -n1)"
    version="${version:-$MAELSTROM_FALLBACK_VERSION}"
    info "Installiere Maelstrom $version nach $OPT_DIR/maelstrom"
    rm -rf "$OPT_DIR/maelstrom"
    url="https://github.com/jepsen-io/maelstrom/releases/download/v$version/maelstrom.tar.bz2"
    if command -v bzip2 >/dev/null; then
        curl -fsSL "$url" | tar -xj -C "$OPT_DIR"
    else   # kein bzip2 (braucht apt): mit Pythons bz2-Modul entpacken
        curl -fsSL "$url" \
            | python3 -c 'import bz2, sys; sys.stdout.buffer.write(bz2.decompress(sys.stdin.buffer.read()))' \
            | tar -x -C "$OPT_DIR"
    fi
    ok "Maelstrom $version installiert"
fi
ln -sf "$OPT_DIR/maelstrom/maelstrom" "$BIN_DIR/maelstrom"

# ---------------------------------------------------------------- gnuplot / graphviz (apt)
missing=()
command -v gnuplot >/dev/null || missing+=(gnuplot)
command -v dot     >/dev/null || missing+=(graphviz)
command -v bzip2   >/dev/null || missing+=(bzip2)
if (( ${#missing[@]} == 0 )); then
    ok "gnuplot und graphviz vorhanden"
elif (( USE_SUDO )) && [[ -t 0 ]]; then
    info "Installiere ${missing[*]} via apt (sudo-Passwort nötig)"
    sudo apt-get update -qq && sudo apt-get install -y --no-install-recommends "${missing[@]}"
else
    warn "Fehlt: ${missing[*]}. Maelstrom braucht gnuplot für die Latenz-Plots."
    warn "Installieren mit:  sudo apt-get install -y ${missing[*]}"
fi

# ---------------------------------------------------------------- PATH in ~/.bashrc
MARKER="# >>> gossip-glomers tools >>>"
if ! grep -qF "$MARKER" "$HOME/.bashrc" 2>/dev/null; then
    cat >> "$HOME/.bashrc" <<EOF

$MARKER
export DOTNET_ROOT="\$HOME/.dotnet"
export DOTNET_CLI_TELEMETRY_OPTOUT=1
export PATH="\$HOME/.local/bin:\$HOME/.dotnet:\$HOME/.dotnet/tools:\$HOME/.local/opt/jre/bin:\$PATH"
# <<< gossip-glomers tools <<<
EOF
    ok "PATH-Einträge in ~/.bashrc ergänzt (neue Shell öffnen oder: source ~/.bashrc)"
fi

info "Fertig. Test starten mit:  scripts/maelstrom.sh test Echo"
