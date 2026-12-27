#if UNITY_5_3_OR_NEWER
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Scenarios "talk" (Najd) and "talk_delta": walk up to six people in a village and press [E], then four small meetings (RandomMeets),
/// each opened with [E] and answered with a number key. The meeting is started by the robot (noted); everything after it is played.</summary>
public partial class SladePlaytest
{
    private List<TalkPerson> Folk(HashSet<GameObject> not) => FindObjectsByType<TalkPerson>(FindObjectsSortMode.None).Where(p => p.CanInteract && !not.Contains(p.gameObject)).OrderBy(p => Flat(p.transform.position, Body.position)).ToList();

    private IEnumerator TalkGo(string id)
    {
        yield return CloseAll(); EventDirector.RandomEventsEnabled = false; RandomMeets.Enabled = false; var c = WorldClock.Instance; c.ApplyRemote(c.Day, 0.14f, Weather.Sunny);
        var ow = OpenWorld.Instance; Need(ow != null && ow.IsBuilt, "the open world is not built"); var p = ow.Layout.Pois.Find(q => q.id == id); Need(p != null, id + " is not on this map");
        yield return Teleport(ow.OnGround(p.pos), 3f, id); yield return Game(8f); Note(FindObjectsByType<TalkPerson>(FindObjectsSortMode.None).Length + " people with an [E] in " + id);
    }

    /// <summary>The person under the crosshair, or null (a door, a stall).</summary>
    private static TalkPerson InFront() { RaycastHit hit; var eye = Camera.main.transform; return Physics.Raycast(eye.position, eye.forward, out hit, 3f, 1 << 7 | 1 << 6) ? hit.collider.GetComponentInParent<TalkPerson>() : null; }

    private IEnumerator TalkSix()
    {
        var met = new HashSet<GameObject>(); var heard = new HashSet<string>(); int voiced = 0;
        for (int i = 0; i < 6; i++)
        {
            List<TalkPerson> near = Folk(met);
            if (near.Count == 0) { var w = TownWalker.All.Where(x => x.Visible && !met.Contains(x.gameObject)).OrderBy(x => Flat(x.transform.position, Body.position)).FirstOrDefault(); Need(w != null, "nobody left to talk to after " + i); yield return Teleport(w.transform.position, 2.5f, "the next person"); yield return Game(1.5f); near = Folk(met); Need(near.Count > 0, "no [E] on people nearby"); }
            var who = near[0]; met.Add(who.gameObject); var tw = who.GetComponent<TownWalker>(); if (tw != null) tw.Hold(40f, Body);
            yield return GoTo(who, "person " + i); if (canUse && InFront() == null) canUse = false;   // a house door has an [E] too
            if (!canUse) { yield return CloseAll(); Note("cannot get in front of person " + i + ", the next one"); i--; if (met.Count > 12) Fail("no way to people"); continue; } { var front = InFront(); if (front != null && front != who) { Note("somebody else stands in front: that one answers"); who = front; met.Add(front.gameObject); } }
            yield return Press(Key.E); yield return Frames(4); var v = VoiceLines.Instance; yield return Until(() => v.LastSpeaker == who.gameObject, 3f, "an answer", false);
            Expect(v.LastSpeaker == who.gameObject && v.LastText.Length > 3, "person " + i + " says nothing"); if (v.LastHadSound) voiced++; Expect(heard.Add(v.LastText), "the same line again: " + Snip(v.LastText));
            Note("person " + i + " (" + VoiceLines.VoiceOf(who.gameObject) + ", " + PeopleTalk.TradeOf(who.gameObject) + (v.LastHadSound ? ", voice " : ", text ") + v.Last.id + "): " + Snip(v.Last.en)); var head = who.transform; yield return Aim(() => head.position + Vector3.up * 1.55f, 2f, 30); yield return Shot("talk_" + i);
            yield return Until(() => !v.Talking && !v.Waiting, 25f, "the end of what they say", false);
        }
        Note(voiced + " of 6 answers with a recording"); Expect(voiced == 6, "only " + voiced + " of 6 answers can be heard");
    }

    private IEnumerator TalkMeet(string kind, bool yes)
    {
        var m = RandomMeets.Instance; var none = new HashSet<GameObject>(); bool began = false; yield return CloseAll();
        for (int go = 0; go < 12 && !began; go++)
        {
            foreach (var p in Folk(none).Take(8)) { if (Flat(p.transform.position, Body.position) < 13f && m.TryStart(kind, p.gameObject)) { began = true; break; } }
            if (!began) { var all = TownWalker.All.Where(x => x.Visible && (kind != "race" || VoiceLines.VoiceOf(x.gameObject) == "kid" || VoiceLines.VoiceOf(x.gameObject) == "youth")).ToList(); if (all.Count > 0) yield return Teleport(all[(go * 5 + 2) % all.Count].transform.position, 3f, "people for " + kind); yield return Game(1.5f); }
        }
        Need(began, "nobody for " + kind); Note("robot help: " + kind + " started"); var who = m.Who; yield return Game(1f); yield return Shot("meet_" + kind + "_call");
        yield return Use(who.GetComponent<TalkPerson>(), "the one who calls (" + kind + ")"); yield return Real(0.6f); Need(m.Panel.IsOpen, "no page for " + kind); yield return Shot("meet_" + kind + "_choice"); int money = Money;
        yield return Tap(yes ? Key.Digit1 : Key.Digit2); yield return Game(0.8f); yield return Shot("meet_" + kind + "_answer");
        if (m.State == RandomMeets.Phase.Task)
        {
            if (kind == "race") { yield return Walk(m.Goal, 1.8f, 30f); yield return Shot("meet_race_end"); }
            if (kind == "animal")
            {
                yield return Use(m.Goat.GetComponent<CozyProp>(), "the lost goat"); yield return Game(1f); yield return Shot("meet_animal_found");
                yield return Until(() => m.State == RandomMeets.Phase.None || who == null, 1f, "", false); if (m.State == RandomMeets.Phase.Task) yield return Walk(who.transform.position, 2.2f, 40f); yield return Game(2f); yield return Shot("meet_animal_home");
            }
        }
        yield return Until(() => m.State == RandomMeets.Phase.None, 60f, "the end of " + kind); Expect(yes ? m.Ended == "yes" || m.Ended == "done" || (kind == "race" && m.Ended == "lost") : m.Ended == "no", kind + " ended as " + m.Ended);
        Note(kind + ": " + m.Ended + ", money " + (Money - money)); yield return CloseAll();
    }

    private IEnumerator Talk(bool delta)
    {
        yield return Step("talk_go", 300f, TalkGo(delta ? "village" : "old_village")); yield return Step("talk_six", 900f, TalkSix());
        yield return Step("meet_tea", 300f, TalkMeet("tea", true)); yield return Step("meet_bargain", 300f, TalkMeet("bargain", true)); yield return Step("meet_animal", 500f, TalkMeet("animal", true)); yield return Step("meet_dates", 300f, TalkMeet("dates", false)); yield return Step("meet_race", 300f, TalkMeet("race", true));
    }
}
#endif
