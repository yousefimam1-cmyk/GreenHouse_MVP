using UnityEngine;

/// <summary>
/// Where the player stands is part of the save: loading a farm puts you back where you saved (beside the vehicle when you
/// were driving). A new farm starts looking at the farm, eyes level, not at the ground.
/// Saved: mazraa.me.x / .y / .z / .yaw (y: indoors you come back on the floor, not on the roof).
/// </summary>
[MazraaSystem(75)]
public class PlayerSpot : MonoBehaviour
{
    public static PlayerSpot Instance { get; private set; }
    private const string K = "mazraa.me.";
    private float timer = 1f; private int waited; private bool placed; private Vector3 last;

    private void Awake() => Instance = this;
    private void OnDestroy() { if (Instance == this) Instance = null; }
    private void OnEnable() { GameEvents.NewGameStarted += Forget; GameEvents.RegionChanged += OnRegion; }
    private void OnDisable() { GameEvents.NewGameStarted -= Forget; GameEvents.RegionChanged -= OnRegion; }
    private void OnRegion(string id) => Forget();
    private void Forget() { foreach (var k in new[] { "x", "y", "z", "yaw" }) SaveData.DeleteKey(K + k); placed = false; waited = 0; timer = 0.5f; }

    private void Update()
    {
        if (NetSession.IsClient) return;
        timer -= Time.unscaledDeltaTime;
        if (timer > 0f) return;
        timer = 1f;
        var p = CozyFx.Player;
        if (p == null || (OpenWorld.Instance != null && !OpenWorld.Instance.IsBuilt)) return;
        Vector3 home = CozyFx.FarmStart;   // remembered before anyone is moved
        if (!placed && FarmYard.Instance == null && waited++ < 3) return;   // the yard is built a moment after the world
        if (!placed)
        {
            placed = true;
            if (SaveData.HasKey(K + "x"))
            {
                Vector3 at = new Vector3(SaveData.GetFloat(K + "x"), SaveData.GetFloat(K + "y", 0f), SaveData.GetFloat(K + "z"));
                at = SaveData.HasKey(K + "y") ? Build.GroundNear(at) + Vector3.up * 0.1f : Build.OnGround(at, 0.1f);   // saves from before had no height
                if (OpenWorld.Instance == null || OpenWorld.Instance.HasGroundAt(at)) Place(p, at, SaveData.GetFloat(K + "yaw"));
            }
            else
            {
                Vector3 stand = p.position;
                bool story = SaveSlots.ActiveSlot > 0 && GameModes.HasStory && WorldClock.Instance != null && WorldClock.Instance.Day == 1;   // a farm the player just named
                if (story)
                {
                    stand = FarmYard.Instance != null ? Build.OnGround(FarmYard.Instance.View, 0.1f) : Gate(home);
                    if (Career.CurrentStart == Career.Start.NewFarmer) WorldClock.Instance.BeginFirstEvening();
                }
                Vector3 see = FarmFields.Instance != null && FarmFields.Instance.Fields.Count > 0 ? FarmFields.Instance.Fields[0].center : home + p.forward;
                var gm = GameManager.Instance;
                if (gm != null && gm.Greenhouses.Count > 0 && gm.Greenhouses[0] != null) see = Vector3.Lerp(see, gm.Greenhouses[0].transform.position, 0.6f);
                if (story && FarmYard.Instance != null) see = FarmYard.Instance.LookAt;   // your own gate, house and palms: the first thing you see
                see -= stand;
                Place(p, stand, Mathf.Atan2(see.x, see.z) * Mathf.Rad2Deg);
            }
            last = p.position;
            return;
        }
        var v = Vehicle.Current;
        Vector3 pos = v != null ? v.transform.position + v.transform.right * 3f : p.position;
        if ((pos - last).sqrMagnitude < 4f) return;   // standing still does not touch the save
        last = pos;
        SaveData.SetFloat(K + "x", pos.x); SaveData.SetFloat(K + "y", pos.y); SaveData.SetFloat(K + "z", pos.z);
        SaveData.SetFloat(K + "yaw", (v != null ? v.transform : p).eulerAngles.y);
    }

    // At the farm gate, or on the way to it when the gate is far: the farm lies in front of you, not under your feet.
    private static Vector3 Gate(Vector3 home)
    {
        var w = OpenWorld.Instance;
        if (w == null || !w.IsBuilt || w.Layout.FarmPoi < 0) return home;
        Vector3 d = w.Layout.Pois[w.Layout.FarmPoi].arrival - home; d.y = 0f;
        if (d.magnitude < 12f) return home;
        return FarmProps.Spot(home + d.normalized * Mathf.Min(d.magnitude, 30f), 0f, 14f, 1.2f);
    }

    private static void Place(Transform p, Vector3 at, float yaw)
    {
        var cc = p.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;
        p.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
        if (cc != null) cc.enabled = true;
        var fp = p.GetComponent<StarterAssets.FirstPersonController>()   /* there is a second one without a namespace */;
        if (fp != null) fp.LookPitch(4f);
    }
}
