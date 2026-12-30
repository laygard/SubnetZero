#!/usr/bin/env bash
# Makes one finished package: adds the texts and the licences and packs everything into one top folder.
# Usage: pack.sh game|server system version folder-with-the-program output-folder
set -euo pipefail

kind=$1 system=$2 version=$3 source=$4 output=$5
texts=$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)
case "$kind" in
  game) name="SubnetZero-$version-$system" ;;
  server) name="SubnetZero-Server-$version-$system" ;;
  *) echo "unknown kind '$kind'" >&2; exit 2 ;;
esac

mkdir -p "$output"
output=$(cd "$output" && pwd)
work=$(mktemp -d)
trap 'rm -rf "${work:?}"' EXIT
mkdir "$work/$name"
if [ "$system" = macos ]; then
  # Keeps everything that belongs to the signature.
  ditto "$source" "$work/$name"
  mods="$work/$name/SubnetZero.app/Contents/Resources/mods"
else
  cp -R "$source/." "$work/$name/"
  mods="$work/$name/mods"
fi

# Without the base game nothing starts. Better no package than one like that.
test -s "$mods/base/mod.json" || { echo "the mods are missing in $source" >&2; exit 1; }
# The game needs Godot's C# library with the repair from tools/godot-fix, otherwise it can crash. The mark stands in the file as text.
if [ "$kind" = game ]; then
  library=$(find "$work/$name" -name GodotSharp.dll)
  { [ -n "$library" ] && grep -q "SubnetZero.GodotFix" "$library"; } || { echo "GodotSharp.dll in $source is not repaired, see tools/godot-fix" >&2; exit 1; }
fi
# With an ending, so that a double click opens it on Windows.
if [ -e "$work/$name/LICENSE" ]; then mv "$work/$name/LICENSE" "$work/$name/LICENSE.txt"; fi
cp "$texts/../../LICENSE" "$work/$name/LICENSE.txt"
cp "$texts/THIRD-PARTY.txt" "$work/$name/"
for language in LIESMICH README; do
  sed "s/@VERSION@/$version/g" "$texts/$language-$kind.txt" > "$work/$name/$language.txt"
done

cd "$work"
case "$system" in
  macos) ditto -c -k --keepParent "$name" "$output/$name.zip" ;;
  # The runners with Windows have 7z but no zip, those with Linux have both.
  win*) if command -v 7z > /dev/null; then 7z a -bso0 -tzip "$output/$name.zip" "$name"; else zip -qr "$output/$name.zip" "$name"; fi ;;
  # Keeps the permission to run the program, which a zip file often loses.
  *) tar --owner=0 --group=0 -czf "$output/$name.tar.gz" "$name" ;;
esac
ls -l "$output"
