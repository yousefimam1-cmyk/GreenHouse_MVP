# Mazraa UI and cutscene direction: "Dar" (دار)

Mockup: `docs/ux/index.html` (open in a browser), screenshots in `docs/ux/shots/`. The mockup is HTML, not the game:
it shows the target look. Backdrops are the repo's own key art.

## 1. Identity

The current UI is a clean cold-charcoal kit with an amber accent. It is readable, and it could be any simulator.
"Dar" keeps the structure and warms it into a place: the inside of a farm house at the edge of the fields.

- **Clay, not charcoal.** Surfaces are dark warm umber (mud brick in shade), never blue-grey
- **Sand text**, slightly warm white, with two quieter steps
- **One accent: saffron.** Focus, selection, the thing to do next, money. Nothing else is saturated
- **Palm green means good**, terracotta means bad. Never colour alone: a sign, an arrow or a word goes with it
- **One ornament: the eight-point star** already in the brand kit (girih). One star on the top edge of a main panel,
  on the reading side. No patterned borders, no wood, no paper, no cartoon bevels: that is the mobile-farm look to avoid
- **Numbers are big, words are few.** A farmer checks the HUD in a glance from a tractor seat
- **Arabic first, not Arabic flipped.** Every layout is drawn RTL and LTR. Latin key names stay Latin

## 2. Tokens (current → proposed)

`UiTheme` in `Assets/Scripts/UI/UiKit.cs` holds the tokens. **Applied in this branch** (second pass): the colours below,
the larger type scale, and the 9-slice kit sprites regenerated warm by `Branding/make_ui_kit.py` (the main panel has a
faint sunset band along its top edge). How it looks in the real game: unverified, see TEST_IN_UNITY.md step 9.

| Token | Now | Dar |
|---|---|---|
| `Scrim` | `#050608` | `#1A130D` |
| `Glass` (HUD panels, 90 %) | `#14161A` | `#231A12` at 93 % |
| `GlassStrong` (menus) | `#0D0F12` | `#231A12` at 96 % |
| `Row` / `RowHover` | white 5 % / 10 % | sand 6 % / 12 % (`#E9D8B4`) |
| `Stroke` | white 12 % | sand 14 % |
| `Accent` / `AccentHi` | `#F2A93B` / `#FFC86E` | unchanged (saffron) |
| `Text` / `TextDim` / `TextMuted` | `#F5F2EB` 100 / 68 / 45 % | `#F6EDDC`, `#D8C6A2`, `#A6957A` (solid colours: better contrast than alpha) |
| `Good` / `Warn` / `Bad` / `Info` | `#7CCB6B` `#F2C14E` `#EF6A5A` `#7FB8E6` | `#7CCB6B` `#F2C14E` `#E8684A` `#7FB8E6` |
| Type scale | 15 / 17 / 20 / 24 / 30 / 44 / 96 | **17 / 20 / 22 / 26 / 32** / 44 / 96: body 22, HUD labels 20, nothing under 17 at 1080p |
| Radius | sprite | 6 rows, 12 panels |
| Spacing | 4 px grid, margin 28 | unchanged |
| Motion | 0.18 s ease-out | 0.18 s panels, 0.28 s pops, 0.9 s count-up, all off or shortened with Reduce motion (`UiTween`) |

Contrast (computed, WCAG 2 formula): sand-100 on clay-800 = 14.7:1, sand-300 = 10.2:1, sand-500 = 5.9:1 (5.3:1 on
clay-700 cards), saffron = 8.6:1, palm = 8.6:1, terracotta = 5.3:1, clay-900 on saffron = 9.2:1. All pass AA (4.5:1) for body text.

Font: Tajawal for both scripts (already licensed, OFL). Add **Regular and Medium** next to Bold: body in Medium,
numbers and titles in Bold. Today everything is Bold.

### Currency
Money is shown as a **coin and a number**. The currency name is a property of the map (`regions.json`: SAR, EGP, JOD...),
never of the game or the brand. In code every sentence written with "SAR" / "ريال" now shows the current map's currency
(`Loc.MapCurrency`), so the Egypt map reads EGP / جنيه everywhere. The mockup shows no currency code at all.

