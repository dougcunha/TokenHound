#!/usr/bin/env bash
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
LIB_NAME="libgtk4-layer-shell.so.0"

find_layer_shell() {
    local path
    path="$(ldconfig -p 2>/dev/null | awk -v lib="$LIB_NAME" '$1 == lib { print $NF; exit }')"
    if [[ -n "${path:-}" && -f "$path" ]]; then
        echo "$path"
        return 0
    fi

    for candidate in \
        "/usr/lib/x86_64-linux-gnu/$LIB_NAME" \
        "/usr/lib/aarch64-linux-gnu/$LIB_NAME" \
        "/usr/lib64/$LIB_NAME" \
        "/usr/lib/$LIB_NAME"; do
        if [[ -f "$candidate" ]]; then
            echo "$candidate"
            return 0
        fi
    done

    return 1
}

if LIB_PATH="$(find_layer_shell)"; then
    export LD_PRELOAD="${LIB_PATH}${LD_PRELOAD:+:$LD_PRELOAD}"
else
    echo "Warning: $LIB_NAME not found (install with: sudo apt install libgtk4-layer-shell0). Running as regular window." >&2
fi

exec dotnet run --project "$SCRIPT_DIR/TokenHound.App.Linux.csproj" "$@"
