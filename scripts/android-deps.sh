#!/bin/bash
# Fetch and build Android native deps at pinned versions (matches upstream CI process).
# Env: NDK_HOME (e.g. /c/Android/sdk/ndk/29.0.14206865)
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
AND="$ROOT/android"
HEV_COMMIT=64cc609f945253b0e9ebc56317d544268f3c68c1
XRAYLITE_TAG=v26.9.9
AAR_SHA256=9ecf4c921568d8f4cb8550d3bafe08ff6f1d1984f45a6ad183dcdf52ee9302de

if [ ! -d "$AND/hev-socks5-tunnel/.git" ]; then
  git clone -q https://github.com/heiher/hev-socks5-tunnel "$AND/hev-socks5-tunnel"
fi
git -C "$AND/hev-socks5-tunnel" checkout -q "$HEV_COMMIT"
git -C "$AND/hev-socks5-tunnel" submodule update -q --init --recursive
bash "$ROOT/scripts/resolve-git-symlinks.sh" "$AND/hev-socks5-tunnel" >/dev/null

mkdir -p "$AND/V2rayNG/app/libs"
AAR="$AND/V2rayNG/app/libs/libv2ray.aar"
if ! echo "$AAR_SHA256  $AAR" | sha256sum -c --status 2>/dev/null; then
  curl -fsSL -o "$AAR" "https://github.com/2dust/AndroidLibXrayLite/releases/download/$XRAYLITE_TAG/libv2ray.aar"
  echo "$AAR_SHA256  $AAR" | sha256sum -c --status || { echo "libv2ray.aar checksum mismatch"; exit 1; }
fi

HEV_ROOT="$AND" bash "$ROOT/scripts/compile-hevtun-windows.sh"
cp -r "$AND/libs/"* "$AND/V2rayNG/app/libs/"
echo "android deps ready"
