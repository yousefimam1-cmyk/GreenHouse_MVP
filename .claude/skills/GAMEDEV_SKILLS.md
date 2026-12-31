# Game guides for Mazraa

Source: github.com/gamedev-skills/awesome-gamedev-agent-skills, commit 2edd54a, Apache-2.0 (GAMEDEV_LICENSE, GAMEDEV_NOTICE). Changed here: a project note on top of each SKILL.md, helper scripts removed. All 82 were looked through; only these fit.

- `unity-csharp-scripting`: Unity 6000.3.10f1, HDRP 17.3. No Unity on the build server: check with `Tests/Headless` (`MAZRAA_BUILD_ONLY=1 bash run.sh`) and `python3 Tests/static_tests.py .`. No `out var` in robot coroutines, no Unity message name with extra parameters.
- `unity-physics`: Use for walk-through objects, riders, vehicles and tunnelling. Player and riders are CharacterControllers, vehicles have rigid bodies. Prove changes with the robot scenarios `ride_play`, `unstuck` and the solid scan.
- `unity-input-system`: Keyboard, gamepad and touch all exist (`TouchControls`, `TouchUi`). A new key also needs a touch button and a hint row.
- `unity-build-size`: Main target is the APK (about 268 MB on 27 Dec 2026). The owner said the size is fine, so only cut what costs no quality. First look at voices, 2K normal maps and `Assets/Resources` files nothing loads. Read the build log of `android.yml` by hand.
- `unity-build-pipeline`: Builds run on GitHub: `windows.yml` on test/combined, `android.yml` on feat/mobile-apk. Android is IL2CPP with an automatic target API and no own keystore yet: both must be set before Google Play. Exit code 134 in the first minutes was a random Unity crash: rerun once.
- `performance-optimization`: Measure on the real PC with F10 or `-mazraa-perf-report` (read-only save). Budget: script time 5 ms standing on the farm, Ultra at 60 FPS on an RTX 3060 laptop. Phone speed on a real device is still unmeasured.
- `audio-design`: Audio is code-driven (`MazraaAudio`, `MusicDirector`), with no AudioMixer. Speech must stay clear: duck music and ambience under voices, never by overwriting the volume the player chose. Clips are Ogg in `Assets/Resources/Voices`.
- `itch-publish`: Planned free release. The owner creates the itch.io page and says when to publish: never push a build without his clear yes. Never print or commit a butler key. Page texts: PAGE_EN and PAGE_AR in the release folder.

Not added: Godot, Unreal, web, Roblox and other engines (wrong engine); 2D tilemaps, sprites, platformer, card, tower defence and other genres (wrong game); save, dialogue, AI, camera, level and visual guides (the game already has its own tested systems); steam-publish (take it when a Steam release is decided; it covers the AI content form).
