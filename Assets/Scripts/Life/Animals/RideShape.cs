using UnityEngine;

/// <summary>
/// The back of an animal that is ridden, measured on its model (rest pose, metres, x right, y up, z forward, feet on y = 0): how far
/// the skin is from a line through the trunk, at rings along the back and every 15 degrees from the spine (0) to the belly (180).
/// Saddle, blanket, robe and the rider's legs are all laid out on it. Straps: loops round nose and poll, one cheek.
/// </summary>
public class RideShape
{
    public float centre, z0, step;
    public Vector3 bit; public Vector3[] nose, poll, cheek; public float[] neck; public float[,] radii;
    /// <summary>Where the hips go (z), how far the ankle hangs below and in front of the hip joint (share of the leg length), which way the toes point (degrees down).</summary>
    public float seat, drop, ahead, toes, seatThick; public Vector3 hands; public bool stirrups;

    private static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

    /// <summary>Distance of the skin from the trunk line at z, angle degrees away from straight up (same on both sides).</summary>
    public float Skin(float z, float angle)
    {
        float a = Mathf.Clamp(Mathf.Abs(angle), 0f, 180f) / 15f, b = Mathf.Clamp((z - z0) / step, 0f, radii.GetLength(0) - 1.001f);
        int i = Mathf.Min((int)a, 11), j = (int)b; float u = a - i, v = b - j;
        return Mathf.Lerp(Mathf.Lerp(radii[j, i], radii[j, i + 1], u), Mathf.Lerp(radii[j + 1, i], radii[j + 1, i + 1], u), v);
    }
    /// <summary>How thick saddle and blanket lie on the skin there.</summary>
    public float Thick(float z, float angle)
    {
        float a = Mathf.Abs(angle), d = z - seat; if (a > 104f) return 0f;
        float top = Mathf.Clamp01(1f - a / 62f), rim = stirrups ? Bump(d, -0.25f, 0.09f) * 0.075f + Bump(d, 0.20f, 0.08f) * 0.07f : 0f;
        float along = Mathf.Clamp01((d + 0.36f) / 0.04f) * Mathf.Clamp01((0.30f - d) / 0.04f);
        return along * (0.016f + (seatThick - 0.016f + rim) * top * top * (3f - 2f * top));
    }
    private static float Bump(float x, float at, float w) { float k = Mathf.Clamp01(1f - Mathf.Abs(x - at) / w); return k * k * (3f - 2f * k); }
    public Vector3 On(float z, float angle, float above) { float r = Skin(z, angle) + above, a = angle * Mathf.Deg2Rad; return new Vector3(Mathf.Sin(a) * r, centre + Mathf.Cos(a) * r, z); }
    /// <summary>Metres from the skin (with saddle: from the saddle), below zero inside.</summary>
    public float Distance(Vector3 p, bool saddle) { float y = p.y - centre, a = Mathf.Atan2(p.x, y) * Mathf.Rad2Deg; return Mathf.Sqrt(p.x * p.x + y * y) - Skin(p.z, a) - (saddle ? Thick(p.z, a) : 0f); }
    /// <summary>Move a point out of the animal until it lies this far above it.</summary>
    public Vector3 PushOut(Vector3 p, float above) { float d = above - Distance(p, true); if (d <= 0f) return p; Vector3 n = new Vector3(p.x, p.y - centre, 0f); n = n.sqrMagnitude < 1e-6f ? Vector3.up : n.normalized; return p + n * d; }

    public static RideShape Get(string id)
    {
        RideShape s; if (cache.TryGetValue(id, out s)) return s; s = Make(id);
        if (s != null)
        {
            s.stirrups = id == "horse";
            if (id == "camel") { s.seat = -0.02f; s.drop = 0.60f; s.ahead = 0.46f; s.toes = 14f; s.seatThick = 0.055f; s.hands = V(0.085f, 0.17f, 0.36f); }
            else if (id == "donkey") { s.seat = -0.10f; s.drop = 0.80f; s.ahead = 0.16f; s.toes = 16f; s.seatThick = 0.055f; s.hands = V(0.075f, 0.18f, 0.33f); }
            else { s.seat = -0.05f; s.drop = 0.77f; s.ahead = 0.14f; s.toes = -5f; s.seatThick = 0.036f; s.hands = V(0.075f, 0.20f, 0.34f); }
        }
        return cache[id] = s;
    }
    private static readonly System.Collections.Generic.Dictionary<string, RideShape> cache = new System.Collections.Generic.Dictionary<string, RideShape>();

