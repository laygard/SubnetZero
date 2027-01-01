#!/usr/bin/env bash
# Translates every shader once and leaves the result in src/Game/.godot/shader_cache, where the export finds it (see src/Game/addons/shader_cache).
# No graphics card is needed, only xvfb and mesa-vulkan-drivers. Without the folder a package works as well, its very first loading just takes longer.
# Usage: shaders.sh [godot]
set -euo pipefail

godot=${1:-godot}
root=$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)
to="$root/src/Game/.godot/shader_cache"
work=$(mktemp -d)
trap 'rm -rf "${work:?}"' EXIT

translate() {
  local folder="$work/$1"
  mkdir "$folder"
  # Everything that a player can switch on. What is switched off later needs no other shader.
  XDG_DATA_HOME="$folder/data" XDG_CACHE_HOME="$folder/cache" timeout 360 xvfb-run -a -s "-screen 0 480x270x24" "$godot" --path "$root/src/Game" \
    --rendering-method forward_plus --audio-driver Dummy --resolution 480x270 \
    -- --autotest shaders --patience 300 --quality ultra --graphics "upscaling=2,rays=$1" "${@:2}" > "$folder/log.txt" 2>&1 || true
  if ! grep -q "AUTOTEST shaders PASSED" "$folder/log.txt" || grep -B 2 -A 3 "SHADER ERROR" "$folder/log.txt"; then
    tail -40 "$folder/log.txt"
    return 1
  fi
}

# The engine saves nothing that it finds there.
rm -rf "${to:?}"

# At the same time, because each one has long stretches on a single thread. Cards that cannot send rays get other programs.
translate 1 & first=$!
translate 0 --no-rays & second=$!
wait "$first"
wait "$second"

if [ "$(find "$work/0/data" -name '*.cache' -printf '%f\n' | sort)" = "$(find "$work/1/data" -name '*.cache' -printf '%f\n' | sort)" ]; then
  echo "This driver cannot send rays, so their programs are missing." >&2
  exit 1
fi

mkdir -p "$to"
for rays in 0 1; do
  cp -R "$(find "$work/$rays/data" -type d -name shader_cache)/." "$to/"
done
echo "$(find "$to" -name '*.cache' | wc -l) translated shaders, $(du -sm "$to" | cut -f1) MB"
