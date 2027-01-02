# Plan (one invented optician shop, sample data only)

Unity 6000.3.10f1, URP 17.3.0, new Input System, everything built by script: no hand-made scene, no binary made by an editor here.
Entry: `Assets/Editor/RoomBuild.cs`, static `RoomBuild.Windows()` and `RoomBuild.Linux()` -> makes URP assets, materials, scene `Assets/Room.unity`, bakes light and NavMesh, builds to `build/<target>/UnityRoom`.

Units metres, y up. Inner room x -5..5, z 0..8, height 3.2. Door gap (1.6 wide) in the front wall z=0 at x=0, street strip outside z -4..0 with an invisible border. Customers come from (±4, 0, -3).

| Owner | Files | Gives |
|---|---|---|
| ROOM | Assets/Editor/**, Assets/Art/**, Packages, ProjectSettings, .github/workflows/** | scene objects below, each solid thing with a collider and NavMesh blocking |
| PLAY | Assets/Scripts/**, Assets/People/**, Tests/** | `Game`, `Player`, `Customer`, `Glasses`, `Robot` |

Contract, in namespace UnityRoom (Assets/Scripts/ShelfSlot.cs, Spot.cs, MirrorPlane.cs, already written): ROOM adds these components and fills them, PLAY reads them. `Glasses.Build(int design)` returns a finished frame GameObject (origin = nose bridge, looks to +z, arms to -z).
ROOM puts an empty `Game` component object in the scene; `Game` creates player, people and UI at run time.
Quality bar: nobody and nothing goes through walls or furniture; 100 fps at 1440p on an RTX 3060; no shop, brand or person names anywhere.

## Split (each file has ONE owner; others only call it)

All runtime classes are in namespace UnityRoom. Commit only your own files: `git add <files> && git commit -m "... [skip ci]" -- <files>` (retry when the index is locked).

| Job | Files | Must offer |
|---|---|---|
| ROOM | Assets/Editor/RoomBuild*.cs, Packages, ProjectSettings | scene, light, bake, builds; calls the kits below |
| FURNITURE | Assets/Editor/FurnitureKit.cs | static `GameObject Shelf(w,h,d,boards)`, `Table()`, `Counter()`, `Chair()`, `Sofa()`, `MirrorStand()`, `StockBox()`, `Plant()`, `SpotLamp()`; bevelled meshes, children on material slots named oak, offwhite, green, brass, glass, fabric, dark, emit; BoxColliders; shelves carry ShelfSlots |
| TEXTURES | Assets/Art/Textures/**, Assets/Art/tools/textures.py | seamless PNG `<name>_c/_n/_m` (colour, normal, mask: R metal, G AO, A smoothness) for oak, tile, plaster, fabric, brass, cloth, skin, asphalt, paving |
| SHADERS | Assets/Art/Shaders/** | URP HLSL: `UnityRoom/Lens`, `UnityRoom/Cloth`, `UnityRoom/Skin`, `UnityRoom/Mirror` |
| STREET | Assets/Editor/StreetKit.cs | static `GameObject Build()` : invented street strip z -4..0 plus far fronts, night/day look through the window, closed by invisible borders |
| CI | .github/workflows/room.yml, Tests/ci/** | builds, robot run, artifacts |
| PLAY | Assets/Scripts/Player.cs, Customer.cs, Locomotion.cs, Game.cs | walking, place, try-on, customers; calls the ones below |
| FRAMES | Assets/Scripts/Glasses.cs | `static int Count`, `static GameObject Build(int design)`, LOD |
| BODY | Assets/People/**, Assets/Scripts/Body.cs | `static Body Create(Kind kind,int seed)`, `Transform Bone(string)`, face anchor for glasses, blink |
| MIRROR | Assets/Scripts/Mirror.cs | planar mirror on every MirrorPlane |
| STAFF | Assets/Scripts/Staff.cs | `static Staff Create(Spot tillStaff)`; greets, serves the till, tidies; uses Locomotion + Body |
| HUD | Assets/Scripts/Hud.cs, Menu.cs, Strings.cs | `Hud.Goal(text,0..1)`, `Hud.Coins(int)`, `Hud.Hint(text)`, `Hud.Toast(text)`; Esc menu, quality, mouse speed, English/Arabic |
| ECONOMY | Assets/Scripts/Economy.cs, Save.cs | sample coins, levels, goals, unlocks (`event`s), JSON save in persistentDataPath |
| SOUND | Assets/Scripts/Sound.cs | `Sound.Play(Sound.Id id, Vector3 at)`: step, pick, place, coin, chime, try, click; room hum; all made by code |
| ROBOT | Assets/Scripts/Robot.cs | `-robot -out dir` checks, pictures, results.json |
| REVIEW | Tests/REVIEW.md | reads all: Unity 6000.3/URP 17 API names, file contracts, no real data |
