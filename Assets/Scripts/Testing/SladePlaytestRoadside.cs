#if UNITY_5_3_OR_NEWER
using System.Collections;
using UnityEngine;

/// <summary>Scenarios roadside, roadside_delta: a picture of every kind of roadside thing as one walks up to it, then after [E].</summary>
public partial class SladePlaytest
{
    private IEnumerator RoadsideBody()
    {
        yield return CloseAll(); EventDirector.RandomEventsEnabled = false; WorldClock.Instance.ApplyRemote(WorldClock.Instance.Day, 0.3f, Weather.Sunny);
        yield return Until(() => Roadside.Instance != null && Roadside.Instance.Spots.Count > 0, 40f, "roadside spots");
        var r = Roadside.Instance; Note(r.Spots.Count + " roadside spots");
        foreach (var kind in Roadside.Kinds)
        {
            var s = r.Spots.Find(x => x.kind == kind); Expect(s != null, "no " + kind); if (s == null) continue;
            var fwd = Quaternion.Euler(0f, s.yaw, 0f) * Vector3.forward;
            yield return Teleport(OpenWorld.Instance.OnGround(s.pos + fwd * 3f), 1f, kind);
            yield return Until(() => s.go != null, 20f, kind + " built");
            yield return Tour("road_" + kind, s.pos + fwd * 6f + Vector3.Cross(Vector3.up, fwd) * 2f + Vector3.up * 2.4f, s.pos + Vector3.up * 0.9f);
            SaveData.DeleteKey("mazraa.lift.road");   // a lift still under way would stop the presses
            var prop = s.go.GetComponent<CozyProp>(); Expect(s.person != null, "nobody at " + kind);
            for (int i = 0; i < 3 && !Roadside.UsedToday(s.index) && !r.Asking && Roadside.Lift == ""; i++) { prop.Interact(); yield return Game(0.6f); }
            yield return Shot("road_" + kind + "_used", 4, false);
            if (r.Asking) { r.Choose(1); yield return Game(0.6f); }
            if (kind != "lift") Expect(Roadside.UsedToday(s.index), kind + " not done");
        }
        yield return CloseAll();
    }
}
#endif
