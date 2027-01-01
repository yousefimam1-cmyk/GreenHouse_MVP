using UnityEngine;

/// <summary>Life in a face near the camera: blinking, eyes and head that follow the player, small glances, a smile for whoever comes close, a mouth that moves while talking.</summary>
[DefaultExecutionOrder(60)]
public class PersonFace : MonoBehaviour
{
    public const float Notice = 4.5f, MaxYaw = 62f, MaxPitch = 22f;
    private PersonBody body; private Transform neck, head;
    private float blink = 2f, glance, glanceYaw, yaw, pitch, smile, mouth, until, nod; private readonly float[] shown = { -1f, -1f, -1f, -1f };
    private Quaternion neckOut, headOut, neckIn, headIn; private bool had;
    /// <summary>Degrees the head is turned away from the clip (tests).</summary>
    public float Yaw => yaw;

    public void Setup(PersonBody b) { body = b; neck = b.Bone("Neck"); head = b.Bone("Head"); blink = 0.5f + (Mathf.Abs(GetInstanceID()) % 40) * 0.1f; }

    /// <summary>The mouth moves for this long (a greeting, a line of dialogue).</summary>
    public void Speak(float seconds) => until = Mathf.Max(until, Time.time + seconds);
    public static void Speak(GameObject who, float seconds) { var b = People.BodyOf(who); var f = b != null ? b.GetComponent<PersonFace>() : null; if (f != null) f.Speak(seconds); }

    private void LateUpdate()
    {
        if (body == null || neck == null || head == null) return;
        var skin = body.Skin(0);
        if (skin == null || !skin.isVisible) return;   // the finest level is only on screen close to the camera
        float dt = Time.deltaTime; if (dt <= 0f) return;
        Vector3 to = Vector3.zero; bool see = false; var you = CozyFx.Player; string clip = body.Current;
        bool free = clip == null || !clip.StartsWith("work-") && clip != "kneel-work";
        if (you != null && free && !you.IsChildOf(transform) && !transform.IsChildOf(you))
        {
            to = transform.InverseTransformPoint(you.position + Vector3.up * 1.6f) - new Vector3(0f, body.Data.height * 0.92f, 0f); float flat = Mathf.Sqrt(to.x * to.x + to.z * to.z);
            see = flat < Notice && flat > 0.3f && Mathf.Abs(Mathf.Atan2(to.x, to.z)) * Mathf.Rad2Deg < 105f;
        }
        if ((glance -= dt) < 0f) { glance = Random.Range(2.5f, 6f); glanceYaw = Random.value < 0.5f ? 0f : Random.Range(-24f, 24f); }
        float wy = see ? Mathf.Clamp(Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, -MaxYaw, MaxYaw) : free ? glanceYaw : 0f, wp = see ? Mathf.Clamp(-Mathf.Atan2(to.y, Mathf.Sqrt(to.x * to.x + to.z * to.z)) * Mathf.Rad2Deg, -MaxPitch, MaxPitch) : 0f;
        float k = 1f - Mathf.Exp(-dt * (see ? 5f : 2.5f)); yaw += (wy - yaw) * k; pitch += (wp - pitch) * k;
        // the clip writes the bones every frame it runs; when it did not, start from what it wrote last
        Quaternion n0 = had && Quaternion.Angle(neck.localRotation, neckOut) < 0.02f ? neckIn : neck.localRotation, h0 = had && Quaternion.Angle(head.localRotation, headOut) < 0.02f ? headIn : head.localRotation;
        neckIn = n0; headIn = h0; neck.localRotation = n0; head.localRotation = h0;
        Vector3 up = transform.up, side = transform.right;
        neck.rotation = Quaternion.AngleAxis(yaw * 0.4f, up) * neck.rotation;
        head.rotation = Quaternion.AngleAxis(yaw * 0.6f, up) * Quaternion.AngleAxis(pitch, Quaternion.AngleAxis(yaw, up) * side) * head.rotation;
        neckOut = neck.localRotation; headOut = head.localRotation; had = true;

        if (skin.sharedMesh == null || skin.sharedMesh.blendShapeCount < 4) return;
        blink -= dt; if (blink < -0.17f) blink = Random.value < 0.15f ? 0.12f : Random.Range(2.2f, 6f);
        Set(skin, PeopleData.Blink, blink < 0f ? 100f * Mathf.Sin(Mathf.Clamp01(-blink / 0.17f) * Mathf.PI) : 0f);
        bool talking = Time.time < until || clip == "talk" || clip == "sit-talk";
        smile = Mathf.MoveTowards(smile, see ? 85f : talking ? 30f : 8f, dt * 90f); Set(skin, PeopleData.Smile, smile);
        mouth = Mathf.MoveTowards(mouth, talking ? Mathf.Max(0f, Mathf.Sin(Time.time * 13f + blink) * 0.6f + Mathf.Sin(Time.time * 7.3f) * 0.5f) * 90f : 0f, dt * 900f); Set(skin, PeopleData.Talk, mouth);
        nod = Mathf.MoveTowards(nod, see && smile < 60f || talking && Mathf.Sin(Time.time * 1.7f) > 0.6f ? 60f : 0f, dt * 160f); Set(skin, PeopleData.Brow, nod);
    }

    private void Set(SkinnedMeshRenderer r, int shape, float v) { if (Mathf.Abs(shown[shape] - v) < 0.5f) return; shown[shape] = v; r.SetBlendShapeWeight(shape, v); }
}
