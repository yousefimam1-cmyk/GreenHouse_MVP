# Planting planner - design (vp-plant)

Owner brief: "the planting optimise system is too dumb, make it more fun and smart; research real life, gamify it, see how other games do it."

## What was there
- `FarmFields.CropToSow()`: seeder crop = the one picked on the Fields page, else the last seed bought, else the
  **first in-season seed you own**. No reasons, no soil, no market, no water, no rotation look-ahead.
- Already real (and reused, not duplicated): sowing windows (`FcData.InSowingWindow`), rotation table by crop
  family (`FcData.Rotation`, legume -> grain +20 %), seed rate Low/Normal/High (`FarmAgronomy.DensitySeed`
  0.75/1/1.3, yield x0.9/1/1.06 in `FarmSim.CellKg`), soil test kit (`TakeSample`, N-P-K/pH/EC), salinity
  (Maas-Hoffman `ecT`), crop water need (`et`), market prices (`MarketManager.Price`), crop mastery stars,
  farm XP (`FarmLevel.AddXp`), bee hives (`HiveFarm`) and orchard trees incl. palms (`OrchardManager`).

## Real-life planting decisions (short notes)
- **Sowing window** matters most: Gulf/Egypt wheat is sown Nov-Dec; late sowing loses yield steeply; seed rate
  trials in Saudi Arabia and Egypt use ~100-200 kg/ha and higher rates only pay when sowing late or on poor seedbeds.
- **Seed rate** is a cost vs yield trade: more seed = more plants, diminishing yield, more water demand; low rate
  saves seed and water in dry land (FS25 Precision Farming uses the same idea: variable-rate seeding per soil type).
- **Rotation**: legumes (alfalfa/berseem) fix N, so cereals after legumes yield more; same family again builds
  soil-borne disease (nightshades, cucurbits, alliums).
- **Soil test first**: N-P-K, pH and salinity (EC) decide what can grow; salt-tolerant crops (barley, sorghum,
  cotton) for saline Najd land, sensitive crops (onion, potato) need low EC.
- **Intercropping / companions**: cereal + legume intercrops give land-equivalent ratios ~1.1-1.3; date palms
  are traditionally under-cropped with alfalfa/vegetables at 8-10 m palm spacing; some pairs compete
  (alliums stunt legumes, two nightshades share blight).
- **Water**: drip/pivot vs hand watering decides what is realistic; high-ET crops (tomato, cotton, rice) need a
  reliable source, rice needs canal flooding.
- **Pollination**: bee hives near orchards and flowering field crops (alfalfa, melons, cotton) raise fruit set;
  palm rows act as windbreaks against dust and hot winds.

## How games gamify it
- **Farming Simulator 25 Precision Farming**: soil sampling reveals hidden pH/N maps; variable seed rate; the
  payoff is a visible yield/cost report. -> soil test reveals per-field values and sharpens the plan.
- **Stardew Valley**: layout puzzles (sprinkler coverage), quality from fertilizer, **giant crops** (rare 3x3
  merge when conditions allow). -> surprise giant crop when a plan is perfect.
- **Grow a Garden (Roblox)**: random **mutations** under weather/conditions multiply value -> rare variant.
- **Hay Day / FarmVille**: mastery stars per crop, one-tap replant. -> planting skill unlocks auto-plan and
  "apply best plan".
- **Animal Crossing**: hybrids from neighbouring plants -> companion pairs matter by placement (intercrop).

## Design: PlantingPlanner (Assets/Scripts/FarmCore/PlantingPlanner.cs, data planting.json)
Per field, every crop available on the map gets a **0-100 score + 1-5 stars** from weighted factors:

