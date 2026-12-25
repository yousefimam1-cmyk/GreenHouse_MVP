#!/usr/bin/env python3
"""Money of a new farm (check of Prices, Cropbed, FarmFields numbers) on both maps, from the game's own data files: the first 10 hours and a farm of 3 years (60 days).
A normal player: 2 fields (2.8 dunams), the greenhouses, animals, contracts, two leased parcels, then machines. Usage: simulate.py <repo root>"""
import json, sys, os
R = os.path.join(sys.argv[1], "Assets/Resources/Data"); L = lambda p: json.load(open(os.path.join(R, p), encoding="utf-8"))
P = L("Realism/prices.json"); price = {i["id"]: i for i in P["items"]}; LAND = P["landScale"]
crops = {c["id"]: c for f in ("FarmCore/00_core.json", "FarmCore/93_egypt.json") for c in L(f)["crops"]}
MISSION = [m["reward"] for m in L("missions.json")["missions"]]
MIN_AWAKE = 16.0                       # real minutes of a day when the player sleeps at night (24-minute day)
def sim(key, region):
    p = lambda i: (price[i][key] or [0])[0]; m = next(x for x in P["money"] if x["id"] == region)
    summer, winter = ("tomato", "potato") if key == "najd" else ("rice", "potato")
    cash, land, day, log, owned = m["startNew"], 2.8, 0, [], []
    dream = {"najd": ["impl.Sprayer", "truck.0", "veh.sedan_old", "veh.trailer_flat", "animal.cow", "truck.1", "veh.pickup_double", "impl.Baler", "veh.truck_half", "land.dunam", "veh.combine"],
             "delta": ["truck.0", "veh.motorbike", "veh.trailer_flat", "veh.tuktuk", "animal.buffalo", "truck.1", "animal.buffalo", "veh.pickup_double", "veh.truck_half", "land.dunam", "veh.combine"]}[key]
    income = 0
    while day < 60:
        day += 1; season = ((day - 1) // 5) % 4                              # spring, summer, autumn, winter
        c = winter if season in (2, 3) else (summer if season == 1 or key == "najd" and season == 0 else "potato")
        if key == "najd" and season == 1: c = "sorghum"
        d = crops[c]; cycle = d["growDays"] + 1.0
        lease = (1.44 if day > 6 else 0) + (2.16 if day > 16 else 0)          # neighbours' land, leased by the season
        gross = d["yieldT"] * 100 * LAND / 10 * p("good." + c) * 0.72       # 72 %: weeds, water and glut of a normal player
        net = (gross - p("seed." + c) - 0.4 * p("amend.urea")) * (land + lease * 0.7) / cycle - lease * p("land.dunam") * m["landRent"] * 0.5 / 5
        beds = 8 * 5 * 20 * 3 * 0.45 * p("good.crops") * 0.7                 # 8 beds, 100 kg a picking, 3 pickings a day, 45 % caught
        eggs = 6 * 14 * p("good.eggs") + owned.count("animal.cow") * 84 * p("good.milk") + owned.count("animal.buffalo") * 84 * p("good.milk") - 5 * p("feed") / 10
        jobs = 0.45 * m["reward"] * 210                                      # a field job every second day
        mission = MISSION[day - 1] * m["reward"] if day <= len(MISSION) else 60 * m["reward"]
        cost = 25 * p("fuel") + 30 * p("power.kwh") * 2
        got = net + beds + eggs + jobs + mission - cost; income += got; cash += got
        while dream and cash > p(dream[0]) * 1.25 + p("seed." + c) * land:
            x = dream.pop(0); cash -= p(x); owned.append(x); log.append((day, day * MIN_AWAKE / 60, x, p(x)))
            if x == "land.dunam": land += 1
        if day in (1, 5, 10, 20, 37, 40, 60): log.append((day, day * MIN_AWAKE / 60, "  cash", round(cash)))
    print(f"\n{region}: start {m['startNew']:,}; income of 3 years {round(income):,}; left to buy: {dream or 'nothing'}")
    for d, h, x, v in log: print(f"  day {d:2d}  {h:4.1f} h  {x:20s} {v:>12,.0f}")
for k, r in (("najd", "najd"), ("delta", "nile_delta")): sim(k, r)
