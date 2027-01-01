# Clean interface (fix/clean-ui): what is left
- Not looked at in a real build: driving HUD, day summary, phone layout (`-mazraa-touch`). Headless tests and drawings only.
- The multiplayer card height (+40 px) came after the last robot run.
- Power/water, Learn, Collection book and the big map are still the older pop-ups, not in the tab frame, and not in the word-count test.
- Finances: an undone purchase counts as income and expense (total is right).
- Robot step load_game compares brightness although the camera looks elsewhere after loading; it failed before this branch too.
- FrontEnd "Loaded farm ... money from slot 2" fails when the section runs alone, also on test/combined; it passes in the full suite.
