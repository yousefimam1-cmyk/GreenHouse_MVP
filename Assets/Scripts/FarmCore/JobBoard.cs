using UnityEngine;

/// <summary>The board at the loading bay: today's field jobs, and machines and land for lease (opens that shop page).</summary>
public class JobBoard : Interactable
{
    private static JobBoard one;

    public static void Ensure()
    {
        if (one != null || DeliveryZone.LoadingBay == null) return;
        var bay = DeliveryZone.LoadingBay.transform;
        var go = new GameObject("Job board");
        go.layer = 7;
        go.transform.SetPositionAndRotation(global::Build.OnGround(bay.position + bay.right * (DeliveryZone.LoadingBay.radius + 2.2f)), bay.rotation);
        var wood = global::Build.Mat(new Color(0.42f, 0.29f, 0.17f), 0.1f); var paper = global::Build.Mat(new Color(0.9f, 0.86f, 0.74f), 0.05f);
        global::Build.Part(PrimitiveType.Cube, go.transform, new Vector3(-0.75f, 0.9f, 0f), new Vector3(0.09f, 1.8f, 0.09f), wood, "Post");
        global::Build.Part(PrimitiveType.Cube, go.transform, new Vector3(0.75f, 0.9f, 0f), new Vector3(0.09f, 1.8f, 0.09f), wood, "Post");
        global::Build.Part(PrimitiveType.Cube, go.transform, new Vector3(0f, 1.35f, 0f), new Vector3(1.6f, 0.95f, 0.05f), wood, "Panel");
        for (int i = 0; i < 3; i++) global::Build.Part(PrimitiveType.Cube, go.transform, new Vector3(-0.48f + i * 0.48f, 1.35f, 0f), new Vector3(0.38f, 0.55f, 0.07f), paper, "Note");
        foreach (var r in go.GetComponentsInChildren<Renderer>(true)) r.gameObject.layer = 7;
        var box = go.AddComponent<BoxCollider>();
        box.center = new Vector3(0f, 1f, 0f); box.size = new Vector3(1.7f, 2f, 0.3f);
        one = go.AddComponent<JobBoard>();
    }

    protected virtual void OnDestroy() { if (one == this) one = null; }

    public override string InteractionPrompt => Loc.Display(FcText.R("[E] Job board") + "\n" + FieldJobs.Line());

    public override void Interact()
    {
        base.Interact();
        if (ShopUI.Instance == null) return;
        ShopUI.Instance.Open();
        ShopUI.Instance.OpenCategory(FieldJobs.Category);
    }
}
