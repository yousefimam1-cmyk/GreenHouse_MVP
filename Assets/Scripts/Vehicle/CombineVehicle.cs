using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The self-propelled combine: V lowers the header and starts it, then it cuts whatever ripe crop is under the header while
/// you drive slowly; the grain goes to the farm's harvest tank like the tractor's harvester. It steers with the rear wheels.
/// </summary>
public class CombineVehicle : CatalogueVehicle
{
    public const float WorkSpeed = 9f / 3.6f, Width = 3f;
    public bool HeaderDown { get; private set; }
    /// <summary>0 stopped .. 1 threshing at full speed.</summary>
    public float Running => run.x;
    /// <summary>The header is down on the ground and turns: only now it cuts (about a second after V).</summary>
    public bool HeaderReady => HeaderDown && header.x < 0.1f && run.x > 0.4f;
    public int CellsCut { get; private set; }
    /// <summary>The combine driven last: its tank can be emptied while it stands and you bring the truck.</summary>
    public static CombineVehicle Last { get; private set; }
    /// <summary>The unloading pipe is swung out: grain may run.</summary>
    public bool PipeReady => pipeOut.x > 0.9f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetLast() { Last = null; All.Clear(); }
    public static void Forget() => Last = null;
    /// <summary>Every combine on the farm.</summary>
    public static readonly List<CombineVehicle> All = new List<CombineVehicle>();
    protected override void Awake() { base.Awake(); All.Add(this); }

    private struct Part { public Transform t; public Quaternion rot; public Vector3 pos; }
    private Part feeder, reel, reelArms, auger, knife, chopper, screen, pipe, fill;
    private SpringValue header, run, pipeOut;
    private float turnReel, turnFast;
    private bool cutting; private float cutAt = -10f;
    private MachineRams rams;

    protected override float WorkSpeedLimit => HeaderDown && run.x > 0.3f ? WorkSpeed : 0f;
    protected override float DraftForce => cutting ? 6000f : 0f;

    /// <summary>Middle of the cutter bar.</summary>
    public Vector3 CutPoint => transform.TransformPoint(new Vector3(0f, -rideHeight, 4f));

    protected override void OnLook()
    {
        foreach (var t in Look.root.GetComponentsInChildren<Transform>(true))
        {
            if (VehicleSkin.LodOf(t.name) > 0) continue;
            var p = new Part { t = t, rot = t.localRotation, pos = t.localPosition };
            switch (t.name)
            {
                case "Feeder": feeder = p; break;
                case "Reel": reel = p; break;
                case "ReelArms": reelArms = p; break;
                case "HeaderAuger": auger = p; break;
                case "Knife": knife = p; break;
                case "ChopperRotor": chopper = p; break;
                case "RadiatorScreen": screen = p; break;
                case "AugerPipe": pipe = p; break;
                case "Fill": fill = p; break;
            }
        }
        rams = new MachineRams(Look.root.transform);
        header.Set(1f);
        Pose();
    }

    public void ToggleHeader()
    {
        HeaderDown = !HeaderDown;
        cutting = false; FarmTools.ResetPass(this);
        Alert(Loc.T(HeaderDown ? "Header down - drive slowly through ripe crop" : "Header up"));
    }

    protected override void DrivingUpdate(UnityEngine.InputSystem.Keyboard kb)
    {
        if (GameInput.Pressed(GameAction.ImplementLower)) ToggleHeader();
        Last = this;
        Cut();
    }

    private void Cut()
    {
        cutting = false;
        int n = FarmTools.Stroke(this, FieldTool.Harvester, CutPoint, Width, Speed, HeaderReady && Drive.EngineOn);
        cutting = n > 0 || Time.time - cutAt < 0.4f; CellsCut += n;
        if (n > 0) cutAt = Time.time;
    }

    protected override void Update()
    {
        base.Update();
        float dt = Time.deltaTime;
        var field = FarmFields.Instance;
        var bed = field != null && field.Tank.kg > 0.5f && GrainFlow.Machine() == this ? GrainFlow.Carrier(this) : null;
        bool unload = bed != null && GrainFlow.Meet(bed, this) && (!HeaderDown || GrainFlow.Alongside(bed, this));   // beside a standing truck the header comes up first; rolling side by side it goes on cutting
        Aim(unload ? bed : null, dt);
        if (dt > 0f && (unload || pipeOut.x > 0.0001f)) { pipeOut.Step(unload ? 1f : 0f, 1.8f, 1f, dt); Stream(unload && (GrainFlow.Running || NetSession.IsClient && PipeReady)); }
        if (Look == null || dt <= 0f || (Sleeping && !unload && pipeOut.x < 0.001f && run.x < 0.001f && Mathf.Abs(header.x - 1f) < 0.001f)) return;
        if (!IsDriving && HeaderDown) HeaderDown = false;
        header.Step(HeaderDown ? 0f : 1f, 4f, 1f, dt);
        run.Step(HeaderDown && Drive.EngineOn ? 1f : 0f, 2.6f, 1f, dt);
        turnReel = Mathf.Repeat(turnReel + (90f * run.x + Mathf.Max(0f, Speed) * 60f * run.x) * dt, 360f);
        turnFast = Mathf.Repeat(turnFast + 540f * run.x * dt, 360f);
        Pose();
    }

