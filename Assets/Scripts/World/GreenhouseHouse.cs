using UnityEngine;

/// <summary>
/// The farm greenhouse as you see and touch it: our own model (Tools/blender/build_greenhouse.py) with box colliders for
/// walls, framed ends and roof, and the control cabinet on the station. The scene keeps only the working parts (manager,
/// beds, station with its trigger boxes), so names, saves, co-op ids and distances are those of before.
/// </summary>
public static class GreenhouseHouse
{
    public const string Name = "House";
    /// <summary>The beds' ground in the greenhouse object's own space (the scene object hangs above the ground).</summary>
    public const float GroundY = -0.605f;
    /// <summary>Half width, half length, eave height and rise of the arch, in metres (as in the Blender script).</summary>
    public const float BoardY = 3.55f;
    public const float HalfWidth = 3.66f, HalfLength = 8.75f, Eave = 3f, Rise = 1.95f, HalfDoor = 1.95f;

    public static Transform Of(GreenhouseManager g) => g == null ? null : g.transform.Find(Name);

    /// <summary>Puts the house round the beds; safe to call twice. Nothing happens when the model is not in the build.</summary>
    public static Transform Raise(GreenhouseManager g)
    {
        if (g == null) return null;
        var was = Of(g); if (was != null) return was;
        if (!MazraaModels.Has("Greenhouse/Greenhouse")) { Debug.LogWarning("[GreenhouseHouse] model missing"); return null; }
        var root = new GameObject(Name).transform; root.SetParent(g.transform, false);
        root.localPosition = new Vector3(0f, GroundY, 0f); root.localScale = Inverse(g.transform.lossyScale);   // real metres
        var house = MazraaModels.Spawn("Greenhouse/Greenhouse", root); if (house != null) WorldSolids.Fit(house.transform, "Greenhouse/Greenhouse", Vector3.zero);
        if (house != null)
            foreach (var r in house.GetComponentsInChildren<MeshRenderer>(true))
                if (r.name.Contains("Sheet")) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;   // the sun comes in
        Walls(root); Boards(root);
        var station = g.GetComponentInChildren<ControllStation>();
        if (station != null) Screen(station.transform, root);
        return root;
    }

    // the green boards over both doors say what the house is (they are blank in the model)
    private static void Boards(Transform root)
    {
        foreach (float e in new[] { -1f, 1f })
        {
            // the blank board of the model: 1.1 x 0.34 m, its bottom at the eave + 0.38, its face 8.785 m from the middle
            SignBoard.Paint(root, new Vector3(0f, BoardY, e * (HalfLength + 0.02f)), Quaternion.Euler(0f, e < 0f ? 0f : 180f, 0f), 1.1f, 0.34f, 0.03f, "Greenhouse", Color.white, false);
        }
    }

    private static void Walls(Transform root)
    {
        const float wall = 0.4f;
        foreach (float s in new[] { -1f, 1f })
        {
            // a hand's width outside the sheets, so that nobody walks with his eyes in them
            Box(root, "Long wall", new Vector3(s * (HalfWidth + 0.15f), Eave * 0.5f, 0f), new Vector3(wall, Eave, HalfLength * 2f), 0f);
            foreach (float e in new[] { -1f, 1f })
                Box(root, "End wall", new Vector3(s * (HalfWidth + HalfDoor) * 0.5f, Eave * 0.5f, e * (HalfLength - 0.03f)), new Vector3(HalfWidth - HalfDoor, Eave, 0.24f), 0f);
            Box(root, "Gable", new Vector3(0f, Eave + 0.7f, s * (HalfLength - 0.03f)), new Vector3(HalfWidth * 1.5f, 1.7f, 0.12f), 0f);
        }
        for (int k = 0; k < 6; k++)
        {
            Vector3 a = Arch(k / 6f), b = Arch((k + 1) / 6f), d = b - a;
            Box(root, "Roof", new Vector3((a.x + b.x) * 0.5f, (a.y + b.y) * 0.5f, 0f), new Vector3(d.magnitude, 0.1f, HalfLength * 2f), Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
        }
    }

    /// <summary>Roof line from the left eave (0) over the ridge to the right eave (1).</summary>
    private static Vector3 Arch(float t) => new Vector3(-HalfWidth * Mathf.Cos(t * Mathf.PI), Eave + Rise * Mathf.Sin(t * Mathf.PI), 0f);

    private static void Box(Transform root, string name, Vector3 at, Vector3 size, float roll)
    {
        // Ignore Raycast layer: solid for people and machines, but paths and props look for the ground and must not land on the roof
        var go = new GameObject(name) { layer = DesertProps.PropLayer }; go.transform.SetParent(root, false);
        go.transform.localPosition = at; go.transform.localRotation = Quaternion.Euler(0f, 0f, roll);
        go.AddComponent<BoxCollider>().size = size;
    }

    // the cabinet is a child of the station, so the station's highlight reaches it; its front looks across the house
    // the old monitor is gone: a slim touch screen on a post stands where it was, and E there opens it
    private static void Screen(Transform station, Transform root)
    {
        foreach (var r in station.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
        var at = new GameObject("Touch screen").transform; at.SetParent(station, false);
        at.localScale = Inverse(station.lossyScale);
        at.SetPositionAndRotation(station.position + root.up * Vector3.Dot(root.position - station.position, root.up), station.rotation * Quaternion.Euler(0f, 90f, 0f));
        var dark = Build.Mat(new Color(0.07f, 0.08f, 0.09f), 0.8f, 0.4f);
        Piece(at, "Foot", new Vector3(0f, 0.02f, 0f), new Vector3(0.4f, 0.04f, 0.3f), dark);
        Piece(at, "Post", new Vector3(0f, 0.6f, 0f), new Vector3(0.07f, 1.16f, 0.05f), dark);
        Piece(at, "Frame", new Vector3(0f, 1.35f, 0f), new Vector3(0.72f, 0.46f, 0.04f), dark);
        var glow = Build.Mat(new Color(0.1f, 0.45f, 0.35f), 0.7f, 0f, new Color(0.08f, 0.5f, 0.36f));
        var dot = Build.Mat(new Color(1f, 0.8f, 0.2f), 0.5f, 0f, new Color(1.4f, 1f, 0.2f));
        foreach (float f in new[] { -1f, 1f })   // readable from both sides
        {
            Piece(at, "Glass", new Vector3(0f, 1.35f, f * 0.022f), new Vector3(0.68f, 0.42f, 0.004f), glow);
            for (int i = 0; i < 5; i++) Piece(at, "Icon", new Vector3((i - 2) * 0.12f, 1.28f, f * 0.026f), new Vector3(0.085f, 0.085f, 0.003f), dot);
        }
        Build.Label(at, new Vector3(0f, 1.72f, 0f), "Smart house", 1.1f, Color.white);
    }

    private static void Piece(Transform parent, string name, Vector3 at, Vector3 size, Material m)
    {
        var g = Build.Part(PrimitiveType.Cube, parent, at, size, m, name);
        var c = g.GetComponent<Collider>(); if (c != null) Object.Destroy(c);
    }

    private static Vector3 Inverse(Vector3 s) => new Vector3(1f / Safe(s.x), 1f / Safe(s.y), 1f / Safe(s.z));
    private static float Safe(float v) => Mathf.Abs(v) < 1e-4f ? 1f : v;
}
