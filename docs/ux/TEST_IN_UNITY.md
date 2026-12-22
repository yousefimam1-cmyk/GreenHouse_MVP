# Test in Unity: UX branch `feat/ux-audit-2026-12`

None of this was run in the Unity editor. Outside Unity it compiles against the repo's fake engine and the headless
checks pass (see the bottom). Rendering, layout, real TextMeshPro, HDRP cameras, input devices and sound are untested.
About 30 minutes. Tick or write what you saw.

Open the project in Unity 6000.3.10f1, scene `Assets/Scenes/Blak_Pulse_Main`. Nothing needs wiring: the new systems
add themselves at start. New menu: **Mazraa > UX**.

## 0. Compiles
- [ ] Console has no red errors after import. If `ArabicWrapText.cs` complains about `GetPreferredValues` or
      `CutsceneDirector.cs` about `Camera.CopyFrom`, tell me the exact line (they are standard API, never compiled here against real Unity)
- [ ] Window > General > Test Runner > EditMode > Run All still passes

## 1. Cutscene data
- [ ] **Mazraa > UX > Validate cutscene data** prints "6 cutscenes, no problems"

## 2. Arrival cutscene (new farm)
- [ ] **Mazraa > UX > Reset cutscene + first-day flags**, then Play, Career, new story farm
- [ ] After loading: black bars, 4 shots, one caption each, then you get control. No story wall of text after it
- [ ] The camera never goes inside a greenhouse, a wall or the ground, and each shot shows what its caption says
      (well, greenhouse, the player). **The camera numbers are guesses**: note every bad shot. They are plain numbers in
      `Assets/Resources/Data/Cutscenes/10_base.json` (`from` / `to` / `look`, metres around the anchor)
- [ ] The HUD is hidden during the cutscene and comes back after
- [ ] Picture brightness matches gameplay (the cutscene camera copies the main camera but has no HDRP camera data of
      its own). Too dark or too bright = tell me
- [ ] Enter (or A on a pad) skips after half a second. P / Start opens the pause menu and the cutscene ends cleanly

## 3. Other cutscenes (play mode, main menu closed)
- [ ] **Mazraa > UX > Play cutscene > 2 First harvest**, 3 First vehicle (sit in the tractor first: the world must
      freeze and resume), 4 Day end, 5 Sandstorm, 6 Egypt teaser
- [ ] Settings > Game > **Cutscenes: Off** = none plays by itself (the menu items still work)
- [ ] Settings > Accessibility > **Reduce motion**: the camera stands still in every shot, shots cross-fade

## 4. Arabic
- [ ] Press L. Play cutscene 1 again: captions are joined Arabic, centred, and a two-line caption reads top to bottom
- [ ] Free play has no story. In a story farm with Cutscenes Off, the story card appears: in Arabic its paragraphs
      must read **top to bottom** (this was the upside-down bug). Resize the window: it re-wraps
- [ ] Mission reward lines show `+350` with the plus in front of the number, not `350+`
- [ ] Floating text over a harvested bed says `+72 كجم`; on the Egypt map a sale floats `جنيه`, not SAR

## 5. First-day checklist
- [ ] On a new story farm, after the intro and the Academy, a small "Your first day" card sits on the left (right in
      Arabic), under nothing and over nothing. If it covers the minimap, the help box or the prompt, screenshot it
- [ ] Start the well: the first line ticks green with a small pop. Tutorials Off in settings hides the card
- [ ] After the five steps it says "First day done" and goes away

## 6. Day summary
- [ ] **Mazraa > UX > Show the day summary now**: a card drops in at the top centre with the net counting up, rows,
      today's weather and the next job. You can still walk and drive. It closes after about 12 s or with Backspace
- [ ] It does not cover the clock block at 1920x1080 and at 2560x1440, and at UI scale 150 %
- [ ] Settings > Game > Day summary: Off = no card

## 7. Feedback
- [ ] Open the pause menu and start a new game from it: the "New game started" line is visible (it used to stay invisible while paused)
- [ ] Reduce motion On: opening any menu only fades (no grow), a harvested bed does not punch, float text does not rise

