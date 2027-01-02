#!/usr/bin/env python3
"""Red when out/results.json is missing or not ok, or Player.log is missing or has an exception."""
import json, re, sys

fail = []
try:
    with open("out/results.json", encoding="utf-8-sig") as f:
        if json.load(f).get("ok") is not True:
            fail.append("results.json ok is not true")
except (OSError, ValueError, AttributeError):
    fail.append("results.json missing or unreadable")
try:
    with open("out/Player.log", encoding="utf-8", errors="replace") as f:
        hits = [l.strip() for l in f if re.search(r"\w*Exception\b\s*:|Unhandled Exception|Crash!!!", l)]
    if hits:
        fail.append(f"{len(hits)} exception line(s) in Player.log, first: {hits[0][:200]}")
except OSError:
    fail.append("Player.log missing")
for m in fail:
    print(f"::error::{m}")
sys.exit(1 if fail else 0)
