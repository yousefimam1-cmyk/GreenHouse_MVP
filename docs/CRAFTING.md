# Gathering, crafting, food and needs (Scripts/Crafting, Data/Crafting)

The loop: walk out, gather with E (hold to keep swinging, aim at the bright mark for 1.5x), craft with R / X, build stations in the yard, learn new recipes by doing. Item list: `Data/Crafting/items.json`.

| File | What |
|---|---|
| `CraftData` | reads items.json, recipes.json, nodes.json; names per language and map dialect |
| `CraftStore` | the farm's material shed (apart from the farm storage, so the truck never sells your wood), tools with wear, counters |
| `Crafting` | stations, queue (runs by the calendar: sleep and day length count), unlocks, pantry in the shop |
| `GatherNodes` + `GatherFx` | spots per 60 m cell from the farm's seed, streaming, hits, return days, swing, chips, sounds |
| `PlayerNeeds` | energy, heat, food buffs. Between 0.9x and 1.1x work, nothing else. Off: Settings > Game > Energy, heat and thirst |
| `CraftPage` | plain data and buttons for a crafting screen; `CraftPanel` is the simple built-in one |
| `CraftNet` | the one door for every change |

## For the HUD
`CraftPage.Opener = station => { OpenMyPage(station); return true; };` then draw `CraftPage.Recipes(station)`, `Items(kind)`, `Tools()`, `Jobs()` when `CraftPage.Version` changes; buttons call `CraftPage.DoCraft / DoCancel / DoSell / DoSharpen / DoWater / DoUse`. Names are unshaped: use `Loc.Display`. Touch needs a "Craft" button that calls `CraftPage.Open("")` (R is not on the walking touch layout).

## Models and sounds
Art wins over the built-in shapes when it exists: catalog ids `Craft/<station>`, `Nodes/<spot>`, `Tools/<axe|pick|sickle|shovel>`; sounds `Resources/Sounds/hit_wood|stone|metal|earth|plant`. Third person: `GatherNodes.SwingTool` and `SwingPhase` (impact at 0.45).

## Hooking up co-op (feat/coop, NET.md)
```csharp
foreach (var id in CraftNet.Actions) { var a = id; NetActions.Register(a, NetPermission.Helper, (who, args) => CraftNet.Handle(who.Position, a, args)); }
CraftNet.Send = (a, args) => NetActions.Do(a, args);
// two sections: "craft" = Crafting.Capture / Apply / ReloadLocal, "gather" = GatherNodes.Capture / Apply / ReloadLocal
```
Until then a guest can look at spots and the page but every change is refused with a message.

## Saves
`mazraa.craft.state`, `.nodes`, `.seed`, `.needs`. A farm without them starts with an empty shed.