    private static RideShape Make(string id)
    {
        switch (id)
        {
        case "horse": return new RideShape { centre = 1.1f, z0 = -0.5f, step = 0.1f, neck = new[] { 0.09f, 0.118f, 0.076f, 0.073f }, bit = V(0.064f, 1.483f, 1.335f),
                nose = new[] { V(0f, 1.609f, 1.402f), V(0.04f, 1.597f, 1.39f), V(0.06f, 1.57f, 1.365f), V(0.064f, 1.545f, 1.342f), V(0.062f, 1.526f, 1.324f), V(0.056f, 1.509f, 1.308f), V(0.047f, 1.491f, 1.291f), V(0.037f, 1.46f, 1.263f), V(-0f, 1.443f, 1.246f), V(-0.037f, 1.46f, 1.263f), V(-0.047f, 1.491f, 1.291f), V(-0.056f, 1.509f, 1.308f), V(-0.062f, 1.526f, 1.324f), V(-0.064f, 1.545f, 1.342f), V(-0.06f, 1.57f, 1.365f), V(-0.04f, 1.597f, 1.39f) },
                poll = new[] { V(0f, 1.851f, 1.146f), V(0.05f, 1.836f, 1.139f), V(0.078f, 1.798f, 1.122f), V(0.086f, 1.759f, 1.105f), V(0.085f, 1.726f, 1.091f), V(0.078f, 1.697f, 1.078f), V(0.06f, 1.672f, 1.067f), V(0.034f, 1.651f, 1.058f), V(-0f, 1.645f, 1.055f), V(-0.034f, 1.651f, 1.058f), V(-0.06f, 1.672f, 1.067f), V(-0.078f, 1.697f, 1.078f), V(-0.085f, 1.727f, 1.091f), V(-0.086f, 1.759f, 1.105f), V(-0.078f, 1.798f, 1.122f), V(-0.05f, 1.836f, 1.139f) },
                cheek = new[] { V(0.085f, 1.726f, 1.091f), V(0.1f, 1.686f, 1.137f), V(0.097f, 1.646f, 1.184f), V(0.084f, 1.606f, 1.231f), V(0.072f, 1.566f, 1.277f), V(0.062f, 1.526f, 1.324f) },
                radii = new[,] {
                { 0.337f, 0.339f, 0.342f, 0.331f, 0.31f, 0.291f, 0.278f, 0.278f, 0.294f, 0.292f, 0.291f, 0.29f, 0.288f },
                { 0.337f, 0.339f, 0.341f, 0.33f, 0.31f, 0.291f, 0.283f, 0.288f, 0.291f, 0.295f, 0.298f, 0.301f, 0.305f },
                { 0.319f, 0.317f, 0.314f, 0.305f, 0.289f, 0.277f, 0.276f, 0.285f, 0.291f, 0.298f, 0.304f, 0.31f, 0.317f },
                { 0.296f, 0.292f, 0.283f, 0.274f, 0.265f, 0.263f, 0.269f, 0.28f, 0.297f, 0.329f, 0.356f, 0.331f, 0.33f },
                { 0.284f, 0.281f, 0.272f, 0.264f, 0.259f, 0.261f, 0.269f, 0.283f, 0.302f, 0.321f, 0.337f, 0.346f, 0.349f },
                { 0.291f, 0.283f, 0.271f, 0.262f, 0.258f, 0.261f, 0.27f, 0.287f, 0.309f, 0.332f, 0.351f, 0.363f, 0.367f },
                { 0.335f, 0.31f, 0.274f, 0.261f, 0.255f, 0.258f, 0.269f, 0.287f, 0.311f, 0.338f, 0.361f, 0.374f, 0.379f },
                { 0.34f, 0.315f, 0.275f, 0.253f, 0.245f, 0.246f, 0.257f, 0.277f, 0.305f, 0.335f, 0.361f, 0.375f, 0.381f },
                { 0.364f, 0.327f, 0.277f, 0.245f, 0.234f, 0.233f, 0.242f, 0.261f, 0.291f, 0.333f, 0.378f, 0.373f, 0.375f },
                { 0.388f, 0.324f, 0.272f, 0.254f, 0.251f, 0.249f, 0.249f, 0.262f, 0.288f, 0.306f, 0.323f, 0.341f, 0.359f },
                { 0.41f, 0.326f, 0.274f, 0.269f, 0.27f, 0.269f, 0.265f, 0.267f, 0.284f, 0.315f, 0.327f, 0.338f, 0.333f },
                { 0.49f, 0.334f, 0.256f, 0.254f, 0.259f, 0.259f, 0.259f, 0.254f, 0.256f, 0.265f, 0.281f, 0.283f, 0.268f } } };
        case "camel": return new RideShape { centre = 1.45f, z0 = -0.6f, step = 0.1f, neck = new[] { 0.09f, 0.099f, 0.063f, 0.061f }, bit = V(0.06f, 1.925f, 1.738f),
                nose = new[] { V(0f, 2.047f, 1.748f), V(0.035f, 2.034f, 1.743f), V(0.054f, 2.004f, 1.734f), V(0.057f, 1.976f, 1.724f), V(0.055f, 1.954f, 1.717f), V(0.049f, 1.934f, 1.711f), V(0.042f, 1.913f, 1.704f), V(0.032f, 1.879f, 1.693f), V(-0f, 1.86f, 1.687f), V(-0.032f, 1.879f, 1.693f), V(-0.042f, 1.913f, 1.704f), V(-0.049f, 1.934f, 1.711f), V(-0.055f, 1.954f, 1.717f), V(-0.057f, 1.976f, 1.724f), V(-0.054f, 2.004f, 1.734f), V(-0.035f, 2.034f, 1.743f) },
                poll = new[] { V(0f, 1.98f, 1.478f), V(0.034f, 1.973f, 1.477f), V(0.052f, 1.943f, 1.472f), V(0.051f, 1.912f, 1.467f), V(0.051f, 1.891f, 1.464f), V(0.052f, 1.87f, 1.46f), V(0.036f, 1.856f, 1.458f), V(0.021f, 1.842f, 1.455f), V(-0f, 1.838f, 1.455f), V(-0.021f, 1.842f, 1.455f), V(-0.036f, 1.856f, 1.458f), V(-0.052f, 1.87f, 1.46f), V(-0.051f, 1.891f, 1.464f), V(-0.051f, 1.912f, 1.467f), V(-0.052f, 1.943f, 1.472f), V(-0.034f, 1.973f, 1.477f) },
                cheek = new[] { V(0.051f, 1.891f, 1.464f), V(0.052f, 1.904f, 1.514f), V(0.035f, 1.916f, 1.565f), V(0.045f, 1.929f, 1.616f), V(0.05f, 1.941f, 1.666f), V(0.055f, 1.954f, 1.717f) },
                radii = new[,] {
                { 0.15f, 0.149f, 0.148f, 0.15f, 0.157f, 0.168f, 0.184f, 0.203f, 0.227f, 0.259f, 0.31f, 0.315f, 0.302f },
                { 0.201f, 0.202f, 0.207f, 0.212f, 0.216f, 0.219f, 0.227f, 0.244f, 0.266f, 0.308f, 0.393f, 0.368f, 0.342f },
                { 0.267f, 0.263f, 0.251f, 0.244f, 0.237f, 0.237f, 0.245f, 0.259f, 0.285f, 0.333f, 0.343f, 0.352f, 0.362f },
                { 0.394f, 0.334f, 0.292f, 0.267f, 0.251f, 0.244f, 0.248f, 0.264f, 0.29f, 0.333f, 0.347f, 0.361f, 0.374f },
                { 0.523f, 0.421f, 0.331f, 0.286f, 0.264f, 0.253f, 0.256f, 0.274f, 0.298f, 0.33f, 0.376f, 0.396f, 0.397f },
                { 0.574f, 0.465f, 0.361f, 0.297f, 0.269f, 0.26f, 0.267f, 0.289f, 0.317f, 0.351f, 0.389f, 0.422f, 0.435f },
                { 0.578f, 0.47f, 0.365f, 0.3f, 0.272f, 0.265f, 0.275f, 0.301f, 0.333f, 0.374f, 0.418f, 0.455f, 0.47f },
                { 0.546f, 0.445f, 0.346f, 0.293f, 0.27f, 0.265f, 0.279f, 0.306f, 0.343f, 0.389f, 0.44f, 0.481f, 0.497f },
                { 0.486f, 0.397f, 0.319f, 0.279f, 0.262f, 0.26f, 0.274f, 0.304f, 0.346f, 0.399f, 0.457f, 0.503f, 0.52f },
                { 0.386f, 0.327f, 0.29f, 0.265f, 0.257f, 0.257f, 0.271f, 0.295f, 0.341f, 0.401f, 0.471f, 0.53f, 0.556f },
                { 0.281f, 0.271f, 0.262f, 0.248f, 0.247f, 0.253f, 0.263f, 0.285f, 0.329f, 0.393f, 0.462f, 0.532f, 0.602f },
                { 0.224f, 0.224f, 0.223f, 0.225f, 0.228f, 0.239f, 0.251f, 0.273f, 0.316f, 0.374f, 0.468f, 0.511f, 0.555f },
                { 0.162f, 0.166f, 0.163f, 0.167f, 0.174f, 0.187f, 0.21f, 0.238f, 0.281f, 0.335f, 0.414f, 0.47f, 0.498f } } };
        case "donkey": return new RideShape { centre = 0.84f, z0 = -0.5f, step = 0.095f, neck = new[] { 0.09f, 0.088f, 0.062f, 0.058f }, bit = V(0.054f, 0.998f, 1.006f),
                nose = new[] { V(0f, 1.098f, 1.054f), V(0.032f, 1.088f, 1.046f), V(0.047f, 1.066f, 1.028f), V(0.051f, 1.046f, 1.011f), V(0.05f, 1.03f, 0.997f), V(0.045f, 1.016f, 0.985f), V(0.038f, 1.001f, 0.972f), V(0.029f, 0.976f, 0.951f), V(-0f, 0.962f, 0.94f), V(-0.029f, 0.976f, 0.951f), V(-0.038f, 1.001f, 0.972f), V(-0.045f, 1.016f, 0.985f), V(-0.05f, 1.03f, 0.997f), V(-0.051f, 1.046f, 1.011f), V(-0.047f, 1.066f, 1.028f), V(-0.032f, 1.088f, 1.046f) },
                poll = new[] { V(0f, 1.238f, 0.845f), V(0.04f, 1.231f, 0.843f), V(0.065f, 1.201f, 0.831f), V(0.066f, 1.166f, 0.818f), V(0.06f, 1.14f, 0.808f), V(0.051f, 1.12f, 0.8f), V(0.042f, 1.1f, 0.793f), V(0.024f, 1.086f, 0.787f), V(-0f, 1.081f, 0.785f), V(-0.024f, 1.086f, 0.787f), V(-0.042f, 1.1f, 0.793f), V(-0.051f, 1.12f, 0.8f), V(-0.06f, 1.14f, 0.808f), V(-0.066f, 1.166f, 0.818f), V(-0.065f, 1.201f, 0.831f), V(-0.04f, 1.231f, 0.843f) },
                cheek = new[] { V(0.061f, 1.14f, 0.808f), V(0.076f, 1.118f, 0.846f), V(0.072f, 1.096f, 0.884f), V(0.063f, 1.074f, 0.921f), V(0.054f, 1.052f, 0.959f), V(0.05f, 1.03f, 0.997f) },
                radii = new[,] {
                { 0.243f, 0.238f, 0.234f, 0.226f, 0.211f, 0.198f, 0.187f, 0.183f, 0.189f, 0.202f, 0.194f, 0.17f, 0.169f },
                { 0.265f, 0.265f, 0.266f, 0.256f, 0.239f, 0.222f, 0.211f, 0.21f, 0.22f, 0.251f, 0.234f, 0.218f, 0.21f },
                { 0.267f, 0.268f, 0.269f, 0.258f, 0.242f, 0.224f, 0.217f, 0.22f, 0.222f, 0.223f, 0.225f, 0.226f, 0.227f },
                { 0.249f, 0.247f, 0.243f, 0.234f, 0.221f, 0.212f, 0.212f, 0.217f, 0.222f, 0.226f, 0.23f, 0.235f, 0.239f },
                { 0.23f, 0.226f, 0.217f, 0.209f, 0.204f, 0.203f, 0.207f, 0.216f, 0.227f, 0.242f, 0.254f, 0.252f, 0.253f },
                { 0.226f, 0.221f, 0.214f, 0.206f, 0.202f, 0.203f, 0.209f, 0.22f, 0.234f, 0.249f, 0.261f, 0.269f, 0.271f },
                { 0.263f, 0.243f, 0.216f, 0.205f, 0.201f, 0.201f, 0.208f, 0.221f, 0.238f, 0.256f, 0.271f, 0.281f, 0.284f },
                { 0.264f, 0.247f, 0.216f, 0.197f, 0.19f, 0.191f, 0.198f, 0.212f, 0.232f, 0.254f, 0.273f, 0.282f, 0.286f },
                { 0.269f, 0.25f, 0.215f, 0.193f, 0.186f, 0.182f, 0.187f, 0.199f, 0.221f, 0.242f, 0.263f, 0.284f, 0.278f },
                { 0.269f, 0.238f, 0.213f, 0.209f, 0.207f, 0.205f, 0.2f, 0.205f, 0.22f, 0.23f, 0.239f, 0.249f, 0.258f },
                { 0.317f, 0.233f, 0.203f, 0.205f, 0.206f, 0.204f, 0.202f, 0.197f, 0.2f, 0.207f, 0.219f, 0.221f, 0.212f } } };
        }
        return null;
    }
}
