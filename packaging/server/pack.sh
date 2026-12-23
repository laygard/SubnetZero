#!/bin/sh
# Builds the dedicated server as a folder that runs without anything installed.
# Usage: packaging/server/pack.sh linux-x64|win-x64|... <target folder> [more options for dotnet publish]
set -eu
if [ $# -lt 2 ]; then
    echo "Usage: $0 <linux-x64|linux-arm64|win-x64> <target folder>" >&2
    exit 2
fi

system=$1
target=$2
shift 2
root=$(cd "$(dirname "$0")/../.." && pwd)
dotnet publish "$root/src/DedicatedServer" -c Release -r "$system" --self-contained -p:PublishSingleFile=true -p:DebugType=none -o "$target" "$@"
cp -r "$root/mods" "$target/"
cp "$root/LICENSE" "$target/"
cp "$root/docs/SERVER.md" "$target/"
case $system in
    win-*) cp "$root"/packaging/server/windows/* "$target/" ;;
    *) cp "$root"/packaging/server/linux/* "$target/" ;;
esac
