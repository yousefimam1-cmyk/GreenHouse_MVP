#if UNITY_5_3_OR_NEWER
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Scenario "party": the games board at the gate, each farm game once with pictures, a melon picked up and thrown,
/// the emote wheel and a tumble. Walking into flags, chickens and the ball is done by moving the robot there (noted).</summary>
public partial class SladePlaytest
{
    private IEnumerator PartyStart(Party.Game g)
    {
        var p = Party.Instance; yield return CloseAll(); p.CloseMenu(); p.StopGame(); yield return Frames(3);
        yield return Teleport(p.Arena + new Vector3(0f, 0f, -11f), 0.5f, "the games field");
        yield return Aim(() => p.Arena + new Vector3(0f, 1.5f, 8f), 3f, 30);
        p.StartGame((int)g); yield return Game(0.6f); yield return Shot("party_" + g + "_count");
        yield return Until(() => p.State == Party.Phase.Play, 90f, "the start of " + g); yield return Frames(3);
        Expect(p.HudScore.Length > 0, "no score panel");
    }

    private IEnumerator PartyEnd(Party.Game g)
    {
        var p = Party.Instance; p.Hurry(); yield return Until(() => p.State == Party.Phase.Result, 90f, "the end of " + g); yield return Game(0.5f);
        Expect(p.MenuOpen, "no result card"); yield return Shot("party_" + g + "_result", 4, false);
        Note(g + ": score " + p.Score); p.CloseMenu(); p.StopGame(); yield return Frames(3);
    }

    private IEnumerator PartyBoard()
    {
        var p = Party.Instance; Need(p != null && p.PropCount > 0, "no party system or no board"); EventDirector.RandomEventsEnabled = false; RandomMeets.Enabled = false;
        var c = WorldClock.Instance; c.ApplyRemote(c.Day, 0.3f, Weather.Sunny);
        var board = GameObject.Find("Farm games board"); Need(board != null, "no board"); Note("board at " + board.transform.position);
        yield return Teleport(board.transform.position + new Vector3(0f, 0f, -2.4f), 0.5f, "the games board");
        yield return Aim(() => board.transform.position + Vector3.up * 1.4f, 2f, 30); yield return Shot("party_board");
        yield return Press(Key.E); yield return Frames(10); Expect(p.MenuOpen, "[E] on the board opens no list"); yield return Shot("party_menu"); p.CloseMenu(); yield return Frames(5);
    }

    private IEnumerator PartyGames()
    {
        var p = Party.Instance;
        yield return PartyStart(Party.Game.Chickens); yield return Aim(() => p.Arena, 2f, 30); yield return Shot("party_chickens");
        for (int i = 0; i < 3 && p.Points.Count > 0; i++) { yield return Teleport(p.Points[0], 0f, "a chicken"); yield return Game(0.5f); }
        Expect(p.Score > 0, "no chicken caught"); yield return PartyEnd(Party.Game.Chickens);

        yield return PartyStart(Party.Game.Delivery); var truck = FarmTruck.Instance; Expect(Vehicle.Current == truck, "not in the truck at the start line"); yield return Game(0.5f); yield return Shot("party_delivery_start");
        yield return Press(Key.W, 30); yield return Shot("party_delivery_driving", 1, false); yield return Press(Key.W, 30); yield return Shot("party_delivery_bumps", 1, false);
        Note("driven to x " + (truck.transform.position.x - p.Arena.x).ToString("F1") + ", fallen " + p.Lost);
        if (p.State == Party.Phase.Play) { truck.RescueTo(p.Arena + new Vector3(Party.Finish_, 0f, 0f), 90f); Note("moved the truck onto the finish mat"); yield return Game(1f); }
        Expect(p.Score > 0, "nothing delivered"); yield return PartyEnd(Party.Game.Delivery); if (Vehicle.Current != null) Vehicle.Current.Exit(); yield return Game(1f);

        yield return PartyStart(Party.Game.Toss); yield return Teleport(p.PropPosition(1) + new Vector3(0f, 0f, -1f), 0f, "the melons");
        yield return Press(Key.F); yield return Game(0.5f); Expect(p.HandsFull, "[F] does not pick up a melon");
        yield return Aim(() => p.Arena + new Vector3(9.5f, 1f, -3f), 2f, 30); yield return Shot("party_toss_hold");
        yield return Press(Key.Z); yield return Game(0.35f); yield return Shot("party_toss_flying", 1, false); yield return Game(1.5f); Expect(!p.HandsFull && p.LastThrow > 2f, "the melon was not thrown");
        Note("thrown " + p.LastThrow.ToString("F1") + " m"); yield return Shot("party_toss_landed"); yield return PartyEnd(Party.Game.Toss);

        yield return PartyStart(Party.Game.Football); yield return Teleport(p.Arena + new Vector3(-4f, 0f, 0f), 0f, "the ball");
        yield return Aim(() => p.Arena + Vector3.up, 2f, 30); yield return Shot("party_football");
        yield return Teleport(p.Points[0] + new Vector3(-3f, 0f, 0f), 0f, "behind the ball"); yield return Walk(p.Points[0] + new Vector3(1f, 0f, 0f), 1f, 15f); yield return Game(0.5f); yield return Shot("party_football_kicked"); yield return PartyEnd(Party.Game.Football);

        yield return PartyStart(Party.Game.Race); yield return Aim(() => p.FlagAt(1) + Vector3.up, 2f, 30); yield return Shot("party_race");
        for (int i = 1; i <= Party.Flags; i++) { yield return Teleport(p.FlagAt(i % Party.Flags), 0f, "flag " + i); yield return Game(0.4f); }
        Expect(p.Score > 0, "the race does not finish"); yield return PartyEnd(Party.Game.Race);
    }

    private IEnumerator PartyFun()
    {
        var p = Party.Instance; yield return CloseAll(); yield return Teleport(p.Arena, 0.5f, "the field");
        yield return Press(Key.Digit5); yield return Frames(10); Expect(p.MenuOpen, "no emote wheel"); yield return Shot("party_wheel");
        p.CloseMenu(); yield return Frames(5); ThirdPersonView.SetMode(true); p.Emote(6); yield return Game(1.5f); yield return Shot("party_sit");
        p.Emote(1); yield return Game(0.6f); yield return Shot("party_dance"); yield return Game(5f);
        Expect(p.Tumble(), "no tumble"); yield return Game(0.6f); yield return Shot("party_tumble", 1, false); yield return Game(1.5f); Expect(!Party.Down, "still on the ground"); yield return Shot("party_up");
    }
}
#endif
