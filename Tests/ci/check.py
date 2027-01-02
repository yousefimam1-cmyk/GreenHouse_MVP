#!/usr/bin/env python3
"""Public repo guard: fail on phone-like numbers or deny-listed words. Prints file and line only, never the match."""
import re, subprocess, sys

PHONE = re.compile(r"(?<![\w.])(?:\d{9,}|\+\d{1,3}(?:[ -]?\d){7,}|0\d{1,2}[ -]\d{3}[ -]\d{3,4})(?!\w|\.\d)")
DENY = re.compile(r"\b(?:confidential|internal use only|iban|iqama|national id|commercial registration)\b", re.I)
SKIP = re.compile(r"\.meta$|^ProjectSettings/|^Packages/packages-lock\.json$|^Tests/ci/check\.py$")

bad = 0
for path in subprocess.check_output(["git", "ls-files", "-z"], text=True).split("\0"):
    if not path or SKIP.search(path):
        continue
    with open(path, "rb") as f:
        data = f.read()
    if b"\0" in data:
        continue
    for n, line in enumerate(data.decode("utf-8", "replace").splitlines(), 1):
        for name, rx in (("phone-like number", PHONE), ("deny-listed word", DENY)):
            if rx.search(line):
                print(f"::error file={path},line={n}::{name}")
                bad += 1
sys.exit(1 if bad else 0)
