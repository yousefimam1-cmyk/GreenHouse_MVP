#if UNITY_5_3_OR_NEWER
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>Scenario "riding": getting on and off, then horse, camel and donkey side by side at a walk and a gallop, each from the side, the front
/// and behind and close up. The player rides the horse, villagers the others (same code). "riding_clips": two clips of 4 s at 60 fps of the horse.</summary>
public partial class SladePlaytest
{
    private class RideNpc { public global::AnimalBody body; public RideRig rig; public Vector3 off; }
    private readonly List<RideNpc> rideNpcs = new List<RideNpc>(); private Camera rideCam; private Vector3 rideDir; private float rideSpeed; private readonly Camera[] rideCams = new Camera[16];

    private static Vector3 RideGround(Vector3 p, float up) { p.y = Build.GroundY(p) + up; return p; }

    private void RideStep()
    {
        var b = Body; b.rotation = Quaternion.LookRotation(rideDir); b.position = RideGround(b.position + rideDir * rideSpeed * Time.deltaTime, 0.05f);
        foreach (var n in rideNpcs) { var t = n.body.transform; t.rotation = b.rotation; t.position = RideGround(b.position + b.rotation * n.off, 0f); }
    }
    private void RideLook(Vector3 from, Vector3 at, float fov)
    {
        rideCam.enabled = true; int c = Camera.GetAllCameras(rideCams); for (int i = 0; i < c; i++) if (rideCams[i] != rideCam && rideCams[i] != null && rideCams[i].targetTexture == null) rideCams[i].enabled = false;
        foreach (var cv in FindObjectsByType<Canvas>(FindObjectsSortMode.None)) if (cv.enabled && cv.isRootCanvas && cv.renderMode != RenderMode.WorldSpace) cv.enabled = false;
        float g = Build.GroundY(from) + 0.4f; if (from.y < g) from.y = g; rideCam.fieldOfView = fov; rideCam.transform.position = from; rideCam.transform.rotation = Quaternion.LookRotation(at - from);
    }
    private IEnumerator RideShot(string name, Func<Transform> who, Vector3 off, float up, float fov, float run)
    {
        Pace(1f / 30f, 1000); float t0 = Time.time; Action aim = () => { var t = who(); RideLook(t.position + t.rotation * off, t.position + Vector3.up * up, fov); };
        while (Time.time - t0 < run) { RideStep(); aim(); yield return null; }
        Pace(1f / 60f, 1); for (int i = 0; i < 6; i++) { RideStep(); aim(); yield return null; }
        RideStep(); aim(); yield return RawShot(name);
    }
    private IEnumerator RideMove(Func<Transform> who, Func<float, Vector3> off, float up, float fov)
    {
        float t0 = Time.time; while (true) { RideStep(); var t = who(); RideLook(t.position + t.rotation * off((Time.time - t0) / 4f), t.position + Vector3.up * up, fov); yield return null; }
    }
    private RideNpc RideCast(string animal, PersonLook look, Vector3 off)
    {
        var go = new GameObject("Riding " + animal); go.transform.position = Body.position + off; var body = global::AnimalBody.TryAttach(go, animal, 11); Need(body != null, "no model " + animal);
        var a = Actor.Spawn("Characters/character-male-a", 1.75f, true, ActorMode.Stand, go.transform.position); a.enabled = false; a.Person.Wear(look); a.transform.SetParent(go.transform, true);
        var n = new RideNpc { body = body, rig = RideRig.On(body), off = off }; Need(n.rig != null, "no saddle for " + animal); n.rig.Seat(a.Person, true); rideNpcs.Add(n); return n;
    }

