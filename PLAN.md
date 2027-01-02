# Plan (one invented optician shop, sample data only)

Unity 6000.3.10f1, URP 17.3.0, new Input System, everything built by script: no hand-made scene, no binary made by an editor here.
Entry: `Assets/Editor/RoomBuild.cs`, static `RoomBuild.Windows()` and `RoomBuild.Linux()` -> makes URP assets, materials, scene `Assets/Room.unity`, bakes light and NavMesh, builds to `build/<target>/UnityRoom`.

Units metres, y up. Inner room x -5..5, z 0..8, height 3.2. Door gap (1.6 wide) in the front wall z=0 at x=0, street strip outside z -4..0 with an invisible border. Customers come from (±4, 0, -3).

| Owner | Files | Gives |
|---|---|---|
| ROOM | Assets/Editor/**, Assets/Art/**, Packages, ProjectSettings, .github/workflows/** | scene objects below, each solid thing with a collider and NavMesh blocking |
| PLAY | Assets/Scripts/**, Assets/People/**, Tests/** | `Game`, `Player`, `Customer`, `Glasses`, `Robot` |

Contract, in namespace UnityRoom (Assets/Scripts/Contract.cs, already written): ROOM adds these components and fills them, PLAY reads them. `Glasses.Build(int design)` returns a finished frame GameObject (origin = nose bridge, looks to +z, arms to -z).
ROOM puts an empty `Game` component object in the scene; `Game` creates player, people and UI at run time.
Quality bar: nobody and nothing goes through walls or furniture; 100 fps at 1440p on an RTX 3060; no shop, brand or person names anywhere.
