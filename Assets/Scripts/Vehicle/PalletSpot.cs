using UnityEngine;

/// <summary>A pallet standing on the ground: E carries its goods back to the store.</summary>
public class PalletSpot : Interactable
{
    private PalletYard.Pallet pallet;

    public static GameObject Create(PalletYard.Pallet p)
    {
        var go = new GameObject("Pallet"); go.layer = 7;
        var wood = Build.Mat(new Color(0.62f, 0.45f, 0.26f), 0.1f); var sack = Build.Mat(new Color(0.82f, 0.74f, 0.55f), 0.05f); var band = Build.Mat(new Color(0.2f, 0.35f, 0.55f), 0.2f);
        for (int i = -1; i <= 1; i++) Part(go.transform, new Vector3(i * 0.48f, 0.05f, 0f), new Vector3(0.12f, 0.1f, 1f), wood);
        for (int i = -2; i <= 2; i++) Part(go.transform, new Vector3(0f, 0.125f, i * 0.22f), new Vector3(1.15f, 0.04f, 0.17f), wood);
        int layers = p.kg > 180f ? 3 : p.kg > 90f ? 2 : 1;
        for (int y = 0; y < layers; y++)
            for (int k = 0; k < 2; k++) Part(go.transform, new Vector3(-0.27f + k * 0.54f, 0.25f + y * 0.21f, 0f), new Vector3(0.52f, 0.2f, 0.94f), sack);
        Part(go.transform, new Vector3(0f, 0.15f + layers * 0.105f, 0f), new Vector3(1.09f, layers * 0.21f, 0.08f), band);
        var box = go.AddComponent<BoxCollider>();
        box.isTrigger = true;   // looked at, never a wall for wheels
        box.center = new Vector3(0f, 0.45f, 0f); box.size = new Vector3(1.15f, 0.9f, 1f);
        go.AddComponent<PalletSpot>().pallet = p;
        return go;
    }

    private static void Part(Transform t, Vector3 at, Vector3 size, Material m)
    {
        var o = Build.Part(PrimitiveType.Cube, t, at, size, m, "Part"); o.layer = 7;
        var c = o.GetComponent<Collider>(); if (c != null) Destroy(c);
    }

    public override string InteractionPrompt => pallet == null || pallet.carried ? "" : Loc.Display(FcText.R("[E] Put back in the store") + ": " + PalletYard.Label(pallet));
    public override void Interact()
    {
        base.Interact();
        if (pallet != null && !pallet.carried && PalletYard.Instance != null) NetActions.Do("pallet.store", PalletYard.Instance.All.IndexOf(pallet).ToString());
    }
}
