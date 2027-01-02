using System.Collections.Generic;
// Skinned meshes and legacy clips made in code (Scripts/People), the same names and signatures as Unity 6.
namespace UnityEngine
{
    public struct BoneWeight { public int boneIndex0, boneIndex1, boneIndex2, boneIndex3; public float weight0, weight1, weight2, weight3; }
    public partial class Mesh { public readonly System.Collections.Generic.List<string> shapes = new System.Collections.Generic.List<string>(); public int blendShapeCount => shapes.Count; public void AddBlendShapeFrame(string n, float w, Vector3[] v, Vector3[] a, Vector3[] b) { if (v.Length != vertices.Length) throw new System.Exception("blend shape size"); shapes.Add(n); } public BoneWeight[] boneWeights = new BoneWeight[0]; public Matrix4x4[] bindposes = new Matrix4x4[0]; }
    public partial class AnimationState { public float time, length = 1f, weight, goal, rate; public bool enabled; public float normalizedTime { get => time / length; set => time = value * length; } }
    public enum MotionVectorGenerationMode { Camera, Object, ForceNoMotion }
    public partial class Renderer { public MotionVectorGenerationMode motionVectorGenerationMode; }
    public enum SkinQuality { Auto, Bone1, Bone2, Bone4 = 4 }
    public partial class SkinnedMeshRenderer { public bool skinnedMotionVectors = true; public readonly float[] shapeWeights = new float[8]; public void SetBlendShapeWeight(int i, float v) { shapeWeights[i] = v; } public Mesh sharedMesh; public Transform[] bones = new Transform[0]; public Transform rootBone; public Bounds localBounds; public SkinQuality quality; }
    public struct Keyframe { public float time, value, inTangent, outTangent; public Keyframe(float t, float v) { time = t; value = v; inTangent = outTangent = 0f; } public Keyframe(float t, float v, float i, float o) { time = t; value = v; inTangent = i; outTangent = o; } }
    public class AnimationCurve { public Keyframe[] keys; public AnimationCurve(params Keyframe[] k) { keys = k; } }
    public class AnimationClip : Object
    {
        public bool legacy; public WrapMode wrapMode; public float frameRate; public readonly Dictionary<string, AnimationCurve> curves = new Dictionary<string, AnimationCurve>();
        public void SetCurve(string path, System.Type type, string property, AnimationCurve c) { curves[path + ":" + property] = c; }
        public void EnsureQuaternionContinuity() { }
    }
    public enum AnimationCullingType { AlwaysAnimate, BasedOnRenderers }
    public partial class Animation
    {
        public bool playAutomatically; public AnimationCullingType cullingType; public readonly Dictionary<string, AnimationClip> added = new Dictionary<string, AnimationClip>(); public string lastPlayed;
        public void AddClip(AnimationClip c, string n) { added[n] = c; float end = 0f; foreach (var v in c.curves.Values) if (v.keys.Length > 0) end = Mathf.Max(end, v.keys[v.keys.Length - 1].time); if (end > 0f) this[n].length = end; }
        public IEnumerable<AnimationState> Playing { get { foreach (var s in states.Values) if (s.weight > 0f) yield return s; } }
        /// <summary>Like Unity's legacy cross fade: the new one starts at 0 unless it still fades out, weights move over t seconds.</summary>
        void Fade(string n, float t) { if (!added.ContainsKey(n)) return; var to = this[n]; if (to.weight <= 0f) to.time = 0f; foreach (var s in states.Values) { s.goal = s == to ? 1f : 0f; s.rate = t > 0f ? 1f / t : 1e6f; } to.enabled = true; if (t <= 0f) { foreach (var s in states.Values) s.weight = s.goal; } lastPlayed = n; }
        public void Advance(float dt) { foreach (var s in states.Values) { if (s.weight <= 0f && s.goal <= 0f) continue; s.time += s.speed * dt; s.weight = Mathf.MoveTowards(s.weight, s.goal, s.rate * dt); if (s.weight <= 0f) s.enabled = false; } }
        public bool Play(string n) { lastPlayed = n; Fade(n, 0f); return added.ContainsKey(n); }
    }
}
