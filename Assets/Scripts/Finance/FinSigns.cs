using UnityEngine;

/// <summary>Signboards of the land office, bank and greenhouse vent switches.</summary>
public static class FinSigns
{
    public static GameObject Sign(string objName, Vector3 pos, Quaternion rot, Color board, string labelKey)
    {
        var root = new GameObject(objName);
        root.layer = 7;
        root.transform.SetPositionAndRotation(Build.OnGround(pos), rot);
        var col = root.AddComponent<BoxCollider>(); col.center = new Vector3(0, 1.3f, 0); col.size = new Vector3(2.2f, 2.6f, 0.6f);
        var wood = Build.Mat(new Color(0.5f, 0.34f, 0.2f), 0.15f);
        Build.Part(PrimitiveType.Cube, root.transform, new Vector3(-0.9f, 0.75f, 0), new Vector3(0.1f, 2.1f, 0.1f), wood, "Post");
        Build.Part(PrimitiveType.Cube, root.transform, new Vector3(0.9f, 0.75f, 0), new Vector3(0.1f, 2.1f, 0.1f), wood, "Post");
        Build.Part(PrimitiveType.Cube, root.transform, new Vector3(0, 1.9f, 0), new Vector3(2.1f, 1.0f, 0.12f), Build.Mat(board, 0.3f), "Board");
        foreach (var r in root.GetComponentsInChildren<Renderer>(true)) r.gameObject.layer = 7;
        Color ink = board.r * 0.3f + board.g * 0.59f + board.b * 0.11f > 0.55f ? new Color(0.16f, 0.1f, 0.05f) : Color.white;
        SignBoard.Paint(root.transform, new Vector3(0f, 1.9f, 0f), Quaternion.identity, 2.1f, 1f, 0.12f, labelKey, ink);   // painted on both faces, clear of the posts
        return root;
    }
}
