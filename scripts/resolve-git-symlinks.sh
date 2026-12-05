#!/bin/bash
# Replace git symlink placeholders (mode 120000, checked out as text on Windows) with real file copies.
set -euo pipefail
root="${1:?repo dir}"
git -C "$root" submodule foreach --recursive --quiet 'echo "$toplevel/$sm_path"' | { echo "$root"; cat; } | while read -r repo; do
  git -C "$repo" ls-files -s | awk '$1=="120000"{print $4}' | while read -r link; do
    f="$repo/$link"; target="$(cat "$f")"; src="$(dirname "$f")/$target"
    [ -e "$src" ] && { rm -f "$f"; cp -r "$src" "$f"; echo "resolved $link"; }
  done
done
