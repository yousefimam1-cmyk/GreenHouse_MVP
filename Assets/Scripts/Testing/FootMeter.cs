using System;
using UnityEngine;

/// <summary>
/// Measures how a person moves, the same way in the headless tests and in the robot's run. The planted foot is the one that carries: its sole (the
/// lower of heel and ball) is the lower one and near the ground (a foot that swings past just over the ground is not planted); slip is what BOTH heel and ball moved over the ground, so rolling
/// over the toes is no slip. Call Sample once a frame after all animation.
/// </summary>
public class FootMeter
{
    private float Heel => p.Data.joints[20].y;   // height of the foot bone over a flat sole
    public int Steps { get; private set; }
    public float Slip, WorstStep, Turn, High, Low, Pop, Travelled, Sum; public int Frames; public string PopAt = "";
    private readonly PersonBody p; private readonly Transform[] foot, watch; private Vector3 HeelAt(int i) => foot[i].TransformPoint(new Vector3(0f, -Heel, -0.055f)); private Vector3 BallAt(int i) => foot[i].TransformPoint(new Vector3(0f, -Heel, 0.125f)); private readonly Func<Vector3, float> ground;
    private readonly Vector3[] wasF = new Vector3[2], wasB = new Vector3[2], p1, p2; private readonly bool[] down = new bool[2]; private readonly float[] stance = new float[2];
    private Vector3 at; private float yaw; private int n, carries;

    public FootMeter(PersonBody body, Func<Vector3, float> groundY)
    {
        p = body; ground = groundY; foot = new[] { p.Bone("LeftFoot"), p.Bone("RightFoot") };
        watch = new[] { p.Bone("LeftLowerLeg"), p.Bone("RightLowerLeg"), p.Bone("LeftHand"), p.Bone("RightHand"), p.Bone("Hips"), p.Bone("Head") }; p1 = new Vector3[watch.Length]; p2 = new Vector3[watch.Length];
    }

    public void Sample(float dt)
    {
        var h = new float[2]; for (int i = 0; i < 2; i++) h[i] = Mathf.Min(BallAt(i).y, HeelAt(i).y) - ground(foot[i].position);
        float low = Mathf.Min(h[0], h[1]); Vector3 now = p.transform.position; float y = p.transform.eulerAngles.y;
        if (n > 0)
        {
            Travelled += Flat(now - at); Turn = Mathf.Max(Turn, Mathf.Abs(Mathf.DeltaAngle(yaw, y)) / dt); if (low > -0.3f && low < 0.06f) { Sum += Mathf.Abs(low); Frames++; } High = n == 1 ? low : Mathf.Max(High, low); Low = n == 1 ? low : Mathf.Min(Low, low);
            if (h[1 - carries] < h[carries] - 0.004f) carries = 1 - carries;
            for (int i = 0; i < 2; i++)
            {
                bool planted = h[i] < 0.06f && carries == i;
                if (planted && down[i]) { stance[i] += Mathf.Min(Flat(HeelAt(i) - wasF[i]), Flat(BallAt(i) - wasB[i])); }
                else if (planted) stance[i] = 0f; else if (down[i]) End(i);
                down[i] = planted;
            }
        }
        for (int i = 0; i < watch.Length; i++) { Vector3 q = p.transform.InverseTransformPoint(watch[i].position); float j = (q - 2f * p1[i] + p2[i]).magnitude; if (n > 1 && j > Pop) { Pop = j; PopAt = watch[i].name + " at " + (n * dt).ToString("F2") + " s"; } p2[i] = p1[i]; p1[i] = q; }
        for (int i = 0; i < 2; i++) { wasF[i] = HeelAt(i); wasB[i] = BallAt(i); }
        at = now; yaw = y; n++;
    }
    private void End(int i) { Steps++; Slip += stance[i]; WorstStep = Mathf.Max(WorstStep, stance[i]); }
    private static float Flat(Vector3 v) => Mathf.Sqrt(v.x * v.x + v.z * v.z);

    /// <summary>Centimetres a planted foot slides in one step.</summary>
    public float PerStep { get { for (int i = 0; i < 2; i++) if (down[i]) { End(i); down[i] = false; } return Steps > 0 ? Slip * 100f / Steps : 0f; } }
    public override string ToString() => "slip " + PerStep.ToString("F1") + " cm a step (worst " + (WorstStep * 100f).ToString("F1") + ", " + Steps + " steps, " + Travelled.ToString("F1") + " m), sole off the ground " + (Frames > 0 ? Sum * 100f / Frames : 0f).ToString("F1") + " cm (" + (Low * 100f).ToString("F0") + " to " + (High * 100f).ToString("F0") + "), turn " + Turn.ToString("F0") + " deg/s, jolt " + (Pop * 100f).ToString("F1") + " cm " + PopAt;
}
