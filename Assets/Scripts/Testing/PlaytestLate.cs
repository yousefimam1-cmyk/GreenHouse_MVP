#if UNITY_5_3_OR_NEWER
using System;
using UnityEngine;

/// <summary>Called when everything of a frame has moved.</summary>
[DefaultExecutionOrder(30000)]
public class PlaytestLate : MonoBehaviour
{
    public Action each;
    private void LateUpdate() { if (each != null) each(); }
}
#endif