### Sunset inside the sheets
Full-screen sheets (shop, storage, board) sit on a warm plum-to-amber scrim instead of a black one, the header carries a
saffron → terracotta → plum rule, and item cards have an art window (dusk sky, field strip, the item's silhouette).
In game the art window should be a rendered thumbnail of the real model; the kit icons are the placeholder.

## 3. HUD (shots `s1.png`, `s2.png`)

Same Farming-Simulator skeleton the code already builds (`GameHUD`), so players of the genre feel at home.

| Zone (LTR; mirrored in Arabic) | Content | Rule |
|---|---|---|
| Top right | Clock block: time (44), day · season · weather, temperature, money with the last change fading next to it | Money pops (`UiTween.Pop`) and counts when it changes |
| Under it | Mission card: "Mission 4 of 25", title, one line, progress bar, reward | One line of description. The long text lives on the board |
| Top left | One contextual prompt: key cap + verb + object + the number that matters ("72 kg ready") | Only while something can be used |
| Left middle | "Your first day" checklist (first story days only) | Built: `FirstDayGuide` |
| Bottom left | Minimap, 250 px, objective pin in saffron, label 16 px | |
| Bottom right | Vehicle cluster only in a vehicle: speed dial, fuel, condition, implement state | |
| Bottom centre | Toast stack: newest at the bottom, up to 3, older ones shrink and fade | Replaces the single alert line (AUDIT finding 4) |
| World | Objective marker: saffron diamond, name, distance | |

Safe area 28 px. Nothing in the centre third of the screen except the crosshair and cutscene captions.

## 4. Menus (shot `s7.png`)

Main menu: key art full screen, a dark gradient on the reading side only, logo, one column of seven rows, the
selected row is a solid saffron bar with dark text. "Continue" carries the farm name and day. Version bottom corner.
Pause menu: same column over a blurred, darkened game frame.

## 5. Feedback and juice (rules)

| Moment | Feedback |
|---|---|
| Harvest | Float "+72 kg" in palm green (now in the player's language), bed punch 6 %, toast with crop icon, a soft pluck sound, 12 leaf particles |
| Sale | Coins sound stack (pitch rises with the amount), money counts up, "+1,200" floats in saffron (now in the map's currency) |
| Mission done | Mission card flips to green for 1.2 s, toast, short sting, next mission slides in |
| Cannot afford / blocked | Row shakes 6 px once (not with Reduce motion), terracotta line says what is missing ("need 2,520 more") |
| New day | Day summary card (built), rooster or dawn-prayer-free ambient cue (no religious audio) |
| First time events | Cutscene (built, six of them) |

Built in this branch: `UiTween` (fade, pop, count, slide), `UiEase`, reduce-motion handling, day summary, floats fixed.
Not built: sounds, particles, toast queue.

## 6. Shop (shot `s3.png`)

Problems today: a numbered text list, one key buys instantly, no icon, no "what does this do".

- Left rail: categories with icons (Seeds, Feed, Animals, Tools, Upgrades). Q / E or LB / RB
- Middle: cards, 3 per row: icon, name, one benefit line, price, "own 4 / 12". Not affordable = dimmed and says how much is missing
- Right: detail of the selected card in farmer's words: what it gives, **what it earns per minute, how long until it pays for itself**, what it eats, space left
- Buy: Enter buys under 1,000; **hold Enter 0.6 s** for 1,000 and above (the bar fills). "Undo" for 5 s after buying
- Footer: always the four actions with key caps, swapped for controller glyphs

## 7. Storage / inventory (shot `s4.png`)

One tile per good: icon, amount, unit, today's price and trend arrow. Capacity bar on top with the truck size next to
it, total "worth today". Enter puts the selected good on the truck list; X sorts by value; M jumps to market prices.

## 8. Mission board (shot `s5.png`, Arabic)

Three columns: **Story** (chain progress dots, current mission card, the next two greyed), **Buyer contracts**
(amount, progress, deadline tag that turns terracotta on the last day, bonus), **Today's jobs** (small repeatables).
Enter tracks a card on the map. This is where long descriptions live, wrapped correctly in Arabic (`ArabicWrapText`).

## 9. Day-end summary (shot `s6.png`)

Built as `DaySummary` (text card, top centre, 12 s, never pauses). Target look adds: net in 76 px green or terracotta,
3-day spark bars, two columns of rows, "Today" weather and "Next job" on the bottom line.

## 10. Cutscenes

System (built): `Assets/Scripts/Cutscenes`, data in `Assets/Resources/Data/Cutscenes/10_base.json`. A shot = anchor,
camera from → to (metres around the anchor), look point, field of view, seconds, one caption in English and Arabic.
Letterbox 14 %, caption 34 px centred **on the lower bar** (never over the picture), skip hint on the top bar, fade between shots, Enter / A skips after 0.6 s, the pause
menu always wins, each plays once per farm, none in co-op. Reduce motion: the camera stands still on each shot's last
frame and shots cross-fade. A shot is stretched when its caption needs longer to read (1.2 s + 0.35 s a word).
**Camera numbers below are first guesses from code, not from the scene: they must be tuned in the editor.**

### 10.1 Arrival at the farm (`arrival`, new story farm, 4 shots, ~20 s, shot `s8.png`)
| # | Camera | Caption EN | Caption AR |
|---|---|---|---|
| 1 | High and wide, drifting down toward the greenhouses at first light | Your grandfather's farm is yours now | مزرعة جدك بقت بتاعتك |
| 2 | Low push-in on the old well | The old well still has water - start there | البير القديم لسه فيه مية - ابدأ منه |
| 3 | Slow slide past the greenhouse door | Bring the greenhouses back to life | رجّع الصوب للحياة |
| 4 | Settles behind the player's shoulder, looking where they face | Follow the orange marker for your next job | امشي ورا العلامة البرتقالي لشغلتك الجاية |
Then control. The old three-paragraph story card no longer shows after this cutscene (DLC maps keep their chapter card).
Later: a truck door sound over black before shot 1, and grandfather's hat on the well as a prop.

### 10.2 First harvest (`first_harvest`, 2 shots, ~9 s)
1. Slow arc at chest height around the player and the bed: "Your first harvest - it goes to the farm storage" / "أول حصاد ليك - راح على مخزن المزرعة"
2. Cut to the truck by the loading bay, small push-in: "Load the truck and sell it at the market" / "حمّل العربية وبيعه في السوق"

### 10.3 Day end (`day_end`, first night only, 1 shot, ~6 s)
Wide, slow rise over the farm as the light changes: "A new day on the farm - prices and weather change every morning" /
"يوم جديد في المزرعة - الأسعار والجو بيتغيروا كل صبح". The day summary card opens right after. From the second night on,
only the card shows.

### 10.4 First vehicle (`first_vehicle`, world paused, 2 shots, ~9 s)
1. Hero pass: low, across the front of the machine from one side to the other: "Machines do in minutes what hands do in days" / "المكنة تخلّص في دقايق شغل أيام"
2. Cut to high behind it, pulling back to show the field ahead: "Watch the fuel and park on the green pad to refill" / "خلّي بالك من الوقود واركن على المربع الأخضر تموّن"

### 10.5 Sandstorm (`sandstorm`, when a haboob event starts, 2 shots, ~9 s)
1. Wide from the farm toward the horizon as the dust wall comes: "A dust storm is rolling in" / "عاصفة تراب جاية علينا"
2. Close on the player, cloth pulled up (animation later): "Get under a roof and park the machines until it passes" / "استخبى تحت سقف واركن المكن لحد ما تعدّي"
The world keeps running, so the fog and particles from `EventDirector` are live in the shot.

### 10.6 Next-map teaser (`egypt_teaser`, after the last base mission, base map only, 2 shots, ~12 s, shot `s9.png`)
1. Rising pull-back over the finished farm at golden hour: "This farm is in good hands now" / "المزرعة دي بقت في إيد أمينة"
2. The camera keeps rising and turns west, zooming on the horizon: "Far to the west a green delta is waiting - new land, new crops" / "بعيد ناحية الغرب فيه دلتا خضرا مستنياك - أرض جديدة ومحاصيل جديدة"
Then (not built): cut to the delta key art for 3 s and a "Coming to the map screen" card. No country name in the caption.

## 11. What I looked at and changed in the mockup

Looked at every screenshot. Changed after the first pass: signed numbers in Arabic showed as `350+` (fixed in the mockup
and found to be a real shaper bug in the game, fixed too); the shop had a dead empty area (added "In your pen now" with
feed / water / clean bars, so the buy decision has context); the hold-to-buy fill covered the label (now a thin bar under
it); the mission card touched the clock block (gap 12 px).
Second pass (coordinator review): all body text 20 px or more; shop and storage rebuilt around large art cards (6 animals,
8 storage tiles, a truck strip) so no half-empty panels; sunset scrim and header rule inside the sheets; coin instead of
a currency code; captions moved onto the letterbox bar so they never cover the picture.