    private void Pose()
    {
        Set(feeder, Quaternion.AngleAxis(-20f * header.x, Vector3.right));
        Set(reelArms, Quaternion.AngleAxis(-8f * header.x, Vector3.right));
        Set(reel, Quaternion.AngleAxis(turnReel, Vector3.right));
        Set(pipe, Quaternion.AngleAxis(aim * pipeOut.x, Vector3.up));
        Set(auger, Quaternion.AngleAxis(turnFast, Vector3.right));
        Set(chopper, Quaternion.AngleAxis(turnFast * 2f, Vector3.right));
        Set(screen, Quaternion.AngleAxis(turnFast * 0.5f, Vector3.right));
        if (knife.t != null) knife.t.localPosition = knife.pos + new Vector3(Mathf.Sin(turnFast * Mathf.Deg2Rad * 3f) * 0.04f * run.x, 0f, 0f);
        var ff = FarmFields.Instance;
        if (fill.t != null) { float level = ff != null ? Level(ff.Tank) : 0f; Vector3 s = fill.t.localScale; s.y = Mathf.Max(0.02f, level); fill.t.localScale = s; }
        if (rams != null) rams.Aim();
    }

    /// <summary>Height of the grain in the hopper, 0..1. Its sides slope, so the first sacks already show: height goes with the root of the load.</summary>
    public static float Level(HarvestTank t) => t.kg <= 0.01f ? 0f : Mathf.Sqrt(Mathf.Clamp01(t.kg / t.capacity));

    private float aim = 90f; private Vector3 bedAt; private bool hasBed;

    /// <summary>Where grain for this vehicle goes: the middle of the bed that is nearer to the pipe (its own or the trailer's), on top of the load.</summary>
    private static Vector3 BedOf(Vehicle v, Vector3 from)
    {
        Transform own = v.cargoRoot, tow = v.Trailer != null ? v.Trailer.Bed : null; if (own == null || tow != null && (tow.position - from).sqrMagnitude < (own.position - from).sqrMagnitude) own = tow;
        return own != null ? own.position + Vector3.up * 0.25f : v.transform.TransformPoint(new Vector3(0f, 1f, -1.3f));
    }

    /// <summary>Turns the pipe (45 to 135 degrees out) so its mouth points at the bed and not at the cab of a truck that stands a little further on.</summary>
    private void Aim(Vehicle truck, float dt)
    {
        hasBed = truck != null; if (!hasBed) return;
        var mouth = Look != null ? Look.Anchor("Unload") : null; Vector3 pivot = pipe.t != null ? pipe.t.position : transform.TransformPoint(new Vector3(-1.2f, 2.6f, -0.9f)); bedAt = BedOf(truck, mouth != null ? mouth.position : pivot);
        if (mouth == null || pipe.t == null || pipeOut.x < 0.5f) return;
        Vector3 up = transform.up, now = Vector3.ProjectOnPlane(mouth.position - pivot, up), want = Vector3.ProjectOnPlane(bedAt - pivot, up); if (now.sqrMagnitude < 0.01f || want.sqrMagnitude < 0.01f) return;
        float to = Mathf.Clamp(aim * pipeOut.x + Vector3.SignedAngle(now, want, up), 45f, 135f); aim = Mathf.MoveTowards(aim, to, dt * 40f);
    }

    private Transform stream;

    /// <summary>The grain running from the pipe's mouth into the bed.</summary>
    private void Stream(bool on)
    {
        if (stream == null)
        {
            if (!on) return;
            var go = Build.Part(PrimitiveType.Cylinder, null, Vector3.zero, Vector3.one, Build.Mat(new Color(0.85f, 0.69f, 0.35f), 0.05f), "Grain stream");
            var c = go.GetComponent<Collider>(); if (c != null) Destroy(c);
            go.layer = gameObject.layer;
            stream = go.transform;
        }
        if (stream.gameObject.activeSelf != on) stream.gameObject.SetActive(on);
        if (!on) return;
        var mouth = Look != null ? Look.Anchor("Unload") : null;
        Vector3 top = mouth != null ? mouth.position : transform.TransformPoint(new Vector3(-4.3f, 2.6f - rideHeight, -0.9f));
        // out of the mouth and into the bed; the hose at the end of the pipe throws it the last bit when the bed is not right below
        Vector3 end = hasBed ? bedAt : new Vector3(top.x, Build.GroundY(top) + 1.1f, top.z), run = end - top; if (run.y > -0.3f) run.y = -0.3f; float drop = run.magnitude, w = 0.17f + 0.03f * Mathf.Sin(Time.time * 31f);
        stream.SetPositionAndRotation(top + run * 0.5f, Quaternion.FromToRotation(Vector3.down, run));
        stream.localScale = new Vector3(w, drop * 0.5f, w);
    }

    protected override void OnDestroy() { All.Remove(this); if (stream != null) Destroy(stream.gameObject); if (Last == this) Last = null; base.OnDestroy(); }

    private static void Set(Part p, Quaternion turn) { if (p.t != null) p.t.localRotation = turn * p.rot; }
}
