using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Our own machine models on the tractor's hitch (Resources/Models/Machines): plough, seed drill, cultivator. Lifts, folds
/// and turns the parts like the real thing and rolls everything that touches the soil. The old block shapes stay for
/// implements that have no model yet. The model's root is the hitch point, 0.75 m above the ground.
/// </summary>
public class ImplementModel : MonoBehaviour
{
    public const float HitchHeight = 0.75f;
    private struct Part { public Transform t; public Quaternion rot; public Vector3 pos; }
    private readonly List<Part> rolling = new List<Part>();
    private readonly List<float> radius = new List<float>();
    private Part body, beam, wingL, wingR, markL, markR, lid;
    private SpringValue lift, turn, fold, marker;
    private float turnGoal, spin; private Vector3 last; private bool started;
    private MachineRams rams;
    private Transform model; private Vector3 glidePos; private Quaternion glideRot; private float glide = 1f;
    /// <summary>Seconds the implement takes from where it stood onto the hitch.</summary>
    public const float GlideSeconds = 0.7f;
    public bool Gliding => glide < 1f;

    public Implement Kind { get; private set; }
    public bool Lowered { get; private set; } = true;
    public bool Folded { get; private set; }
    public float Lift => lift.x;
    public float Turn => turn.x;
    public float Spin => spin;

    public static string ModelOf(Implement i) => i == Implement.Plow ? "PloughReversible" : i == Implement.Seeder ? "SeedDrill" : i == Implement.Cultivator ? "Cultivator" : null;

    /// <summary>Swap the block shapes under an implement for our model. False (and nothing changed) when there is none.</summary>
    public static bool TryDress(Implement kind, GameObject go)
    {
        string id = ModelOf(kind);
        if (id == null || go == null || go.GetComponent<ImplementModel>() != null || Resources.Load<GameObject>("Models/Machines/" + id + "/" + id) == null) return false;
        var old = new List<GameObject>();
        foreach (Transform c in go.transform) old.Add(c.gameObject);
        var m = Build.TryModel("Machines/" + id + "/" + id, go.transform, 0f, 0f);
        if (m == null) return false;
        m.transform.localPosition = Vector3.zero;
        foreach (var o in old) { o.SetActive(false); Destroy(o); }
        VehicleSkin.Dress(m, id, true, VehicleAtlas.Machines);
        foreach (var r in m.GetComponentsInChildren<Renderer>(true)) r.gameObject.layer = 7;
        var im = go.AddComponent<ImplementModel>();
        im.Kind = kind; im.Find(m.transform);
        return true;
    }

    private void Find(Transform root)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
        {
            if (VehicleSkin.LodOf(t.name) > 0) continue;
            var p = new Part { t = t, rot = t.localRotation, pos = t.localPosition };
            switch (t.name)
            {
                case "Body": if (body.t == null) body = p; break;
                case "Beam": beam = p; break;
                case "Wing_L": wingL = p; break;
                case "Wing_R": wingR = p; break;
                case "Marker_L": markL = p; break;
                case "Marker_R": markR = p; break;
                case "Lid": lid = p; break;
                case "Coulter_Down": case "Coulter_Up": case "DepthWheel": case "Roller": case "Discs_Front": case "Discs_Rear": case "PressWheels_Front": case "PressWheels_Rear": case "Wheel_L": case "Wheel_R":
                    rolling.Add(p); radius.Add(Mathf.Clamp(Mathf.Abs(transform.InverseTransformPoint(t.position).y + HitchHeight), 0.14f, 0.45f)); break;
            }
        }
        marker.Set(1f);
        model = root; rams = new MachineRams(root);
    }

    /// <summary>It was just hitched and stood at this pose (world): draw it moving from there onto the pins instead of jumping.</summary>
    public void GlideFrom(Vector3 pos, Quaternion rot)
    {
        if (model == null) return;
        glidePos = transform.InverseTransformPoint(pos); glideRot = Quaternion.Inverse(transform.rotation) * rot; glide = 0f;
        Glide(0f);
    }

    private void Glide(float dt)
    {
        glide = Mathf.Min(1f, glide + dt / GlideSeconds);
        float k = glide * glide * (3f - 2f * glide);
        model.localPosition = Vector3.Lerp(glidePos, Vector3.zero, k); model.localRotation = Quaternion.Slerp(glideRot, Quaternion.identity, k);
    }

    public void SetState(bool lowered, bool folded)
    {
        if (lowered && !Lowered && Kind == Implement.Plow) turnGoal = turnGoal > 90f ? 0f : 180f;   // the next furrow falls to the other side
        Lowered = lowered; Folded = folded;
    }

    /// <summary>Standing in the yard: down on the ground, markers up, no movement.</summary>
    public void Park() { Lowered = true; Folded = false; if (glide < 1f) Glide(GlideSeconds); }

    private void LateUpdate() => Step(Time.deltaTime);

    public void Step(float dt)
    {
        if (dt <= 0f || body.t == null) return;
        if (glide < 1f) Glide(dt);
        Vector3 here = transform.position;
        if (!started) { started = true; last = here; Pose(); }
        float move = Vector3.Dot(here - last, transform.forward);
        last = here;
        bool turning = Mathf.Abs(turnGoal - turn.x) > 25f;
        float up = Lowered && !turning ? 0f : Kind == Implement.Plow ? (turning ? 0.75f : 0.45f) : Kind == Implement.Seeder ? 0.35f : 0.42f;
        float foldGoal = Folded ? 1f : 0f, markGoal = Lowered && !Folded && Mathf.Abs(move) > 1e-4f ? 0f : Lowered && !Folded ? marker.x > 0.5f ? 1f : 0f : 1f;
        bool still = Mathf.Abs(move) < 1e-5f && Mathf.Abs(up - lift.x) < 1e-3f && Mathf.Abs(turnGoal - turn.x) < 0.05f && Mathf.Abs(foldGoal - fold.x) < 1e-3f && Mathf.Abs(markGoal - marker.x) < 1e-3f;
        if (still) return;
        lift.Step(up, 3.6f, 1f, dt);
        if (!turning || lift.x > 0.4f) turn.Step(turnGoal, 2.6f, 1f, dt);
        fold.Step(foldGoal, 2.6f, 1f, dt); marker.Step(markGoal, 3f, 1f, dt);
        if (lift.x < 0.12f) spin += move * Mathf.Rad2Deg;                        // degrees for a wheel of 1 m radius
        Pose();
    }

    private void Pose()
    {
        body.t.localPosition = body.pos + new Vector3(0f, lift.x, 0f);
        Swing(beam, -turn.x); Swing(wingL, -180f * fold.x); Swing(wingR, 180f * fold.x);
        Swing(markL, -88f * marker.x); Swing(markR, 88f);                         // one marker works at a time
        for (int i = 0; i < rolling.Count; i++) rolling[i].t.localRotation = rolling[i].rot * Quaternion.AngleAxis(Mathf.Repeat(spin / radius[i], 360f), Vector3.right);
        if (rams != null) rams.Aim();
    }

    private static void Swing(Part p, float deg) { if (p.t != null) p.t.localRotation = Quaternion.AngleAxis(deg, Vector3.forward) * p.rot; }
}
