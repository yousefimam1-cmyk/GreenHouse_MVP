using UnityEngine;

/// <summary>The mud-and-wood gate of a basin: E opens it to fill, lets the water out, or shuts it; the board slides and the feeding ditch shows water.</summary>
public class FieldGate : Interactable
{
    private FarmField field;
    private Transform board, ditch;

    public static void Create(FarmField f, Transform root)
    {
        var go = new GameObject("Gate");
        go.transform.SetParent(root, false);
        go.transform.localPosition = new Vector3(0f, 0f, -f.depth * 0.5f - 0.3f);
        go.layer = 7;
        var wood = Build.Mat(new Color(0.4f, 0.28f, 0.17f), 0.1f); var earth = Build.Mat(new Color(0.42f, 0.33f, 0.22f), 0.05f);
        for (int s = -1; s <= 1; s += 2)
        {
            Part(go.transform, new Vector3(0.42f * s, 0.4f, 0f), new Vector3(0.1f, 0.8f, 0.1f), wood, "Post");
            Part(go.transform, new Vector3(0.62f * s, 0.1f, -1.4f), new Vector3(0.35f, 0.24f, 2.6f), earth, "Ditch bank");
        }
        Part(go.transform, new Vector3(0f, 0.78f, 0f), new Vector3(0.95f, 0.08f, 0.1f), wood, "Beam");
        var b = Part(go.transform, new Vector3(0f, 0.25f, 0f), new Vector3(0.74f, 0.42f, 0.05f), wood, "Board");
        var look = WaterLook.PuddleMaterial();
        var w = Part(go.transform, new Vector3(0f, 0.09f, -1.35f), new Vector3(0.85f, 0.01f, 2.6f), look != null ? look : Build.Mat(new Color(0.2f, 0.3f, 0.3f), 0.92f), "Ditch water");
        var box = go.AddComponent<BoxCollider>();
        box.isTrigger = true; box.center = new Vector3(0f, 0.45f, 0f); box.size = new Vector3(1.2f, 1f, 0.7f);
        var g = go.AddComponent<FieldGate>();
        g.field = f; g.board = b; g.ditch = w;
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

    /// <summary>What E does now: 1 fill, 2 drain, 0 shut.</summary>
    public static int NextGate(FarmField f)
    {
        if (f.gate != 0) return 0;
        if (Paddies.DepthCm(f) < 1f) return 1;
        return FarmSim.Look(f).RipeShare > 0.3f || Paddies.DepthCm(f) > Paddies.TargetCm(FcData.CurrentRegion.capacityMm) * 0.6f ? 2 : 1;
    }

    public override string InteractionPrompt
    {
        get
        {
            if (field == null) return "";
            int n = NextGate(field);
            return Loc.Display((n == 1 ? FcText.R("[E] Open the gate: fill the basin") : n == 2 ? FcText.R("[E] Let the water out") : FcText.R("[E] Close the gate")) + "\n" + FcText.R("Basin") + " " + Paddies.DepthCm(field).ToString("F1") + " " + FcText.R("cm"));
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
