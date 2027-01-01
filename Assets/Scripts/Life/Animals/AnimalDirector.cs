using UnityEngine;

/// <summary>One Update for every animal body, with the camera looked up once.</summary>
[MazraaSystem(67)]
[DefaultExecutionOrder(100)]   // after whoever moves the animals (AnimalRide), before the rider and the reins (RideRig)
public class AnimalDirector : MonoBehaviour
{
    /// <summary>Distance multiplier (graphics settings and mobile can lower it).</summary>
    public static float Detail = 1f;
    private Transform eye; private float eyeTimer; private int frame;

    private void LateUpdate()
    {
        if ((eyeTimer -= Time.unscaledDeltaTime) <= 0f || eye == null) { eyeTimer = 1f; var c = Camera.main; eye = c != null ? c.transform : CozyFx.Player; }
        float dt = Time.deltaTime; if (eye == null || dt <= 0f) return;
        frame++; Vector3 e = eye.position;
        for (int i = AnimalBody.All.Count - 1; i >= 0; i--) { var b = AnimalBody.All[i]; if (b == null) { AnimalBody.All.RemoveAt(i); continue; } b.Run(dt, e, frame + i); }
    }
}
