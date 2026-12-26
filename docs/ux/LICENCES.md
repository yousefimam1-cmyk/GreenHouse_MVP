# Licence review: third-party and unrecorded files

Made from the repo only (22 Dec 2026; section C settled 26 Dec 2026, see C3). Every file is listed one per line in
`docs/ux/LICENCES_FILES.csv` (1,545 files: path, pack, source, licence, size, whether a build scene references it
directly). This page is the summary and what to do. I am not a lawyer; "rule" below is the plain reading of each licence.
Publisher names marked "confirm" come from my memory of the Asset Store, not from a file in the repo: check them on
your Asset Store "My Assets" page.

Clean packs (CC0 / OFL, credited in `Assets/ThirdParty/CREDITS.md` and `PLACEHOLDERS.md`) are not repeated here:
Kenney, Quaternius, CDmir, Poly Haven, Realtime Rancher's cow, Tajawal.

## A. Asset Store packs in a public repository (the real problem)

Rule (Unity Asset Store EULA): you may ship these inside a built game; you may not redistribute the asset files
themselves. A public GitHub repo redistributes them. The built game is fine; the repo is the problem.
Fix that needs no replacement: make the repo private (history keeps the files, so private is the only full fix).

| Folder | Pack | Source | Files | Used by the build scenes | Free replacement |
|---|---|---|---:|---|---|
| `Assets/FarmCrops` | Farm Crops (growth-stage meshes, materials, demo scenes) | Unity Asset Store, publisher not recorded in the repo | 601 | yes (35 direct references) | Kenney Nature Kit crops (CC0, already in `Assets/ThirdParty/Kenney`) or the procedural stage meshes the game already builds (`Graphics/CropVisuals.cs`) |
| `Assets/Resources/Models/FarmCrops` | 40 copies of Farm Crops stage meshes | same pack (copied, see `Assets/ThirdParty/CREDITS.md`) | 40 | yes (loaded by name) | same as above |
| `Assets/Fantasy Skybox FREE` | Fantasy Skybox FREE 1.6.5 | Unity Asset Store (Render Knight: confirm) | 122 | no direct reference | Poly Haven HDRI skies (CC0; one is already in `Assets/ThirdParty/PolyHavenSky`). HDRP's physical sky is what the game uses now |
| `Assets/Old Water Well` | Old Water Well | Unity Asset Store, publisher not recorded | 13 | yes (2) | No CC0 well I can vouch for. Build one from primitives with `Build.Part` (as the yard props are), or model one; search Poly Haven models first |
| `Assets/ModularFirstPersonController` | Modular First Person Controller | Unity Asset Store (JeCase: confirm) | 39 | 1 reference | Not needed: the player runs on Unity Starter Assets + the game's own `Input/MoveFeel.cs`. Remove the one scene reference in the editor first |
| `Assets/TerrainDemoScene_URP` | Unity terrain demo scene (URP) | Unity Technologies, Asset Store | 576 | no direct reference (the repo's own report says it is unused, 3.7 GB with LFS) | Not needed: the open world builds its own terrain (`World/OpenWorld.cs`) with Poly Haven textures |

## B. Unity's own packages (allowed in a Unity project, keep the licence text)

| Folder | What | Rule | Action |
|---|---|---|---|
| `Assets/StarterAssets` | Starter Assets - First Person (78 files, used) | Unity Companion Licence: use and share only as part of a Unity project | Fine. Keep |
| `Assets/TextMesh Pro` | TMP essentials (42 files, used) | Unity Companion Licence | Fine. Keep |
| `Assets/TutorialInfo`, `Assets/Readme.asset` | Unity template readme | Unity Companion Licence | Unused: can go later |
| `Assets/Plugins/Demigiant` | DOTween free (19 files, used in 4 scripts) | DOTween licence: free in commercial games; check its text on redistribution of the DLLs in a public repo | Fine in the game. The new `UiTween` could replace the 4 uses if you want zero third-party code |

## C. Files that had no licence or source: settled 26 Dec 2026
| What it was | Now |
|---|---|
| `Assets/Models`: GreenHouse.fbx, ControlStation.fbx | **replaced** by our own models `Resources/Models/Mazraa/Greenhouse` (`Tools/blender/build_greenhouse.py`); `World/GreenhouseHouse.cs` puts them round the beds, with box colliders |
| `Assets/Models/Crops.fbx`, 5 loose materials; `Assets/Materials` (16); `Assets/Textures` (4) | **removed**: only on the scene's old soil strips and the old house, which the game switched off or no longer has |
| The mixed plants on the scene's beds | **replaced**: each bed grows its own crop, own models `Resources/Models/Mazraa/BedCrops` (`Tools/blender/build_bedcrops.py`); tomato is ours too |
| `Assets/FenceLayout` (tool, example, fence pieces) and the scene's 4 fence runs | **removed**: the game switched them off at the start and builds its own fences |
| `Assets/Sounds` (3 mp3) | **removed**: not used since 24 Dec (own sounds in `Resources/Sounds`) |
| `Assets/Prefabs`, `Assets/_Recovery`, `Scenes/Playground.unity`, the scene's old baked light files, `WebGLOutline.cs` | **removed**: nothing used them |
| `Assets/New Terrain.asset` (the farm's ground) and its 4 Terrain demo layers | **replaced** 26 Dec by `Assets/Settings/Ground/FarmGround.asset`: flat like the farm core always was, with layers of our own ground pictures. The old hills at its edge were already flattened by the game |
| `Scripts/Data/Configuration.asset`, `Scripts/Data/Modules` (8 files) | **removed** 26 Dec: the same numbers are the defaults in `ConfigurationData.cs`, the modules are made in code; saves unchanged |
| Newscrash font, 4 pictures in `Assets/Artwork` | replaced 25 Dec: Tajawal / own drawings |

## C3. From the original prototype, still in the game (needed)
- The greenhouse game code: `GreenhouseManager`, `Cropbed`, `ControllStation`, `Interactable`, `GreenHouseHelper`, `UIManager`, `GameManager`, `WellController`, `InteractionController` (since extended by us)
- The scene `Blak_Pulse_Main.unity` itself (places of the beds, stations, well)

Purchase or download should be on record: Farm Crops, Old Water Well, `CircleReticle.png` (Modular First Person Controller), 2 small UI
files of the Terrain demo. `Assets/TextMesh Pro/Sprites/EmojiOne.png` is TMP's sample sprite sheet: drop it from TMP Settings when convenient.
The raw files of section A may not be passed on (Asset Store EULA). Deleted files stay in the git history: a private repository keeps them in.

## D. What to do, in order
1. Decide: private repo, or strip section A from a public one. Private is one click and solves A completely
2. DONE (26 Dec): prototype models, materials, textures, fences and sounds replaced or removed (section C)
3. DONE (24 and 26 Dec): old music and sounds out of the scene and out of the project
4. DONE (25 Dec): Newscrash replaced and removed, the 4 button pictures redrawn
5. Later, in the editor: remove the scene references to `ModularFirstPersonController`, `Old Water Well`, then delete section A folders that the build no longer needs (the Store package also shrinks by hundreds of MB)
