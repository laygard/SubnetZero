#!/usr/bin/env bash
# Finds the version of the game and checks that it is the same everywhere.
# Usage: check-version.sh [tag]    A tag has to be v1.2.3, or v1.2.3-something for a test version.
set -euo pipefail

root=$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)
tag=${1:-}
# Protocol.GameVersion is the version of the assembly, which comes from here.
code=$(sed -nE 's|.*<Version>([^<]+)</Version>.*|\1|p' "$root/Directory.Build.props")
godot=$(sed -nE 's|^config/version="([^"]+)".*|\1|p' "$root/src/Game/project.godot")
fail() { echo "::error::$1" >&2; exit 1; }

[[ "$code" =~ ^[0-9]+\.[0-9]+\.[0-9]+$ ]] || fail "Directory.Build.props: '$code' is not a version like 1.2.3"
[ "$code" = "$godot" ] || fail "Directory.Build.props says $code, src/Game/project.godot says $godot"
version=$code
if [ -n "$tag" ]; then
  [[ "$tag" =~ ^v[0-9]+\.[0-9]+\.[0-9]+(-[0-9A-Za-z.]+)?$ ]] || fail "the tag '$tag' is not like v1.2.3 or v1.2.3-beta1"
  version=${tag#v}
  [ "${version%%-*}" = "$code" ] || fail "the tag is $tag, but the game is version $code. Change Directory.Build.props and src/Game/project.godot first"
fi

echo "code=$code"
echo "version=$version"
