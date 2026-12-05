"""Builds slim geoip.dat / geosite.dat for the Android APK.

Xray's geo files are protobuf lists (GeoIPList / GeoSiteList): top-level field 1 repeated,
each entry has its category name in field 1. We keep only the categories gozar's routing
presets use, so the APK carries a few MB instead of ~28 MB.

  python scripts/slim-geodata.py <src_dir_with_dat_files> <out_dir>
"""
import os
import sys

GEOIP = {"private", "ir", "cn", "ru", "google", "telegram", "twitter", "netflix", "fastly", "facebook"}
GEOSITE = {"private", "category-ir", "cn", "category-ru", "google", "gfw", "greatfire"}


def varint(b, i):
    shift = val = 0
    while True:
        c = b[i]
        i += 1
        val |= (c & 0x7F) << shift
        if not c & 0x80:
            return val, i
        shift += 7


def encode_varint(v):
    out = bytearray()
    while True:
        c = v & 0x7F
        v >>= 7
        if v:
            out.append(c | 0x80)
        else:
            out.append(c)
            return bytes(out)


def entries(data):
    """Yields (raw_entry_bytes, category) for each top-level field-1 message."""
    i = 0
    while i < len(data):
        key, i = varint(data, i)
        if key != (1 << 3 | 2):
            raise ValueError(f"unexpected top-level key {key}")
        n, i = varint(data, i)
        body = data[i:i + n]
        i += n
        k, j = varint(body, 0)
        if k != (1 << 3 | 2):
            raise ValueError("entry does not start with its category")
        ln, j = varint(body, j)
        yield body, body[j:j + ln].decode().lower()


def slim(src, dst, keep):
    data = open(src, "rb").read()
    out = bytearray()
    found = set()
    for body, cat in entries(data):
        if cat in keep:
            found.add(cat)
            out += encode_varint(1 << 3 | 2) + encode_varint(len(body)) + body
    missing = keep - found
    if missing:
        raise SystemExit(f"{os.path.basename(src)}: categories not found: {sorted(missing)}")
    open(dst, "wb").write(out)
    print(f"{os.path.basename(dst)}: {len(data):,} -> {len(out):,} bytes ({len(found)} categories)")


if __name__ == "__main__":
    src, out = sys.argv[1], sys.argv[2]
    os.makedirs(out, exist_ok=True)
    slim(os.path.join(src, "geoip.dat"), os.path.join(out, "geoip.dat"), GEOIP)
    slim(os.path.join(src, "geosite.dat"), os.path.join(out, "geosite.dat"), GEOSITE)
    raw = open(os.path.join(src, "geoip-only-cn-private.dat"), "rb").read()
    open(os.path.join(out, "geoip-only-cn-private.dat"), "wb").write(raw)
    print(f"geoip-only-cn-private.dat: {len(raw):,} bytes (copied)")
