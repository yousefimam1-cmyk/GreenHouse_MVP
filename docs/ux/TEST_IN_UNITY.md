# Test in Unity: branch `feat/ux-audit-2026-12`

About 30 minutes, top to bottom. No coding, nothing to wire. This branch has only run against a stand-in for Unity, so
**how it looks was never seen**. For anything odd: take a screenshot, write the step number, go on.
Stop only if step 1 fails.

## A. Open it (5 min)
1. Open the project in Unity **6000.3.10f1**, wait for the import, open the scene `Assets/Scenes/Blak_Pulse_Main`.
   Look at the **Console** tab: no red lines. Red lines = copy the first one, send it, stop here.
2. Top menu **Mazraa > UX > Validate cutscene data**: the Console says "6 cutscenes, no problems".

## B. Your old farm still loads (3 min)
3. Press Play, **Load game**, pick an old farm. Same money, day, animals and fields as before.
4. On a farm older than 3 days, no "Your first day" card and no "first harvest" film. Do not save. Stop Play.

## C. New farm (8 min)
5. Press Play. New career on the Najd map, start **Farm manager** (25,000 in the bank, needed for step 11).
6. A short film plays: black bars, 4 shots, one caption each. The camera is never inside a wall or the ground, the
   picture is as bright as the game, and "[Enter] Skip" is fully on screen in the top bar.
7. After it you can walk, the HUD is back, and a small "Your first day" card sits at the side, covering nothing.
8. Start the well: the first line of the card ticks green.
9. Get in the tractor: a second film plays, the world freezes, then goes on. Open the pause menu (P) and close it: the game still runs.
10. Harvest one ripe bed: the messages stack (up to three lines) and leave one by one.

## D. Shop (6 min)
11. Go to a Farm Shop stall, press E. Six cards, a detail column, a buy bar. Nothing overlaps or is cut off. Screenshot it.
12. Number keys only choose a card, they do not buy. Chicken: Enter buys at once.
13. Cow: a quick Enter does nothing, holding Enter for half a second buys exactly one. With the mouse: click, then click again.
14. Press **Backspace** within 5 seconds: the cow is gone from the list **and from the pen**, and the money is back to what it was.
    No Undo line? Then that purchase finished a mission, a farm level or an achievement, so it stays bought: buy another cow and undo that one.
15. Press I: stored goods show as cards above the text. Screenshot it.

## E. Arabic (5 min)
16. Press L. Open the shop, H (help), the pause menu and the farm menu. **Every paragraph reads from its top line down**,
    letters are joined, and the first shop card is on the right.
17. **Mazraa > UX > Play cutscene > 1 Arrival**: captions are in Arabic and stay inside the lower bar.

## F. Looks (3 min)
18. Panels are warm brown with sand-coloured text. If they are grey: right-click `Assets/Resources/UI/Kit` > Reimport.
19. Text is bigger than before. Open every Settings page and every farm menu tab: screenshot any text that is cut off.
20. **Mazraa > UX > Show the day summary now**: a card drops in at the top, covers nothing important, and closes by
    itself (about 12 s) or with Backspace.

## If you have more time
- Films 3 to 6 in the same menu; Settings > Accessibility > Reduce motion (films stand still, menus only fade)
- UI scale 150 % and a 2560x1440 window: shop, day card, first-day card
- A farm on the Nile Delta map: prices say EGP / جنيه, never SAR
- Window > General > Test Runner > EditMode > Run All
- Main menu > Credits: confirm the Omar Latif line with Omar
- Plug in a gamepad: A buys (hold for a cow), Y undoes, LB / RB change page

## For the developer
- Bad camera shot: numbers in `Assets/Resources/Data/Cutscenes/10_base.json`. Text too big: type scale line in `Assets/Scripts/UI/UiKit.cs`
- Checked without Unity: `bash Tests/Headless/run.sh` and `python3 Tests/static_tests.py .`