## 8. Credits
- [ ] Main menu > Credits has "Original greenhouse prototype: Omar Latif" (Arabic line in Arabic). Confirm the wording with Omar

## 9. New look and bigger text (applied in code: please really look)
- [ ] Panels are warm dark brown (not blue-grey) with sand-coloured text; the big menu panel has a faint reddish band on
      its top edge. If panels are still charcoal, the kit sprites did not reimport: right-click `Assets/Resources/UI/Kit` > Reimport
- [ ] Text is bigger everywhere (body 22, HUD labels 20). Walk through: HUD clock block, mission card, help box, pause
      menu, every Settings page, shop, farm menu tabs, map. **Screenshot any text that is cut off or runs out of its box**:
      sizes were raised without seeing the layout. Quick escape: `UiTheme` type scale line in `Assets/Scripts/UI/UiKit.cs`
- [ ] Dim text (hints, footers) is still readable on the brown panels
- [ ] Cutscene captions sit on the lower black bar, the skip hint on the top bar; a two-line Arabic caption fits the bar
- [ ] Start a farm on the Nile Delta map: alerts and prompts say EGP / جنيه (sale, refuel, repair, fines), never SAR
- [ ] Compare with `docs/ux/index.html` in a browser. Not built in game yet: the card-based shop and storage, the toast stack

## 10. Round 2: shop, storage, alerts, Arabic wrapping everywhere
Shop (walk to a Farm Shop stall, E):
- [ ] A wide sheet on a dusk-coloured backdrop: six cards (3 x 2) with a sunset art window and a dark icon, a detail
      column on the right (left in Arabic), a buy bar, a key line at the bottom. Nothing overlaps or is cut off.
      **Layout is fixed pixels at 1560 x 880 and was never seen**: screenshot it at 1920x1080 and at UI scale 150 %
- [ ] Number keys 1-6 and clicks only choose a card. Up / Down walk the cards, Left / Right (LB / RB) change page
- [ ] Chicken (300): Enter buys at once. Cow (6,000): one press does nothing, holding Enter about half a second fills
      the thin bar and buys ONE; keep holding: no second cow
- [ ] Mouse: clicking the buy bar on a cow says "Click again to confirm", the second click buys
- [ ] After buying an animal, feed or seeds: "[Backspace] Undo (5 s)" counts down under the bar; Backspace (Y on a pad)
      takes it back and the money returns. After 5 s, or after closing the shop, it is gone. Upgrades show no undo
- [ ] The detail column for an animal says what it earns a minute and when it pays for itself
- [ ] Arabic (L): the sheet mirrors, first card on the right

Storage (I):
- [ ] The Inventory page shows up to 8 cards of stored goods (most valuable first, amount, "Worth today") above the
      text list. With nothing stored there are no cards. Cards do not overlap the tab bar or the text

Alerts:
- [ ] Harvest a bed that completes a mission: "Harvested...", "Mission complete" and the reward show together as up to
      three lines, each leaving after its own time. The dark plate covers every line

Arabic wrapping:
- [ ] In Arabic open: mission text on the HUD, H help, the farm menu Help tab, the tutorial card, a chapter card, the
      pause menu credits, a learn / quiz card. **Every paragraph must read from its top line down.** If one reads
      bottom-up, tell me which screen
- [ ] Coloured or resized words inside a wrapped Arabic line keep their colour and size
- [ ] No Arabic line ends in a full stop

## What was checked without Unity
- `bash Tests/Headless/run.sh`: the whole game compiled with mono against the fake engine; all suites incl. `UxTests`
- `python3 Tests/static_tests.py .` (37 checks, incl. no full stops in Arabic and the wrap-guard rule): metas and GUIDs, class / file names, translations, no editor API in runtime code, static-event unsubscription
- Quick loop for this work only: `cd Tests/Headless && MAZRAA_BUILD_ONLY=1 bash run.sh && MAZRAA_ONLY=Ux MAZRAA_UX_WORLD=1 mono tests.exe ../../Assets/Resources`
