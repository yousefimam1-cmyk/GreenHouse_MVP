using UnityEngine;

/// <summary>Frees a mesh made at run time together with its object (streamed chunks).</summary>
public class MeshOwner : MonoBehaviour
{
    public Mesh mesh;
    private void OnDestroy() { if (mesh != null) Destroy(mesh); }
}
