#if UNITY_5_3_OR_NEWER
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>Scenarios press_najd and press_delta: the pictures of the release page (start with -f resolution=1920x1080) and, after them, the things
/// that are judged by eye: wheat from noon to night, the train, the donkey rider, the Egyptian farm's greenhouses. Clean pictures without HUD.</summary>
public partial class SladePlaytest
{
    private IEnumerator PressBody(bool delta)
    {
        stillsOnly = true; if (delta) Dlc.Provider = id => true;
        yield return ToMainMenu(false); yield return NewFarm(delta ? "nile_delta" : "najd", false); yield return Step("first_day_card", 120f, CardBody()); yield return Step("rig", 60f, RigBody());
        foreach (string id in (delta ? "5_delta_wheat 6_delta_town train greenhouse" : "1_najd_farm_gate 3_tractor_and_palms 4_night_loading_bay 2_wheat_harvest wheat_dusk rider").Split(' '))
        { string shot = id; yield return Step(shot, 3000f, Press(shot)); everyFrame = null; shake = 0f; yield return Step("clear_" + shot, 90f, Strike2()); }
    }
    /// <summary>One picture: settle with this view, then take it.</summary>
    private IEnumerator Snap(string name, Vector3 from, Vector3 at, float fov, float settle = 3f)
    {
        Fast(); float t0 = Time.time; while (Time.time - t0 < settle) { Aim(from, at, fov); yield return null; }
        Pace(1f / 30f, 1); for (int i = 0; i < 10; i++) { Aim(from, at, fov); yield return null; } yield return RawShot(name); Fast();
        Note(name + ": " + WorldClock.Instance.TimeText() + " from " + V(from) + " to " + V(at));
    }

    private Vector3 trainNose;
    /// <summary>The train stands with its nose north of the middle of the map.</summary>
    private IEnumerator TrainAt(float hour)
    {
        var f = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic; var tr = WorldTrain.Instance; Need(tr != null, "no train"); yield return Hour(hour); Vector3 at = Build.OnGround(new Vector3(tr.transform.position.x, 0f, OpenWorld.Instance.Layout.Center.z + 60f)); yield return Wait(at + new Vector3(-24f, 0f, 0f), 10f);
        tr.Depart(1); typeof(WorldTrain).GetField("z", f).SetValue(tr, at.z - tr.transform.position.z); tr.enabled = false; yield return null; typeof(WorldTrain).GetMethod("Place", f).Invoke(tr, null); trainNose = at;
    }

