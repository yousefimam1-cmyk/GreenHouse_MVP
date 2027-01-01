namespace UnityEngine
{
    public partial class Mesh
    {
        public void MarkDynamic() { }
        public string GetBlendShapeName(int i) => shapes[i];
        public void GetBlendShapeFrameVertices(int i, int frame, Vector3[] v, Vector3[] n, Vector3[] t) { }
    }
}
