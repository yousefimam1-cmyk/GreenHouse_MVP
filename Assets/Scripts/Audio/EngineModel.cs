using UnityEngine;

/// <summary>How a class of machine sounds: its rev range (what the loops were made at) and its extra layers.</summary>
public class EngineClass
{
    public string id;
    public float idle, top;                      // rpm
    public float whine, fan, panels, volume = 1f;
    public bool diesel, open, truck;             // open: no cab around the driver (tuk-tuk, motorbike)

    private static readonly EngineClass[] All =
    {
        new EngineClass { id = "tractor", idle = 800f, top = 2200f, whine = 0.30f, fan = 0.35f, diesel = true },
        new EngineClass { id = "pickup", idle = 780f, top = 3900f, whine = 0.10f, fan = 0.12f, diesel = true, volume = 0.85f },
        new EngineClass { id = "petrol", idle = 820f, top = 5200f, whine = 0.06f, fan = 0.06f, volume = 0.7f },
        new EngineClass { id = "truck", idle = 600f, top = 2100f, whine = 0.28f, fan = 0.35f, diesel = true, truck = true },
        new EngineClass { id = "small", idle = 1400f, top = 5000f, panels = 0.45f, open = true, volume = 0.8f },
        new EngineClass { id = "bike", idle = 1300f, top = 6500f, open = true, volume = 0.8f },
        new EngineClass { id = "combine", idle = 900f, top = 2100f, whine = 0.2f, fan = 0.4f, diesel = true, volume = 0.85f },
    };
    public static readonly string[] Ids = { "tractor", "pickup", "petrol", "truck", "small", "bike", "combine" };

    public static EngineClass Get(string id) { foreach (var c in All) if (c.id == id) return c; return All[2]; }

    /// <summary>The class of a vehicle from the catalogue (kind first, then its engine).</summary>
    public static EngineClass Of(VehicleDef d)
    {
        if (d == null) return Get("pickup");
        switch (d.kind)
        {
            case "combine": return Get("combine");
            case "tractor": return Get("tractor");
            case "bike": return Get("bike");
            case "tuktuk": return Get("small");
            case "truck": case "bus": return Get("truck");
        }
        return d.engineSound == "tractor" ? Get("tractor") : d.engineSound == "diesel" ? Get("pickup") : d.engineSound == "small" ? Get("small") : Get("petrol");
    }

    public static EngineClass Of(Vehicle v) => v is Tractor ? Get("tractor") : v is CombineVehicle ? Get("combine") : Of(v.Def);
}

/// <summary>
/// Mix of the seven engine loops (idle, then low / mid / high with and without load) for some revs and load. Between two rev
/// points the neighbours cross-fade at equal power; every loop is re-pitched only by the little that is missing. Pure maths.
/// </summary>
public class EngineMix
{
    public static readonly string[] Loops = { "idle", "low_off", "low_on", "mid_off", "mid_on", "high_off", "high_on" };

    public readonly float[] gain = new float[7], pitch = new float[7];
    public float Rpm { get; private set; }
    public float Load { get; private set; }
    private bool warm;

    public void Reset() { warm = false; }

    /// <summary>rev01: 0 idle .. 1 top. Revs follow in about 0.15 s, load in 0.25 s.</summary>
    public void Step(EngineClass c, float rev01, float load, float dt)
    {
        float rpm = Mathf.Lerp(c.idle, c.top, Mathf.Clamp01(rev01));
        if (!warm) { warm = true; Rpm = rpm; Load = load; }
        Rpm += (rpm - Rpm) * (1f - Mathf.Exp(-dt / 0.15f));
        Load += (Mathf.Clamp01(load) - Load) * (1f - Mathf.Exp(-dt / 0.25f));
        int k = Rpm < Point(c, 1) ? 0 : Rpm < Point(c, 2) ? 1 : 2;
        float t = Mathf.Clamp01((Rpm - Point(c, k)) / (Point(c, k + 1) - Point(c, k)));
        float on = Load * Load * (3f - 2f * Load), off = 1f - on;
        for (int i = 0; i < 7; i++) gain[i] = 0f;
        Put(k, Mathf.Cos(t * Mathf.PI * 0.5f), on, off);
        Put(k + 1, Mathf.Sin(t * Mathf.PI * 0.5f), on, off);
        for (int i = 0; i < 7; i++) pitch[i] = Mathf.Clamp(Rpm / RpmOf(c, i), 0.5f, 2f);
    }

    private void Put(int point, float g, float on, float off)
    {
        if (point == 0) { gain[0] = g; return; }
        gain[point * 2 - 1] = g * Mathf.Sqrt(off);
        gain[point * 2] = g * Mathf.Sqrt(on);
    }

    /// <summary>The rpm a loop was made at.</summary>
    public static float RpmOf(EngineClass c, int loop) => Point(c, (loop + 1) / 2);
    /// <summary>Idle, low, mid, high: steps of equal ratio (as in Tools/audio/machines.py), so no loop is pitched far.</summary>
    private static float Point(EngineClass c, int k) => c.idle * Mathf.Pow(c.top / c.idle, k / 3f);
}
