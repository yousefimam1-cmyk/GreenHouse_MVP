using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace UnityRoom
{
    /// <summary>Planar mirror. Adds itself to every MirrorPlane; renders only while seen.</summary>
    [RequireComponent(typeof(MirrorPlane))]
    public class Mirror : MonoBehaviour
    {
        const float Near = 3f, ClipOffset = .005f;
        static readonly int TexId = Shader.PropertyToID("_MirrorTex");
        static readonly System.Collections.Generic.List<Mirror> all = new System.Collections.Generic.List<Mirror>();

        /// <summary>Layer seen only in mirrors (the player's own body); -1 if the project lacks it.</summary>
        public static int BodyLayer => LayerMask.NameToLayer("PlayerBody");

        MeshRenderer quad;
        Mesh mesh;
        Material material;
        RenderTexture texture;
        Camera eye;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            SceneManager.sceneLoaded -= Loaded;
            SceneManager.sceneLoaded += Loaded;
            AttachAll();
        }

        static void Loaded(Scene scene, LoadSceneMode mode) => AttachAll();

        static void AttachAll()
        {
            foreach (var plane in Object.FindObjectsByType<MirrorPlane>(FindObjectsSortMode.None))
                if (!plane.GetComponent<Mirror>()) plane.gameObject.AddComponent<Mirror>();
        }

        void Awake()
        {
            var shader = Shader.Find("UnityRoom/Mirror");
            if (!shader)
            {
                Debug.LogError("Mirror: shader UnityRoom/Mirror is not in the build");
                enabled = false;
                return;
            }
            material = new Material(shader);

            // Front face looks to +z: seen from there, screen right is local -x.
            var half = GetComponent<MirrorPlane>().size * .5f;
            mesh = new Mesh
            {
                vertices = new[]
                {
                    new Vector3(half.x, -half.y, .002f), new Vector3(half.x, half.y, .002f),
                    new Vector3(-half.x, half.y, .002f), new Vector3(-half.x, -half.y, .002f)
                },
                normals = new[] { Vector3.forward, Vector3.forward, Vector3.forward, Vector3.forward },
                uv = new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) },
                triangles = new[] { 0, 1, 2, 0, 2, 3 }
            };
            var surface = new GameObject("MirrorSurface");
            surface.transform.SetParent(transform, false);
            surface.AddComponent<MeshFilter>().sharedMesh = mesh;
            quad = surface.AddComponent<MeshRenderer>();
            quad.sharedMaterial = material;
            quad.shadowCastingMode = ShadowCastingMode.Off;

            var go = new GameObject("MirrorCamera");
            go.transform.SetParent(transform, false);
            eye = go.AddComponent<Camera>();
            eye.enabled = false;
            var data = eye.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = false; // the main camera grades the whole picture once
        }

        void OnEnable()
        {
            if (!eye) return;
            all.Add(this);
            RenderPipelineManager.beginCameraRendering += Draw;
        }

        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= Draw;
            all.Remove(this);
        }

        void OnDestroy()
        {
            Release();
            if (material) Destroy(material);
            if (mesh) Destroy(mesh);
        }

        void Release()
        {
            if (!texture) return;
            texture.Release();
            Destroy(texture);
            texture = null;
        }

        // In-loop render request (URP 17); our own cameras are disabled, and filtered out so it never recurses.
        void Draw(ScriptableRenderContext context, Camera view)
        {
            if (view.cameraType != CameraType.Game) return;
            foreach (var m in all) if (m.eye == view) return;

            int body = BodyLayer;
            if (body >= 0 && view == Camera.main) view.cullingMask &= ~(1 << body);

            Vector3 normal = transform.forward, centre = transform.position, from = view.transform.position;
            if (Vector3.Dot(from - centre, normal) <= 0f) return;
            if ((view.cullingMask & (1 << quad.gameObject.layer)) == 0) return;
            if (!GeometryUtility.TestPlanesAABB(GeometryUtility.CalculateFrustumPlanes(view), quad.bounds)) return;

            int divide = Vector3.Distance(from, quad.bounds.ClosestPoint(from)) > Near ? 2 : 1;
            int width = Mathf.Max(1, view.pixelWidth / divide), height = Mathf.Max(1, view.pixelHeight / divide);
            if (!texture || texture.width != width || texture.height != height)
            {
                Release();
                texture = new RenderTexture(width, height, 24, RenderTextureFormat.DefaultHDR) { name = "Mirror" };
                material.SetTexture(TexId, texture);
            }

            eye.CopyFrom(view);
            eye.enabled = false;
            eye.targetTexture = null;
            eye.useOcclusionCulling = false;
            eye.cullingMask = body >= 0 ? view.cullingMask | (1 << body) : view.cullingMask;
            eye.transform.SetPositionAndRotation(
                from - 2f * Vector3.Dot(from - centre, normal) * normal,
                Quaternion.LookRotation(Vector3.Reflect(view.transform.forward, normal),
                                        Vector3.Reflect(view.transform.up, normal)));

            var reflected = view.worldToCameraMatrix * Reflection(normal, -Vector3.Dot(normal, centre));
            eye.worldToCameraMatrix = reflected;
            // Near plane = the mirror, so nothing behind the wall shows.
            Vector3 n = reflected.MultiplyVector(normal).normalized;
            Vector3 p = reflected.MultiplyPoint(centre + normal * ClipOffset);
            eye.projectionMatrix = view.projectionMatrix; // same shape, so the shader samples by screen position
            eye.projectionMatrix = eye.CalculateObliqueMatrix(new Vector4(n.x, n.y, n.z, -Vector3.Dot(p, n)));

            var request = new UniversalRenderPipeline.SingleCameraRequest { destination = texture };
            if (!RenderPipeline.SupportsRenderRequest(eye, request)) return;

            // Mirrors do not show each other: their pictures are only right for the main view.
            foreach (var m in all) m.quad.forceRenderingOff = true;
            bool culling = GL.invertCulling;
            GL.invertCulling = !culling; // a reflection turns the winding round
            try { RenderPipeline.SubmitRenderRequest(eye, request); }
            finally
            {
                GL.invertCulling = culling;
                foreach (var m in all) m.quad.forceRenderingOff = false;
            }
        }

        static Matrix4x4 Reflection(Vector3 n, float d)
        {
            var m = Matrix4x4.identity;
            m.m00 = 1 - 2 * n.x * n.x; m.m01 = -2 * n.x * n.y; m.m02 = -2 * n.x * n.z; m.m03 = -2 * n.x * d;
            m.m10 = -2 * n.y * n.x; m.m11 = 1 - 2 * n.y * n.y; m.m12 = -2 * n.y * n.z; m.m13 = -2 * n.y * d;
            m.m20 = -2 * n.z * n.x; m.m21 = -2 * n.z * n.y; m.m22 = 1 - 2 * n.z * n.z; m.m23 = -2 * n.z * d;
            return m;
        }
    }
}
