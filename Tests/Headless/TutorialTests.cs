// The controls tutorial starts once on a new farm and never by itself again (its own world: MAZRAA_ONLY=Tutorial).
using System;
using UnityEngine;

static class TutorialTests
{
    static bool Starts(ControlsTutorial t, float seconds) { for (float s = 0f; s < seconds; s += 0.1f) { Read(); FakeEngine.Tick(0.1f); if (t.Running) return true; } return false; }

    // the story card of a new farm is read and closed: the tutorial waits for it
    static void Read() { var intro = UnityEngine.Object.FindAnyObjectByType<StoryIntro>(); if (intro != null) typeof(StoryIntro).GetMethod("Close", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(intro, null); }
    static string Why() => "time " + Time.timeScale + " menu " + GameMenu.IsOpen + " panel " + (UIManager.Instance != null && UIManager.Instance.IsUIOpened) + " player " + (CozyFx.Player != null) + " seen " + SaveData.GetInt(ControlsTutorial.SeenKey, 0) + " session " + SaveData.InSession;

    public static void Run()
    {
        Program.BuildWorld(); FakeEngine.Run(3f);
        Console.WriteLine("Controls tutorial: once, and closed means closed");
        if (GameMenu.Instance != null) GameMenu.Instance.Close();
        for (int i = 0; i < 400 && LoadingScreen.Visible; i++) FakeEngine.Tick(0.1f);
        bool on = GameSettings.Tutorials; GameSettings.Tutorials = true;
        var t = ControlsTutorial.Instance; if (t.Running) t.Stop();
        GameEvents.RaiseNewGameStarted();
        T.Check("Tutorial: starts by itself on a new farm", Starts(t, 20f), Why());
        t.Stop();   // Backspace
        T.Check("Tutorial: closed, it stays closed", !Starts(t, 6f));
        // the career slot was written before the tutorial began: loading it brings a save without the seen mark and a new scene
        SaveData.DeleteKey(ControlsTutorial.SeenKey); UnityEngine.Object.Destroy(t.gameObject); FakeEngine.Tick(0.1f);
        var again = new GameObject("Tutorial after a load").AddComponent<ControlsTutorial>();
        T.Check("Tutorial: closed with Backspace, it stays closed after loading an older save", !Starts(again, 8f));
        GameEvents.RaiseNewGameStarted();
        T.Check("Tutorial: the next new farm teaches again", Starts(again, 20f));
        again.Stop(); GameSettings.Tutorials = on;
    }
}
