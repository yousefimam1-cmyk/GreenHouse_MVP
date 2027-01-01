using UnityEngine;

/// <summary>
/// Getting out: the player's own camera takes over from where the vehicle camera was and glides to the eyes in 0.35 s. It
/// only lends the camera a pose for drawing; the true pose is put back before anything reads it in the next frame.
/// </summary>
[DefaultExecutionOrder(200)]
public class CameraHandover : MonoBehaviour
{
    public const float Seconds = 0.35f;
    private static CameraHandover active;
    private Camera cam;
    private Vector3 fromPos, truePos; private Quaternion fromRot, trueRot; private float fromFov, trueFov, t;
    private bool lent;

    public static bool Running => active != null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => active = null;

    public static void Begin(Camera main, Vector3 pos, Quaternion rot, float fov)
    {
        Finish();
        if (main == null || GameSettings.ReduceMotion || !main.isActiveAndEnabled || (main.transform.position - pos).sqrMagnitude > 400f) return;
        active = main.gameObject.AddComponent<CameraHandover>();
        active.cam = main; active.fromPos = pos; active.fromRot = rot; active.fromFov = fov;
    }

    public static void Finish()
    {
        if (active == null) return;
        var a = active; active = null;
        a.GiveBack();
        Destroy(a);
    }

    private void GiveBack()
    {
        if (!lent || cam == null) return;
        lent = false;
        cam.transform.localPosition = truePos; cam.transform.localRotation = trueRot; cam.fieldOfView = trueFov;
    }

    private void Update() => GiveBack();

    private void LateUpdate()
    {
        if (active != this) return;
        t += Time.unscaledDeltaTime / Seconds;
        if (t >= 1f || cam == null || !cam.isActiveAndEnabled) { Finish(); return; }
        truePos = cam.transform.localPosition; trueRot = cam.transform.localRotation; trueFov = cam.fieldOfView; lent = true;
        float k = t * t * (3f - 2f * t);
        cam.transform.SetPositionAndRotation(Vector3.Lerp(fromPos, cam.transform.position, k), Quaternion.Slerp(fromRot, cam.transform.rotation, k));
        cam.fieldOfView = Mathf.Lerp(fromFov, trueFov, k);
    }

    private void OnDisable() { GiveBack(); if (active == this) active = null; }
}