    private IEnumerator RidingBody(bool clips)
    {
        yield return CloseAll(); EventDirector.RandomEventsEnabled = false; ThirdPersonView.SetMode(true); yield return Game(0.5f); var pets = PetSystem.Instance; if (pets != null) { pets.enabled = false; if (pets.Saluki != null) pets.Saluki.SetActive(false); if (pets.Cat != null) pets.Cat.SetActive(false); }
        var clock = WorldClock.Instance; clock.ApplyRemote(clock.Day, 0.42f, Weather.Sunny);
        var cam = new GameObject("Riding Camera"); DontDestroyOnLoad(cam); rideCam = cam.AddComponent<Camera>(); rideCam.nearClipPlane = 0.1f; rideCam.farClipPlane = 3000f; rideCam.depth = 60f; GraphicsEnhancer.ConfigureCamera(rideCam); rideCam.enabled = false;
        var horse = FindObjectsByType<Actor>(FindObjectsSortMode.None).FirstOrDefault(x => x.Body != null && x.Body.Species.id == "horse"); Need(horse != null, "no horse");
        yield return Teleport(horse.transform.position - horse.transform.right * 1.6f, 1f, "horse"); Need(AnimalRide.Mount(horse), "cannot mount"); Transform h = horse.transform;
        if (!clips)
        {   // climbing on, three moments
            for (int i = 0; i < 3; i++) { Pace(1f / 60f, 1000); float t0 = Time.time; while (Time.time - t0 < 0.22f) { RideLook(h.position + h.rotation * new Vector3(-2.8f, 1.7f, 2.2f), h.position + Vector3.up * 1.4f, 48f); yield return null; } OnDemandRender(); RideLook(h.position + h.rotation * new Vector3(-2.8f, 1.7f, 2.2f), h.position + Vector3.up * 1.4f, 48f); yield return RawShot("getting_on_" + (i + 1)); }
        }
        yield return Game(1.5f); Expect(AnimalRide.Rig != null && AnimalRide.Rig.Rider != null && AnimalRide.Rig.Seated >= 1f, "the player's body is not in the saddle");
        Transform place; OpenWorld.Instance.Places.TryGetValue("red_dunes", out place); Need(place != null, "no red_dunes"); Vector3 run = place.TransformPoint(new Vector3(34f, 0f, 60f)); yield return Teleport(run, 1f, "open sand"); yield return Game(6f);
        Vector3 sun = -RenderSettings.sun.transform.forward; sun.y = 0f; rideDir = Quaternion.Euler(0f, 75f, 0f) * sun.normalized;
        var cc = Body.GetComponent<CharacterController>(); if (cc != null) cc.enabled = false; var fpc = Body.GetComponent<StarterAssets.FirstPersonController>(); if (fpc != null) fpc.enabled = false;
        if (clips)
        {
            rideSpeed = 6f; Pace(1f / 30f, 1000); float t0 = Time.time; while (Time.time - t0 < 2.5f) { RideStep(); yield return null; }
            yield return Clip("ride_side2", 4f, RideMove(() => h, u => new Vector3(-4.6f, 1.5f, 1.8f - u * 1.3f), 1.30f, 40f));
            rideSpeed = 1.6f; Pace(1f / 30f, 1000); t0 = Time.time; while (Time.time - t0 < 2.5f) { RideStep(); yield return null; }
            yield return Clip("ride_front2", 4f, RideMove(() => h, u => new Vector3(-1.9f - u * 0.8f, 1.35f, 5.2f - u * 1.0f), 1.45f, 36f));
        }
        else
        {
            var thobe = PersonLook.Regional(false, false, 4, "sheikh"); var gal = PersonLook.Base("man_stout"); gal.Wear(Outfit.Galabeya, NpcWardrobe.GalabeyaColors[0], NpcWardrobe.EmmaColors[0]); gal.Beard(1); var work = PersonLook.Base("man_tall"); work.WearWork(0, false);
            RideCast("camel", thobe, new Vector3(7f, 0f, 0f)); RideCast("donkey", gal, new Vector3(14f, 0f, 0f)); RideCast("horse", work, new Vector3(-7f, 0f, 0f)); yield return Game(0.5f);
            var all = new[] { new KeyValuePair<string, Transform>("horse", h), new KeyValuePair<string, Transform>("camel", rideNpcs[0].body.transform), new KeyValuePair<string, Transform>("donkey", rideNpcs[1].body.transform) };
            foreach (var a in all)
            {
                Func<Transform> who = () => a.Value; float up = a.Key == "camel" ? 1.75f : a.Key == "horse" ? 1.35f : 1.1f, far = a.Key == "camel" ? 1.25f : 1f; rideSpeed = 1.3f;
                yield return RideShot(a.Key + "_walk_side", who, new Vector3(-4.2f * far, up + 0.1f, 0.4f), up, 40f, 1.4f); yield return RideShot(a.Key + "_walk_front", who, new Vector3(-0.9f, up + 0.3f, 4.6f * far), up, 38f, 0.3f); yield return RideShot(a.Key + "_walk_back", who, new Vector3(0.8f, up + 0.6f, -4.2f * far), up, 38f, 0.3f);
                yield return RideShot(a.Key + "_close_hands", who, new Vector3(-1.5f, up + 0.95f, 1.7f), up + 0.35f, 42f, 0.3f); yield return RideShot(a.Key + "_close_leg", who, new Vector3(-2.3f, up + 0.1f, 0.5f), up - 0.1f, 36f, 0.3f);
                rideSpeed = a.Key == "donkey" ? 4f : 6f; yield return RideShot(a.Key + "_gallop_side", who, new Vector3(-4.4f * far, up + 0.1f, 0.6f), up, 42f, 1.6f); yield return RideShot(a.Key + "_gallop_front", who, new Vector3(-1.6f, up + 0.2f, 4.8f * far), up, 38f, 0.35f);
            }
            Transform w = rideNpcs[2].body.transform; rideSpeed = 1.3f; yield return RideShot("trousers_side", () => w, new Vector3(-3.4f, 1.6f, 1.2f), 1.35f, 40f, 1.4f); yield return RideShot("trousers_front", () => w, new Vector3(-1f, 1.9f, 3.6f), 1.35f, 40f, 0.3f);
            // first person: the horse's neck and the reins
            foreach (var n in rideNpcs) { n.rig.Let(); Destroy(n.body.gameObject); } rideNpcs.Clear(); rideCam.enabled = false; ThirdPersonView.SetMode(false); Pace(1f / 30f, 1); for (int i = 0; i < 20; i++) { RideStep(); yield return null; } yield return RawShot("first_person"); ThirdPersonView.SetMode(true);
            if (cc != null) cc.enabled = true; if (fpc != null) fpc.enabled = true; AnimalRide.Instance.Dismount(); Pace(1f / 60f, 1000);
            for (int i = 0; i < 2; i++) { float t0 = Time.time; while (Time.time - t0 < 0.4f) yield return null; OnDemandRender(); RideLook(h.position + h.rotation * new Vector3(-3.4f, 1.7f, 2.4f), h.position + Vector3.up * 1.2f, 48f); yield return RawShot("getting_off_" + (i + 1)); }
            yield return Game(1f); Expect(!AnimalRide.Riding && (AnimalRide.Rig == null || AnimalRide.Rig.Rider == null), "still in the saddle after getting off");
        }
        rideCam.enabled = false; Destroy(rideCam.gameObject); ThirdPersonView.SetMode(false);
    }
    private void OnDemandRender() { UnityEngine.Rendering.OnDemandRendering.renderFrameInterval = 1; }
}
#endif
