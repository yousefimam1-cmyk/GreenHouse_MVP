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
    public int CellsCut { get; private set; }

    private struct Part { public Transform t; public Quaternion rot; public Vector3 pos; }
    private Part feeder, reel, reelArms, auger, knife, chopper, screen, pipe, fill;
    private SpringValue header, run, pipeOut;
    private float turnReel, turnFast;
    private Vector3 last; private bool cutting;
    private float blockedAt = -10f;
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
        cutting = false; last = CutPoint;
        Alert(Loc.T(HeaderDown ? "Header down - drive slowly through ripe crop" : "Header up"));
    }

    protected override void DrivingUpdate(UnityEngine.InputSystem.Keyboard kb)
    {
        if (GameInput.Pressed(GameAction.ImplementLower)) ToggleHeader();
        Cut();
    }

    private void Cut()
    {
        cutting = false;
        var ff = FarmFields.Instance;
        Vector3 at = CutPoint, step = at - last; step.y = 0f;
        if (ff == null || !HeaderDown || !Drive.EngineOn || Speed < 0.4f) { last = at; return; }
        if (step.magnitude < 0.25f) return;
        Vector3 from = last; last = at;
        if (step.magnitude > 8f || (ff.FieldAt(at, Width) == null && ff.FieldAt(from, Width) == null)) return;
        var c = ff.Work(FieldTool.Harvester, from, at, Width, false, true);
        cutting = c.cells > 0; CellsCut += c.cells;
        if (c.blocked != null && c.cells == 0 && Time.time - blockedAt > 4f) { blockedAt = Time.time; FcText.Say(FcText.R(c.blocked)); }
    }

    protected override void Update()
    {
        base.Update();
        float dt = Time.deltaTime;
        if (Look == null || dt <= 0f || (Sleeping && run.x < 0.001f && Mathf.Abs(header.x - 1f) < 0.001f)) return;
        if (!IsDriving && HeaderDown) HeaderDown = false;
        header.Step(HeaderDown ? 0f : 1f, 3f, 1f, dt);
        var field = FarmFields.Instance;
        bool unload = IsDriving && !HeaderDown && Mathf.Abs(Speed) < 1.2f && field != null && field.Tank.kg > 0.5f;
        if (unload) { var truck = GrainFlow.Beside(this); unload = truck != null && (truck.transform.position - transform.position).sqrMagnitude < 144f; }
        pipeOut.Step(unload ? 1f : 0f, 1.8f, 1f, dt);
        run.Step(HeaderDown && Drive.EngineOn ? 1f : 0f, 2.2f, 1f, dt);
        turnReel = Mathf.Repeat(turnReel + (90f * run.x + Mathf.Max(0f, Speed) * 60f * run.x) * dt, 360f);
        turnFast = Mathf.Repeat(turnFast + 540f * run.x * dt, 360f);
        Pose();
    }

    private void Pose()
    {
        Set(feeder, Quaternion.AngleAxis(-20f * header.x, Vector3.right));
        Set(reelArms, Quaternion.AngleAxis(-8f * header.x, Vector3.right));
        Set(reel, Quaternion.AngleAxis(turnReel, Vector3.right));
        Set(pipe, Quaternion.AngleAxis(90f * pipeOut.x, Vector3.up));
        Set(auger, Quaternion.AngleAxis(turnFast, Vector3.right));
        Set(chopper, Quaternion.AngleAxis(turnFast * 2f, Vector3.right));
        Set(screen, Quaternion.AngleAxis(turnFast * 0.5f, Vector3.right));
        if (knife.t != null) knife.t.localPosition = knife.pos + new Vector3(Mathf.Sin(turnFast * Mathf.Deg2Rad * 3f) * 0.04f * run.x, 0f, 0f);
        var ff = FarmFields.Instance;
        if (fill.t != null) { float level = ff != null ? Mathf.Clamp01(ff.Tank.kg / 400f) : 0f; Vector3 s = fill.t.localScale; s.y = Mathf.Max(0.02f, level); fill.t.localScale = s; }
        if (rams != null) rams.Aim();
    }

    private static void Set(Part p, Quaternion turn) { if (p.t != null) p.t.localRotation = turn * p.rot; }
}
