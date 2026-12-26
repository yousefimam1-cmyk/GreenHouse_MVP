using UnityEngine;

/// <summary>Sprayer booms: out while the machine works on the tractor, up against the frame when it is folded or parked.</summary>
public class FoldingBooms : MonoBehaviour
{
    public Transform left, right, leftTip, rightTip; private float fold = 1f; private ParkedImplement parked;
    private void Start() => Pose();
    private void LateUpdate()
    {
        if (parked == null) parked = GetComponent<ParkedImplement>(); var t = Tractor.Instance;
        bool away = parked != null && parked.Parked || t == null || t.ActiveImplement != Implement.Sprayer || t.ImplementFolded || !t.ImplementLowered; float goal = away ? 1f : 0f;
        if (Mathf.Abs(fold - goal) < 1e-3f) return; fold = Mathf.MoveTowards(fold, goal, Time.deltaTime * 0.6f); Pose();
    }
    private void Pose() { if (leftTip != null) { leftTip.localRotation = Quaternion.Euler(0f, 174f * fold, 0f); rightTip.localRotation = Quaternion.Euler(0f, -174f * fold, 0f); } float a = 82f * (fold * fold * (3f - 2f * fold)); if (left != null) left.localRotation = Quaternion.Euler(0f, 0f, -a); if (right != null) right.localRotation = Quaternion.Euler(0f, 0f, a); }
}