    private IEnumerator Press(string id)
    {
        var ow = OpenWorld.Instance; Vector3 o = ow.Layout.Center;
        switch (id)
        {
            case "1_najd_farm_gate":
            {   // the gate of the house, west of the yard
                yield return Hour(0.09f); yield return Wait(Core(-14f, 36f, 0f), 5f); yield return Snap(id, Core(-23f, 36.2f, 1.6f), Core(-50f, 31.6f, 2.6f), 52f); yield return Snap("1b_gate", Core(-26.5f, 32.8f, 1.6f), Core(-50f, 32.6f, 2.6f), 50f);
                yield return Hour(0.42f); yield return Snap("1c_gate_evening", Core(-23f, 36.2f, 1.6f), Core(-50f, 31.6f, 2.6f), 52f); break;
            }
            case "2_wheat_harvest":
            {
                yield return Hour(0.36f); yield return Hectare(); Land((x, z) => x > -14f && x < 1.5f && z > -40f && z < 24f ? Cell(Ground.Sown, 1f) : Cell(Ground.Stubble), "wheat"); yield return Game(2f);
                yield return Combine2(0f, -46f, 6.5f); var c = harvester.transform; Vector3 f = hectare.Rotation * Vector3.forward, r = Right(f); float s = Lit(c) > 0f ? 1f : -1f;
                yield return Shoot(id, 1.2f, u => G(c.position + f * (9.5f - u) + r * (4.6f - u * 0.4f), 1.7f), u => c.position + f * 1.2f + U(1.7f), 50f, 0.3f); break;
            }
            case "3_tractor_and_palms":
            {
                yield return Hour(0.41f); Tractor.Instance.RescueTo(Core(6f, 30f, 0f), 60f); yield return Game(2f); var t = Tractor.Instance.transform; Vector3 v = t.position + t.forward * 6.6f + t.right * (Lit(t) > 0f ? 4.6f : -4.6f);
                yield return Wait(v, 4f); yield return Snap(id, G(t.position + t.right * (Lit(t) > 0f ? 8.5f : -8.5f) + t.forward * 2f, 1.5f), t.position + U(2.1f), 50f); yield return Snap("3b_tractor", G(t.position + t.right * (Lit(t) > 0f ? 7f : -7f) - t.forward * 5f, 1.4f), t.position + U(2.1f), 52f); break;
            }
            case "4_night_loading_bay":
            {
                var bay = DeliveryZone.LoadingBay.transform; yield return Hour(0.56f); FarmTruck.Instance.RescueTo(bay.position, bay.eulerAngles.y); yield return Game(3f); var t = FarmTruck.Instance.transform; Put(t.position + t.right * 3f); FarmTruck.Instance.Interact(); yield return Game(2f); if (CutsceneDirector.Busy) yield return Film("first_vehicle"); yield return Hour(0.56f);
                yield return Snap(id, G(t.position - t.forward * 7.4f + t.right * 4.4f, 1.9f), t.position + t.forward * 2f + U(1.3f), 54f); yield return Snap("4b_night_front", G(t.position + t.forward * 7f - t.right * 4.6f, 1.6f), t.position + U(1.2f), 52f); break;
            }
            case "wheat_dusk":
            {
                yield return Hectare(); Land((x, z) => Mathf.Abs(x) < 16f && z > -10f && z < 22f ? Cell(Ground.Sown, 1f) : Cell(Ground.Stubble), "wheat");
                foreach (float h in new[] { 0.25f, 0.44f, 0.49f, 0.505f, 0.52f, 0.55f, 0.7f }) { yield return Hour(h); yield return Snap("wheat_" + Mathf.RoundToInt(h * 1000f), At(-4f, -15f, 1.65f), At(1f, 8f, 0.6f), 55f, 1.5f); }
                break;
            }
            case "rider":
            {
                yield return Hour(0.4f); Vector3 at = Core(0f, 80f, 0f); yield return Wait(at + new Vector3(9f, 0f, 14f), 4f); var gal = PersonLook.Base("man_stout"); gal.Wear(Outfit.Galabeya, NpcWardrobe.GalabeyaColors[0], NpcWardrobe.EmmaColors[0]); gal.Beard(1); var thobe = PersonLook.Base("man_young"); thobe.Wear(Outfit.Thobe, Appearance.ThobeColors[0], Appearance.ShemaghColors[0]); thobe.Beard(2);
                float yaw = Mathf.Atan2(ToSun().x, ToSun().z) * Mathf.Rad2Deg + 60f;
                foreach (string animal in new[] { "donkey", "horse", "camel" })
                {
                    var b = Beast(animal, at, yaw, 7); var a = Actor.Spawn("Characters/character-male-a", 1.75f, true, ActorMode.Stand, at); a.enabled = false; a.Person.Wear(animal == "donkey" ? gal : thobe); a.transform.SetParent(b.transform, true); var rig = RideRig.On(b); Need(rig != null, "no saddle"); rig.Seat(a.Person, true); yield return Game(1.5f);
                    var t = b.transform; float up = animal == "camel" ? 1.9f : animal == "horse" ? 1.45f : 1.15f; int n = 0;
                    foreach (var q in new[] { new Vector3(-3.1f, 0.2f, 0.1f), new Vector3(-1.9f, 0.5f, 2.5f), new Vector3(1.6f, 0.6f, -2.6f), new Vector3(2.9f, 0.1f, 0.5f) }) yield return Snap("rider_" + animal + "_" + n++, t.position + t.rotation * q * (animal == "camel" ? 1.3f : 1f) + U(up), t.position + U(up), 42f, 0.6f);
                    rig.Let(); Destroy(b.gameObject); yield return Game(0.3f);
                }
                break;
            }
            // ---- Delta
            case "5_delta_wheat":
            {   // ripe wheat beside the railway, the sun behind the camera, the train passing
                yield return TrainAt(0.4f); float s = ToSun().x > 0f ? 1f : -1f; Vector3 n = trainNose; Folk(n + new Vector3(s * 11.5f, 0f, -9f), s * 90f, "idle", 23, "elder", false);
                yield return Snap(id, G(n + new Vector3(s * 19f, 0f, -1f), 1.75f), n + new Vector3(0f, 1.6f, -13f), 50f); yield return Snap("5b_delta_wheat", G(n + new Vector3(s * 17f, 0f, 8f), 2.1f), n + new Vector3(0f, 1.5f, -8f), 46f); yield return Snap("5c_delta_wheat", G(n + new Vector3(s * 24f, 0f, -14f), 2.6f), n + new Vector3(0f, 1.4f, -8f), 50f); WorldTrain.Instance.enabled = true; break;
            }
            case "6_delta_town":
            {
                var p = ow.Layout.Pois.First(q => q.kind == PoiKind.Town); Vector3 gate = ow.OnGround(p.gate), mid = ow.OnGround(p.pos), d = mid - gate; d.y = 0f; d.Normalize(); yield return Hour(0.12f); yield return Wait(gate - d * 14f, 14f);   // in the morning the sun stands behind the one who arrives
               
                yield return Snap(id, G(gate - d * 15f + Right(d) * 1.5f, 1.8f), gate + d * 20f + U(4f), 52f); yield return Wait(gate + d * 22f, 8f); yield return Snap("6b_delta_town", G(gate + d * 20f + Right(d) * 2f, 1.75f), mid + U(3.5f), 54f); yield return Snap("6c_delta_town", G(mid - d * 26f - Right(d) * 14f, 2.2f), mid + Right(d) * 6f + U(3f), 58f); break;
            }
            case "train":
            {
                yield return TrainAt(0.4f); var tr = WorldTrain.Instance; float s = ToSun().x > 0f ? 1f : -1f; Vector3 nose = trainNose;
                yield return Snap("train_front", G(nose + new Vector3(s * 7f, 0f, 9f), 1.7f), nose + new Vector3(0f, 1.9f, -5f), 50f); yield return Snap("train_engine", G(nose + new Vector3(s * 11f, 0f, -6f), 1.8f), nose + new Vector3(0f, 1.8f, -8f), 52f); yield return Snap("train_coach", G(nose + new Vector3(s * 8f, 0f, -21f), 1.7f), nose + new Vector3(0f, 2f, -25f), 56f); yield return Snap("train_long", G(nose + new Vector3(s * 16f, 0f, 26f), 3f), nose + new Vector3(0f, 2f, -30f), 42f); yield return Snap("train_back", G(nose + new Vector3(-s * 8f, 0f, -104f), 1.8f), nose + new Vector3(0f, 2f, -86f), 50f);
                tr.enabled = true; break;
            }
            case "greenhouse":
            {
                yield return Hour(0.3f); foreach (var a in UnityEngine.Object.FindObjectsByType<GreenhouseManager>(FindObjectsSortMode.None)) foreach (var b in a.Cropbeds) b.SetRemoteGrowth(1f);
                foreach (var g in UnityEngine.Object.FindObjectsByType<GreenhouseManager>(FindObjectsSortMode.None))
                {
                    var t = GreenhouseHouse.Of(g); Need(t != null, g.name + " has no house"); yield return Wait(t.position - t.forward * 16f, 3f); string n = "egypt_" + g.name + "_";
                    yield return Snap(n + "outside", G(t.TransformPoint(new Vector3(-13f, 0f, -18f)), 3.2f), t.TransformPoint(new Vector3(0f, 2f, 0f)), 52f); yield return Snap(n + "back", G(t.TransformPoint(new Vector3(13f, 0f, 17f)), 2.4f), t.TransformPoint(new Vector3(0f, 2f, 0f)), 52f); yield return Snap(n + "door", G(t.TransformPoint(new Vector3(0.6f, 0f, -14f)), 1.75f), t.TransformPoint(new Vector3(0f, 2f, 0f)), 55f);
                    yield return Snap(n + "inside", t.TransformPoint(new Vector3(-0.1f, 1.75f, -7f)), t.TransformPoint(new Vector3(0f, 1.2f, 6f)), 62f); yield return Snap(n + "inside_back", t.TransformPoint(new Vector3(-0.1f, 1.75f, 7f)), t.TransformPoint(new Vector3(0f, 1.2f, -6f)), 62f);
                }
                break;
            }
            default: Fail("no such picture: " + id); break;
        }
    }
}
#endif
