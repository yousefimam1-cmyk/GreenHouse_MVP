using UnityEngine;

/// <summary>Turns a standing person to somebody for a moment (PeopleTalk.Face).</summary>
public class TurnTo : MonoBehaviour
{
    public Transform to; public float left;
    private void LateUpdate()
    {
        if (left <= 0f || to == null) return; left -= Time.deltaTime; Vector3 d = to.position - transform.position; d.y = 0f;
        if (d.sqrMagnitude > 0.01f) transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(d), 260f * Time.deltaTime);
    }
}
