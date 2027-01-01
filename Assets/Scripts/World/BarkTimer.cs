using UnityEngine;

/// <summary>Takes the line over somebody's head away when it was read (WorldBark).</summary>
public class BarkTimer : MonoBehaviour
{
    private void Update() { if (WorldBark.Done) gameObject.SetActive(false); }
}
