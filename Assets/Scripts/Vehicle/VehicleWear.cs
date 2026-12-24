using UnityEngine;

/// <summary>
/// How dirty a farm vehicle is: dust from sand and tracks, mud from wet fields, rust with engine wear; rain and the workshop
/// wash it. Saved per vehicle. Shown through VehicleAtlas (own models only) and, for whatever hangs on the tractor, on the
/// shared machine atlas.
/// </summary>
public class VehicleWear : MonoBehaviour
{
    public const string DustKey = "mazraa.dust.", MudKey = "mazraa.mud.";
    public float Dust { get; private set; }
    public float Mud { get; private set; }
    private Vehicle v;
    private float timer, saved;
    private int paint = -1;

    public static VehicleWear Of(Vehicle vehicle)
    {
        var w = vehicle.GetComponent<VehicleWear>();
        if (w != null) return w;
        w = vehicle.gameObject.AddComponent<VehicleWear>();
        w.v = vehicle;
        w.Dust = SaveData.GetFloat(DustKey + vehicle.Id, vehicle.Def != null && !vehicle.Def.sale ? 0.35f : 0f);
        w.Mud = SaveData.GetFloat(MudKey + vehicle.Id, 0f);
        w.Show();
        return w;
    }

    private void Update()
    {
        if (v == null || (timer += Time.deltaTime) < 0.5f) return;
        float dt = timer; timer = 0f;
        if (v.Look != null && v.Look.atlas != null) v.Look.atlas.Check();
        if (v.Sleeping && !DriveSurfaces.Raining) return;
        Tick(Mathf.Abs(v.Speed) * dt, dt, v.SurfaceNow, v.SurfaceWet, DriveSurfaces.Raining, v.AtWorkshop);
        Show();
        if (Mathf.Abs(Dust + Mud - saved) > 0.05f) { saved = Dust + Mud; SaveData.SetFloat(DustKey + v.Id, Dust); SaveData.SetFloat(MudKey + v.Id, Mud); }
    }

    /// <summary>Metres driven and seconds passed on a surface (public for tests).</summary>
    public void Tick(float metres, float seconds, DriveSurface s, bool wet, bool rain, bool wash)
    {
        bool soil = s == DriveSurface.Field || s == DriveSurface.WetField;
        if (s != DriveSurface.Asphalt)
        {
            if (wet && (soil || s == DriveSurface.DirtRoad)) Mud = Mathf.Clamp01(Mud + metres / (soil ? 450f : 1500f));
            else if (!wet) Dust = Mathf.Clamp01(Dust + metres / (s == DriveSurface.DirtRoad ? 3500f : 2200f));
        }
        else Mud = Mathf.Max(0f, Mud - metres / 4000f);                           // drops off on the road
        if (rain) { Dust = Mathf.Max(0f, Dust - seconds / 90f); if (!soil) Mud = Mathf.Max(0f, Mud - seconds / 240f); }
        if (wash) { Dust = Mathf.Max(0f, Dust - seconds / 6f); Mud = Mathf.Max(0f, Mud - seconds / 6f); }
    }

    public void Wash() { Dust = Mud = 0f; Show(); }

    private void Show()
    {
        if (v is Tractor t && t.ActiveImplement != Implement.None && VehicleAtlas.Machines != null) VehicleAtlas.Machines.Set(Dust, Mud, 0.15f);
        var a = v.Look != null ? v.Look.atlas : null;
        if (a == null) return;
        int p = VehicleConfig.Paint(v.Id);
        if (p != paint) { paint = p; a.SetPaint(p == 0 ? (v.Def != null ? v.Def.Paint : null) : VehicleConfig.PaintColors[p]); }
        a.Set(Dust, Mud, Mathf.Clamp01(v.Drive.EngineWear * 1.1f));
    }

    public void Refresh() { Show(); }

    private void OnDestroy() { if (v != null && v.Look != null && v.Look.atlas != null) v.Look.atlas.Release(); }
}
