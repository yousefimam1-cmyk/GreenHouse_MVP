using UnityEngine;

/// <summary>The mud-and-wood gate where canal, falaj or well water enters a field: E opens it, lets the water out, or shuts it; the board slides and the feeding ditch shows water.</summary>
public class FieldGate : Interactable
{
    private FarmField field;
    private Transform board, ditch;

    /// <summary>Beside the corner of the field (field space), out of the way of the machines.</summary>
    public static Vector3 Spot(FarmField f) => new Vector3(-f.width * 0.5f - 0.1f, 0f, -f.depth * 0.5f - 0.35f);

    public static void Create(FarmField f, Transform root)
    {
        var go = new GameObject("Gate");
        go.transform.SetParent(root, false);
        go.transform.localPosition = Spot(f);
        go.layer = 7;
        var wood = Build.Mat(new Color(0.4f, 0.28f, 0.17f), 0.1f); var earth = Build.Mat(new Color(0.5f, 0.36f, 0.25f), 0.02f);
        for (int s = -1; s <= 1; s += 2)
        {
            Part(go.transform, new Vector3(0.42f * s, 0.4f, 0f), new Vector3(0.1f, 0.8f, 0.1f), wood, "Post");
            Mound(go.transform, new Vector3(0.66f * s, 0.02f, -1.35f), 0.5f, 0.34f, 2.7f, earth, "Ditch bank");
        }
        Part(go.transform, new Vector3(0f, 0.78f, 0f), new Vector3(0.95f, 0.08f, 0.1f), wood, "Beam");
        var b = Part(go.transform, new Vector3(0f, 0.25f, 0f), new Vector3(0.74f, 0.42f, 0.05f), wood, "Board");
        var look = WaterLook.PuddleMaterial();
        var w = Part(go.transform, new Vector3(0f, 0.09f, -1.35f), new Vector3(0.85f, 0.01f, 2.6f), look != null ? look : Build.Mat(new Color(0.2f, 0.3f, 0.3f), 0.92f), "Ditch water");
        var frame = go.AddComponent<BoxCollider>(); frame.center = new Vector3(0f, 0.41f, 0f); frame.size = new Vector3(0.95f, 0.82f, 0.1f);   // posts, beam and board are wood: nobody walks through them
        var box = go.AddComponent<BoxCollider>();
        box.isTrigger = true; box.center = new Vector3(0f, 0.45f, 0f); box.size = new Vector3(1.2f, 1f, 0.7f);
        var g = go.AddComponent<FieldGate>();
        g.field = f; g.board = b; g.ditch = w;
    }

    /// <summary>A rounded earth bank along z, half of it in the ground (no collider: wheels roll over it).</summary>
    public static GameObject Mound(Transform t, Vector3 at, float w, float h, float len, Material m, string name)
    {
        var p = Build.Part(PrimitiveType.Capsule, t, at, new Vector3(w, len * 0.5f, h), m, name, new Vector3(90f, 0f, 0f));
        var c = p.GetComponent<Collider>(); if (c != null) Destroy(c);
        p.layer = 7;
        return p;
    }

    private static Transform Part(Transform t, Vector3 at, Vector3 size, Material m, string name)
    {
        var p = Build.Part(PrimitiveType.Cube, t, at, size, m, name);
        var c = p.GetComponent<Collider>(); if (c != null) Destroy(c);
        p.layer = 7;
        return p.transform;
    }

    private void Update()
    {
        if (field == null || board == null) return;
        float y = Mathf.MoveTowards(board.localPosition.y, field.gate == 0 ? 0.25f : 0.62f, Time.deltaTime * 0.6f);
        if (y != board.localPosition.y) board.localPosition = new Vector3(0f, y, 0f);
        bool water = field.gate != 0;
        if (ditch.gameObject.activeSelf != water) ditch.gameObject.SetActive(water);
    }

    /// <summary>What E does now: 1 let water in, 2 let it out, 0 shut.</summary>
    public static int NextGate(FarmField f)
    {
        if (f.gate != 0) return 0;
        if (!f.basin) return 1;
        float now = Paddies.DepthCm(f), want = Paddies.WantCm(f);
        if (now < 1f && want > 0.1f) return 1;
        return FarmSim.Look(f).RipeShare > 0.3f || now > want * (Paddies.Rice(f) ? 1.25f : 0.6f) ? 2 : 1;
    }

    public override string InteractionPrompt
    {
        get
        {
            if (field == null) return "";
            int n = NextGate(field);
            string s = n == 1 ? FcText.R(field.basin ? "[E] Open the gate: fill the basin" : "[E] Open the gate: water the field") : n == 2 ? FcText.R("[E] Let the water out") : FcText.R("[E] Close the gate");
            if (!field.basin) return Loc.Display(s + "\n" + FcText.R("Soil water") + " " + FcText.Pct(FarmSim.Look(field).moisture));
            s += "\n" + FcText.R("Basin") + " " + Paddies.DepthCm(field).ToString("F1") + " " + FcText.R("cm");
            if (Paddies.Rice(field)) s += " · " + FcText.R("wanted now") + " " + Paddies.WantCm(field).ToString("F0") + " " + FcText.R("cm");
            return Loc.Display(s);
        }
    }

    public override void Interact()
    {
        base.Interact();
        if (field == null) return;
        if (NetSession.IsClient) { FcText.Say(FcText.R("Only the host can do this")); return; }
        Paddies.SetGate(field, NextGate(field));
    }
}
