#!/usr/bin/env python
"""Exact-string patch preserving a file's line endings. Usage: patch.py FILE <<< 'OLD\n===\nNEW'"""
import sys
p = sys.argv[1]
raw = open(p, 'rb').read().decode('utf-8')
crlf = '\r\n' in raw
text = raw.replace('\r\n', '\n')
old, new = sys.stdin.read().split('\n===\n', 1)
new = new.rstrip('\n') if not old.endswith('\n') else new
if text.count(old) != 1:
    sys.exit(f"patch: expected 1 match in {p}, found {text.count(old)}")
text = text.replace(old, new)
open(p, 'wb').write((text.replace('\n', '\r\n') if crlf else text).encode('utf-8'))
print("patched", p)
