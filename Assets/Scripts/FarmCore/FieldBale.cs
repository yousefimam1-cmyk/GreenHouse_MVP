using UnityEngine;

/// <summary>A bale lying on the field: E carries it to the farm store.</summary>
public class FieldBale : Interactable
{
    private FieldBales.Bale bale;

    public static void Create(FieldBales.Bale b)
    {
        bool big = b.kg > 120f, wrapped = b.good == "silage";
        var go = new GameObject("Bale");
        go.transform.SetPositionAndRotation(b.pos, Quaternion.Euler(0f, b.yaw, 0f));
        go.layer = 7;
        var mat = wrapped ? Build.Mat(new Color(0.88f, 0.9f, 0.88f), 0.6f) : Build.Mat(b.good == "straw" ? new Color(0.82f, 0.7f, 0.38f) : new Color(0.52f, 0.56f, 0.28f), 0.05f);
        Vector3 size = big ? new Vector3(1.2f, 0.9f, 2.2f) : new Vector3(0.45f, 0.36f, 0.9f) * Mathf.Clamp(Mathf.Pow(b.kg / 20f, 1f / 3f), 0.7f, 1.8f);
        var body = Build.Part(PrimitiveType.Cube, go.transform, new Vector3(0f, size.y * 0.5f, 0f), size, mat, "Body");
        body.layer = 7;
        var c0 = body.GetComponent<Collider>(); if (c0 != null) Destroy(c0);
        if (!wrapped)
            for (int i = -1; i <= 1; i += 2)
            {
                var twine = Build.Part(PrimitiveType.Cube, go.transform, new Vector3(size.x * 0.25f * i, size.y * 0.5f, 0f), new Vector3(0.02f, size.y * 1.02f, size.z * 1.01f), Build.Mat(new Color(0.75f, 0.3f, 0.15f), 0.2f), "Twine");
                var c1 = twine.GetComponent<Collider>(); if (c1 != null) Destroy(c1);
            }
        var box = go.AddComponent<BoxCollider>();
        box.isTrigger = true;                       // looked at and picked up, never a wall for wheels
        box.center = new Vector3(0f, size.y * 0.5f, 0f); box.size = size;
        go.AddComponent<FieldBale>().bale = b;
        b.go = go;
    }

    public override string InteractionPrompt => bale == null ? "" : Loc.Display(FcText.R("[E] Carry to the store") + ": " + GrainFlow.GoodName(bale.good) + " " + bale.kg.ToString("F0") + " " + FcText.R("kg"));
    public override void Interact() { base.Interact(); FieldBales.Fetch(bale); }
}
