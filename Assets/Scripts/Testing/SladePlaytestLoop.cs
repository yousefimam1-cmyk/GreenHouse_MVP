#if UNITY_5_3_OR_NEWER
using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Scenario "loop": the reasons to come back. The away card, the five rare crops, the travelling trader and the book.
/// Time away, the rare kinds and the trader's day are set by the robot (noted); the rest is played.</summary>
public partial class SladePlaytest
{
    private IEnumerator LoopAway()
    {
        yield return CloseAll(); CutsceneDirector.AutoPlay = false; AwayGrowth.NewSession(); EventDirector.RandomEventsEnabled = false; RandomMeets.Enabled = false;
        foreach (var b in FindObjectsByType<Cropbed>(FindObjectsSortMode.None)) { b.data.state = CropState.Active; b.Skip(1e6f); b.ResetGrowth(); b.SaveGrowth(); }
        double now = AwayGrowth.Clock(); SaveData.SetString(AwayGrowth.SeenKey, (now - 9 * 3600).ToString("0")); Note("robot help: last played 9 hours ago");
        AwayGrowth.Instance.Arrive(); yield return Real(0.8f); Expect(ChoiceCard.Instance != null && ChoiceCard.Instance.IsOpen, "no away card"); yield return Shot("away_card");
        ChoiceCard.Instance.Pick(0); yield return Game(1.5f); yield return Shot("away_taken_there");
    }

    private IEnumerator LoopRare()
    {
        var beds = FindObjectsByType<Cropbed>(FindObjectsSortMode.None).Where(b => b.IsActive && b.Watered).OrderBy(b => b.ProfileKey).ToList(); Need(beds.Count > 0, "no watered beds");
        for (int k = 0; k < ComeBackRules.Rare.Length; k++)
        {
            var bed = beds[k % beds.Count]; bed.ResetGrowth(); yield return Game(1.2f); bed.Skip(1e6f); yield return Game(1.2f); RareCrops.Instance.Force(bed, k); Note("robot help: " + ComeBackRules.Rare[k] + " on " + bed.ProfileKey);
            Vector3 mid = bed.meshRenderer != null ? bed.meshRenderer.bounds.center : bed.transform.position;
            yield return Teleport(mid, 2.2f, "the " + ComeBackRules.Rare[k] + " bed"); yield return Game(1.5f); yield return Aim(() => mid + Vector3.up * 0.7f, 3f, 40); yield return Shot("rare_" + ComeBackRules.Rare[k]);
        }
        var first = beds[0]; int money = Money; RareCrops.Instance.Force(first, 0); first.data.state = CropState.Active; first.Skip(1e6f); first.Interact(); yield return Game(1f); yield return Shot("rare_harvest_card", 4, false); 
        Expect(Money > money, "no bonus for the golden harvest");
    }

    private IEnumerator LoopField()
    {
        yield return CloseAll();
        var f = FarmFields.Instance.Fields.FirstOrDefault(x => !x.IsJob && !string.IsNullOrEmpty(x.plantedCrop));
        if (f == null)
        {
            f = FarmFields.Instance.Fields.First(x => !x.IsJob); byte crop = FcData.CropIndex("tomato");
            Need(crop > 0, "no tomato"); for (int i = 0; i < f.ground.Length; i++) { f.ground[i] = (byte)Ground.Sown; f.crop[i] = crop; f.Set(FieldLayer.Growth, i, 1f); }
            f.plantedCrop = "tomato"; f.TouchAll(); Note("robot help: a ripe tomato field");
        }
        RareCrops.Instance.Force(f, 0); RareCrops.Instance.ShowField(f); Note("robot help: golden field"); yield return Game(1.5f);
        Vector3 mid = f.center; yield return Teleport(f.CellCenter(0), 2f, "the field"); yield return Aim(() => mid, 4f, 40); yield return Shot("rare_field");
    }

    private IEnumerator LoopTrader()
    {
        yield return CloseAll(); var c = WorldClock.Instance; if (!ComeBackRules.TraderDay(c.Day)) c.NextDay(); c.ApplyRemote(c.Day, 0.14f, Weather.Sunny); Note("robot help: day " + c.Day);
        var t = TravellingTrader.Instance; yield return Until(() => t.Person != null, 10f, "the trader");
        yield return Teleport(t.Person.transform.position, 3.5f, "the trader"); yield return Game(1f); for (int i = 0; i < 3 && UiOpen; i++) yield return Tap(Key.Enter, 0.6f); var head = t.Person.transform; yield return Aim(() => head.position + Vector3.up * 1.2f, 3f, 40); yield return Shot("trader_at_gate");
        t.Open(); yield return Real(0.6f); Expect(ChoiceCard.Instance.IsOpen && ChoiceCard.Instance.Choices == 5, "no goods page"); yield return Shot("trader_goods"); ChoiceCard.Instance.Pick(4); yield return Game(0.5f);
    }

    private IEnumerator LoopBook()
    {
        yield return CloseAll(); CollectionBook.Instance.Open(); yield return Real(0.8f);
        for (int i = 0; i < 5; i++) yield return Tap(Key.DownArrow);
        yield return Real(0.5f); yield return Shot("book_rare"); yield return Tap(Key.DownArrow); yield return Real(0.5f); yield return Shot("book_trees"); yield return CloseAll(); NextUp.Always = true; yield return Game(2f); yield return Shot("next_up_hud"); NextUp.Always = false;
    }

    private IEnumerator Loop()
    {
        yield return Step("loop_away", 200f, LoopAway()); yield return Step("loop_rare", 500f, LoopRare()); yield return Step("loop_field", 300f, LoopField()); yield return Step("loop_trader", 300f, LoopTrader()); yield return Step("loop_book", 200f, LoopBook());
    }
}
#endif