| factor | source | 1.0 when |
|---|---|---|
| season | sowing window now / next season | in window |
| rotation | `FcData.Rotation(lastFamily, family)` | legume -> cereal (+20 %) |
| soil | soil test (pH range, EC vs `ecT`, N need vs legume fixing) | all in range; unknown = neutral 0.6 |
| water | irrigation covering the field, canal, crop `et`, flood crops | irrigated low-ET crop |
| market | (yield x today's price - seed cost) / best on the list | most profitable |

Weights are in `planting.json` (season 30, rotation 18, soil 18, water 16, market 18). Combos add points.
**Top 3 reasons** (largest +/- contributions) are shown in plain words, e.g. "In the sowing window",
"After a legume: +20 %", "Salty soil for this crop", "Best price per hectare", "Combo: bees from the hives".

### Patterns
- **Rows** (default, machine friendly, x1.0).
- **Grid** (square spacing for row crops: +3 % yield, hand work only applies it when planted by the planner).
- **Intercrop**: alternate strips with a companion crop (both are sown); companion pairs from data give a bonus
  (cereal+legume +8 %, onion+tomato +5 %, melon+sorghum +4 %) and conflicts a penalty (onion+alfalfa -8 %,
  tomato+potato -10 %). The planner proposes the best partner.

### Seed rate
For the chosen crop: Low / Normal / High compared as profit per ha = yield x price x densityYield -
seed cost x densitySeed - water penalty (High needs more water: penalised without irrigation). The best
one is suggested with its trade-off text ("High: +6 % yield, +30 % seed").

### Combos (data driven)
- **Legumes then wheat** (prev family legume, next grain): +6 pts, "Legumes then cereal".
- **Bees near orchards** (hives > 0 and orchard trees > 0, flowering crops): +5 pts, +4 % yield.
- **Palm windbreak** (palms in the orchard): +3 pts, +2 % yield for every field crop.

### Surprises
When a plan scores >= 85, is in season and the soil was tested, planting rolls (seeded RNG) for a
**giant crop** (6 %, +40 % yield on that field) or a **rare variant** (3 %, +25 % yield, collectible message,
`plantRareVariant` event). Never below the threshold, so the player learns that perfect plans pay.

### Mastery (planting skill)
Planting XP: +8 per field planted following a planner suggestion (+score/10 bonus), +4 per soil test,
+15 per surprise; also passed to the farm level as XP. Levels: 1 = score of the seeder crop on each field;
2 (30 XP) = **auto-planner** top-3 ranked suggestions with reasons; 3 (90 XP) = **Apply best plan**
(one click: sets seeder crop + seed rate and plants a worked field immediately with the owned seed).
Free play (`GameModes.EverythingUnlocked`) unlocks all.

### UI
Fields page, on a field row: the plan block lists the ranked suggestions (stars, score, reasons, pattern,
seed rate). Left / Right moves the action cursor: Irrigation planner / Plan 1 / Plan 2 / Plan 3 /
Apply best plan; Enter does it. Picking a plan sets the seeder crop and seed rate; "Apply" also sows.
All strings EN + AR (Loc/89p_planting.json).

## Sources
- Wheat sowing date / seed rate in Saudi Arabia: https://agjsr.agu.edu.bh/publications/paper/904 ,
  https://agjsr.agu.edu.bh/publications/paper/1274 , https://agris.fao.org/search/ar/records/6471fa3c2a40512c710f282c
- Date palm spacing and intercropping (FAO, Zaid & Botes): https://www.fao.org/4/Y4360E/y4360e0e.htm ,
  https://agriculture.institute/production-tech-fruit-crops/intercropping-date-palm-orchards
- FS25 Precision Farming (soil sampling, variable-rate seeding):
  https://farmingsimulator.wiki.gg/wiki/Precision_Farming/Farming_Simulator_25 ,
  https://www.farming-simulator.com/newsArticle.php?news_id=344
- Stardew Valley giant crops: https://stardewvalleywiki.com/Giant_Crop
- Existing in-repo data sources: DATA_SOURCES.md (FAO-56 crop ET, Maas-Hoffman salinity, rotation table).
