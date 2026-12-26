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
        if (station != null) Cabinet(station.transform, root);
        return root;
    }

    // the green boards over both doors say what the house is (they are blank in the model)
    private static void Boards(Transform root)
    {
        foreach (float e in new[] { -1f, 1f })
        {
            var face = new GameObject("Board text").transform; face.SetParent(root, false); face.localPosition = new Vector3(0f, Eave + 0.55f, e * (HalfLength + 0.045f)); face.localRotation = Quaternion.Euler(0f, e < 0f ? 0f : 180f, 0f);
            var l = Build.Label(face, Vector3.zero, "Greenhouse", 1.5f, Color.white); if (l == null) continue;
            var b = l.GetComponent<Billboard>(); if (b != null) Object.Destroy(b); l.transform.localRotation = Quaternion.identity;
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
    private static void Cabinet(Transform station, Transform root)
    {
        var go = MazraaModels.Spawn("Greenhouse/ControlCabinet", station); if (go == null) return;
        Vector3 p = station.position + root.up * Vector3.Dot(root.position - station.position, root.up);
        go.transform.localScale = Inverse(station.lossyScale);
        go.transform.SetPositionAndRotation(p, station.rotation * Quaternion.Euler(0f, 90f, 0f));
    }

    private static Vector3 Inverse(Vector3 s) => new Vector3(1f / Safe(s.x), 1f / Safe(s.y), 1f / Safe(s.z));
    private static float Safe(float v) => Mathf.Abs(v) < 1e-4f ? 1f : v;
}
