using UnityEngine;

/// <summary>The stand beside the silo where pallets are stacked.</summary>
public class PalletStand : Interactable
{
    public static PalletStand Create(Vector3 at, float yaw)
    {
        var go = new GameObject("Pallet stand"); go.layer = 7;
        go.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
        var post = Build.Mat(new Color(0.35f, 0.24f, 0.14f), 0.1f); var board = Build.Mat(new Color(0.85f, 0.62f, 0.15f), 0.2f);
        foreach (var piece in new[] { Build.Part(PrimitiveType.Cube, go.transform, new Vector3(0f, 0.55f, 0f), new Vector3(0.1f, 1.1f, 0.1f), post, "Post"), Build.Part(PrimitiveType.Cube, go.transform, new Vector3(0f, 1.15f, 0f), new Vector3(0.75f, 0.45f, 0.06f), board, "Board") })
        { piece.layer = 7; var c = piece.GetComponent<Collider>(); if (c != null) Destroy(c); }
        var box = go.AddComponent<BoxCollider>();
        box.isTrigger = true; box.center = new Vector3(0f, 0.8f, 0f); box.size = new Vector3(0.9f, 1.6f, 0.5f);
        return go.AddComponent<PalletStand>();
    }

    public override string InteractionPrompt
    {
        get
        {
            float kg; string good = PalletYard.NextGood(out kg);
            return Loc.Display(good == null ? FcText.R("Nothing in the store to put on a pallet") : FcText.R("[E] Stack a pallet") + ": " + GrainFlow.GoodName(good) + " " + kg.ToString("F0") + " " + FcText.R("kg"));
        }
    }
    public override void Interact() { base.Interact(); NetActions.Do("pallet.stack"); }
}
