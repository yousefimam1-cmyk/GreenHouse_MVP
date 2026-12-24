#!/usr/bin/env python3
"""Checks every frame of clip_*.mp4 + clip_*.csv: camera jitter, frozen frames, flicker, flat pictures, a player who does not move. Usage: motion.py <folder> -> motion.json"""
import csv, glob, json, math, os, subprocess, sys
out = {}
for mp4 in sorted(glob.glob(os.path.join(sys.argv[1], "clip_*.mp4"))):
    n = os.path.basename(mp4)[5:-4]; rows = list(csv.DictReader(open(mp4[:-4] + ".csv"))); f = {k: [float(r[k]) for r in rows] for k in rows[0]} if rows else None
    if not f: out[n] = "no frames"; continue
    w = 160; h = 90
    raw = subprocess.run(["ffmpeg", "-loglevel", "error", "-i", mp4, "-vf", f"scale={w}:{h}", "-pix_fmt", "gray", "-f", "rawvideo", "-"], capture_output=True).stdout
    fr = [raw[i:i + w * h] for i in range(0, len(raw) - w * h + 1, w * h)]
    flat = []; hist = [0] * 16
    for i in range(0, len(fr), 6):
        hist = [0] * 16
        for x in fr[i]: hist[x >> 4] += 1
        if max(hist) > .85 * w * h: flat.append(round(i / 60, 2))
    lum = [sum(x) / len(x) for x in fr]; dif = [sum(abs(a - b) for a, b in zip(x, y)) / len(x) for x, y in zip(fr, fr[1:])]
    step = [math.dist((f["cx"][i], f["cy"][i], f["cz"][i]), (f["cx"][i + 1], f["cy"][i + 1], f["cz"][i + 1])) for i in range(len(rows) - 1)]
    turn = [abs((f["yaw"][i + 1] - f["yaw"][i] + 180) % 360 - 180) + abs((f["pitch"][i + 1] - f["pitch"][i] + 180) % 360 - 180) for i in range(len(rows) - 1)]
    t = lambda i: round(i / 60, 2)
    jerk = [t(i) for i in range(1, len(step) - 1) if abs(step[i] - (step[i - 1] + step[i + 1]) / 2) > 0.03]
    snap = [t(i) for i in range(1, len(turn) - 1) if abs(turn[i] - (turn[i - 1] + turn[i + 1]) / 2) > 0.8]
    moving = [i for i in range(min(len(dif), len(step))) if step[i] > 0.01 or turn[i] > 0.05]
    frozen = [t(i) for i in moving if dif[i] < 0.02]
    flick = [t(i) for i in range(1, len(lum) - 1) if abs(lum[i] - (lum[i - 1] + lum[i + 1]) / 2) > 2.5]
    pop = [t(i) for i in range(2, len(dif) - 2) if dif[i] > 4 and dif[i] > 4 * (sorted(dif[max(0, i - 5):i + 6])[len(dif[max(0, i - 5):i + 6]) // 2] + .1)]
    body = [math.dist((f["bx"][i], f["bz"][i]), (f["bx"][i + 1], f["bz"][i + 1])) for i in range(len(rows) - 1)]
    going = [i for i in range(len(body)) if body[i] > 0.005]; walked = sum(body)
    wrong = []
    dead = [t(i) for i in range(1, len(lum) - 1) if lum[i] < 0.4 * min(lum[i - 1], lum[i + 1])]   # one dark frame between two normal ones
    if dead: wrong.append(f"{len(dead)} single black frames, first at {dead[0]} s")
    if rows and max(f["cx"]) == min(f["cx"]) == 0: wrong.append("no camera position recorded: jerks were NOT checked")
    if flat: wrong.append(f"{len(flat)} flat one-colour pictures, first at {flat[0]} s")
    if len(frozen) > 6: wrong.append(f"{len(frozen)} frozen frames while the camera moves")
    if len(jerk) > 3: wrong.append(f"{len(jerk)} camera jerks, first at {jerk[0]} s")
    if len(snap) > 12: wrong.append(f"{len(snap)} view snaps, first at {snap[0]} s")
    if len(flick) > 3: wrong.append(f"{len(flick)} flickers, first at {flick[0]} s")
    if len(pop) > 3: wrong.append(f"{len(pop)} sudden picture changes, first at {pop[0]} s")
    if not n.startswith("day") and walked < 3: wrong.append(f"the player was told to move but went only {walked:.1f} m")
    if len(rows) > len(fr) + 2: wrong.append(f"{len(rows)} frames played, {len(fr)} in the clip")
    out[n] = {"wrong": wrong, "moved_m": round(walked, 1), "frames": len(fr), "seconds": t(len(fr)), "camera_jerks": [len(jerk), jerk[:8]], "view_snaps": [len(snap), snap[:8]], "frozen": [len(frozen), frozen[:8]], "flicker": [len(flick), flick[:8]], "pops": [len(pop), pop[:8]]}
json.dump(out, open(os.path.join(sys.argv[1], "motion.json"), "w"), indent=1)
for k, v in out.items(): print(k, json.dumps(v))
