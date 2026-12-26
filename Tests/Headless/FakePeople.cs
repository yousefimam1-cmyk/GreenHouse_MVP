using System.Collections.Generic;
// Skinned meshes and legacy clips made in code (Scripts/People), the same names and signatures as Unity 6.
namespace UnityEngine
{
    public struct BoneWeight { public int boneIndex0, boneIndex1, boneIndex2, boneIndex3; public float weight0, weight1, weight2, weight3; }
    public partial class Mesh { public readonly System.Collections.Generic.List<string> shapes = new System.Collections.Generic.List<string>(); public int blendShapeCount => shapes.Count; public void AddBlendShapeFrame(string n, float w, Vector3[] v, Vector3[] a, Vector3[] b) { if (v.Length != vertices.Length) throw new System.Exception("blend shape size"); shapes.Add(n); } public BoneWeight[] boneWeights = new BoneWeight[0]; public Matrix4x4[] bindposes = new Matrix4x4[0]; }
    public partial class AnimationState { public float time, length = 1f, normalizedTime; }
    public enum SkinQuality { Auto, Bone1, Bone2, Bone4 = 4 }
    public partial class SkinnedMeshRenderer { public readonly float[] shapeWeights = new float[8]; public void SetBlendShapeWeight(int i, float v) { shapeWeights[i] = v; } public Mesh sharedMesh; public Transform[] bones = new Transform[0]; public Transform rootBone; public Bounds localBounds; public SkinQuality quality; }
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
        public void AddClip(AnimationClip c, string n) { added[n] = c; }
        public bool Play(string n) { lastPlayed = n; return added.ContainsKey(n); }
    }
}
