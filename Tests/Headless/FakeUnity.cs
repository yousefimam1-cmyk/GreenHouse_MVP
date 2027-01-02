// A tiny fake of the UnityEngine API: enough to compile every game script and run its logic headlessly
// (component lifecycle, Update loop, coroutines, Invoke, transforms, Resources from disk, JsonUtility, PlayerPrefs).
// Rendering, physics and input are inert. Used only for automated logic tests outside the editor.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

namespace UnityEngine
{
    // ------------------------------------------------------------------ engine core
    public static class FakeEngine
    {
        public static string ResourcesRoot;           // Assets/Resources
        public static string PersistentPath = Path.Combine(Path.GetTempPath(), "mazraa_test_" + System.Diagnostics.Process.GetCurrentProcess().Id);   // per process: parallel test runs do not share saves
        public static readonly List<GameObject> Objects = new List<GameObject>();
        public static readonly List<string> Errors = new List<string>();
        public static readonly List<string> Logs = new List<string>();
        internal static readonly List<(MonoBehaviour mb, IEnumerator it, float wakeAt)> Coroutines = new List<(MonoBehaviour, IEnumerator, float)>();
        internal static readonly List<(MonoBehaviour mb, string method, float at, float repeat)> Invokes = new List<(MonoBehaviour, string, float, float)>();

        public static void Reset()
        {
            Objects.Clear(); Errors.Clear(); Logs.Clear(); Coroutines.Clear(); Invokes.Clear();
            Time.time = 0; Time.frameCount = 0; Time.timeScale = 1; PlayerPrefs.Clear();
            RenderSettings.sun = null;
        }

        static readonly Dictionary<(Type, string), MethodInfo> messages = new Dictionary<(Type, string), MethodInfo>();
        static MethodInfo Message(Type t, string name)
        {
            if (messages.TryGetValue((t, name), out var m)) return m;
            for (var ty = t; ty != null && m == null; ty = ty.BaseType)
                m = ty.GetMethod(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly, null, Type.EmptyTypes, null);
            return messages[(t, name)] = m;
        }
        /// <summary>Update / FixedUpdate / LateUpdate on everything that is switched on (the list is taken first, like before).</summary>
        static void Phase(string name)
        {
            var list = new List<MonoBehaviour>();
            for (int i = 0; i < Objects.Count; i++)
            {
                var g = Objects[i]; if (g.destroyed) continue;
                for (int k = 0; k < g.components.Count; k++) if (g.components[k] is MonoBehaviour mb && !mb.destroyed && Message(mb.GetType(), name) != null) list.Add(mb);
            }
            foreach (var mb in list) if (mb.started && !mb.destroyed && mb.enabled && mb.gameObject.activeInHierarchy) Call(mb, name);
        }

        /// <summary>Set to a new dictionary to measure every message: "Type.Method" -> { ms, bytes, calls, worst ms, worst bytes } (PerfBudgetTests).</summary>
        public static Dictionary<string, double[]> Profile;
        /// <summary>Resources paths (starts) of models to leave out, to test what the game builds itself when a model is not in the build.</summary>
        public static string[] HideModels = new string[0];
        static readonly object[] noArgs = new object[0];
        static double meter = -1;   // what one measured call of an empty method "allocates" (the reflection call itself, 32 bytes in mono)
        static void Nothing() { }
        static double Meter()
        {
            var m = typeof(FakeEngine).GetMethod("Nothing", BindingFlags.Static | BindingFlags.NonPublic); m.Invoke(null, noArgs);
            long b0 = GC.GetAllocatedBytesForCurrentThread(); for (int i = 0; i < 1000; i++) m.Invoke(null, noArgs);
            return (GC.GetAllocatedBytesForCurrentThread() - b0) / 1000.0;
        }
        static object Measured(MethodInfo m, object o, string name)
        {
            if (meter < 0) { meter = Meter(); Console.WriteLine("  (the meter itself: " + meter + " bytes per call, taken off)"); }
            string key = o.GetType().Name + "." + name;
            if (!Profile.TryGetValue(key, out var p)) Profile[key] = p = new double[5];
            long c0 = UnityEngine.Physics.CastBytes; long b0 = GC.GetAllocatedBytesForCurrentThread(); long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            try { return m.Invoke(o, noArgs); }
            catch (TargetInvocationException e) { Errors.Add(key + ": " + e.InnerException); return null; }
            finally
            {
                double ms = (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency, by = Math.Max(0, GC.GetAllocatedBytesForCurrentThread() - b0 - (UnityEngine.Physics.CastBytes - c0) - meter);
                p[0] += ms; p[1] += by; p[2]++; p[3] = Math.Max(p[3], ms); p[4] = Math.Max(p[4], by);
            }
        }
        public static long Allocated() => GC.GetAllocatedBytesForCurrentThread();

        static object Call(object o, string name)
        {
            var m = Message(o.GetType(), name);
            if (m == null) return null;
            if (Profile != null) return Measured(m, o, name);
            try { return m.Invoke(o, null); }
            catch (TargetInvocationException e) { Errors.Add(o.GetType().Name + "." + name + ": " + e.InnerException); return null; }
        }

        /// <summary>While loading a scene, Awake is deferred until every object and component exists (like Unity).</summary>
        public static bool Loading;
        static readonly List<MonoBehaviour> pendingAwake = new List<MonoBehaviour>();
        public static void BeginScene() { Loading = true; pendingAwake.Clear(); }
        public static void EndScene() { Loading = false; foreach (var mb in pendingAwake.ToList()) { Call(mb, "Awake"); Call(mb, "OnEnable"); } pendingAwake.Clear(); }
        internal static void Awake(MonoBehaviour mb) { if (Loading) { pendingAwake.Add(mb); return; } Call(mb, "Awake"); Call(mb, "OnEnable"); }

        /// <summary>What LoadScene does to the old scene: OnDisable / OnDestroy on everything, then it is gone.</summary>
        public static void UnloadScene()
        {
            var all = AllBehaviours().ToList();
            foreach (var mb in all) { if (mb.enabled && mb.gameObject.activeInHierarchy) Call(mb, "OnDisable"); Call(mb, "OnDestroy"); }
            foreach (var g in Objects) { foreach (var c in g.components) c.destroyed = true; g.destroyed = true; }
            Objects.Clear(); Coroutines.Clear(); Invokes.Clear();
        }

        /// <summary>Advance one frame of dt seconds: Start (first time), coroutines, invokes, Update, FixedUpdate, LateUpdate.</summary>
        public static void Tick(float dt)
        {
            Time.frameCount++;
            if (Time.frameCount % 50 == 0) Objects.RemoveAll(g => g.destroyed);
            Time.unscaledDeltaTime = dt;
            Time.deltaTime = dt * Time.timeScale;
            Time.fixedDeltaTime = Time.deltaTime;
            Time.time += Time.deltaTime;
            Time.unscaledTime += dt;
            var all = AllBehaviours().ToList();
            foreach (var mb in all)
            {
                if (mb.started || mb.destroyed) continue;
                mb.started = true;
                var r = Call(mb, "Start");
                if (r is IEnumerator it) Coroutines.Add((mb, it, Time.time));
            }
            for (int i = 0; i < Coroutines.Count; i++)
            {
                var (mb, it, wake) = Coroutines[i];
                if (mb.destroyed) { Coroutines.RemoveAt(i--); continue; }
                if (Time.time < wake) continue;
                bool more;
                try { more = it.MoveNext(); } catch (Exception e) { Errors.Add("coroutine: " + e); more = false; }
                if (!more) { Coroutines.RemoveAt(i--); continue; }
                float next = it.Current is WaitForSeconds w ? Time.time + w.seconds : Time.time;
                Coroutines[i] = (mb, it, next);
            }
            for (int i = 0; i < Invokes.Count; i++)
            {
                var (mb, method, at, rep) = Invokes[i];
                if (mb.destroyed) { Invokes.RemoveAt(i--); continue; }
                if (Time.time < at) continue;
                if (rep > 0) Invokes[i] = (mb, method, at + rep, rep); else Invokes.RemoveAt(i--);
                Call(mb, method);
            }
            Phase("Update");
            Phase("FixedUpdate");
            foreach (var rb in Objects.Where(g => !g.destroyed).SelectMany(g => g.components).OfType<Rigidbody>().ToList()) rb.Integrate(Time.fixedDeltaTime);
            Phase("LateUpdate");
        }

        public static void Run(float seconds, float dt = 0.1f) { for (float t = 0; t < seconds; t += dt) Tick(dt); }

        public static IEnumerable<MonoBehaviour> AllBehaviours() =>
            Objects.Where(g => !g.destroyed).SelectMany(g => g.components.OfType<MonoBehaviour>()).Where(c => !c.destroyed);
    }

    // ------------------------------------------------------------------ objects
    public class Object
    {
        internal bool destroyed;
        public string name = "";
        public HideFlags hideFlags;
        public static bool operator ==(Object a, Object b)
        {
            bool an = ReferenceEquals(a, null) || a.destroyed, bn = ReferenceEquals(b, null) || b.destroyed;
            if (an || bn) return an && bn;
            return ReferenceEquals(a, b);
        }
        public static bool operator !=(Object a, Object b) => !(a == b);
        public override bool Equals(object o) => o is Object ob ? this == ob : (o == null && destroyed);
        public override int GetHashCode() => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(this);
        public int GetInstanceID() => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(this);
        public static implicit operator bool(Object o) => !(ReferenceEquals(o, null)) && !o.destroyed;

        public static void Destroy(Object o)
        {
            if (ReferenceEquals(o, null)) return;
            if (o is GameObject g) { foreach (var c in g.GetComponentsInChildren<Component>(true)) c.destroyed = true; foreach (var t in g.transform.AllChildren()) t.gameObject.destroyed = true; g.destroyed = true; g.transform.SetParent(null); }
            else o.destroyed = true;
        }
        public static void Destroy(Object o, float t) => Destroy(o);
        public static void DontDestroyOnLoad(Object o) { }
        public static T Instantiate<T>(T original) where T : Object
        {
            if (original is ScriptableObject) return (T)typeof(object).GetMethod("MemberwiseClone", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(original, null);
            if (original is TerrainData td) return td.Copy() as T;   // like Unity: a new TerrainData with the same heights
            return original;
        }
        public static T Instantiate<T>(T original, Transform parent, bool worldStays) where T : Object
        {
            if (original is GameObject g)
            {
                var c = new GameObject(g.name); c.transform.SetParent(parent, worldStays);
                var mesh = new GameObject("mesh"); mesh.transform.SetParent(c.transform, false); mesh.AddComponent<MeshRenderer>(); mesh.AddComponent<Animation>();
                return c as T;
            }
            return original;
        }
        public static T FindAnyObjectByType<T>() where T : Object => FindObjectsByType<T>(FindObjectsSortMode.None).FirstOrDefault();
        public static T[] FindObjectsByType<T>(FindObjectsSortMode m) where T : Object => FindObjectsByType<T>(FindObjectsInactive.Exclude, m);
        public static T[] FindObjectsByType<T>(FindObjectsInactive inc, FindObjectsSortMode m) where T : Object
        {
            if (typeof(GameObject).IsAssignableFrom(typeof(T))) return FakeEngine.Objects.Where(g => !g.destroyed).Cast<T>().ToArray();
            var found = new List<T>(); var objs = FakeEngine.Objects;
            for (int i = 0; i < objs.Count; i++)
            {
                var g = objs[i]; if (g.destroyed) continue;
                for (int k = 0; k < g.components.Count; k++) if (g.components[k] is T c && !c.destroyed && (inc == FindObjectsInactive.Include || g.activeInHierarchy)) found.Add(c);
            }
            return found.ToArray();
        }
    }
    public enum HideFlags { None, HideAndDontSave = 61 }
    public enum FindObjectsInactive { Exclude, Include }
    public enum FindObjectsSortMode { None, InstanceID }
    public enum PrimitiveType { Sphere, Capsule, Cylinder, Cube, Plane, Quad }
    public enum Space { World, Self }

    public class GameObject : Object
    {
        internal readonly List<Component> components = new List<Component>();
        public Transform transform { get; }
        public int layer;
        public string tag = "Untagged";
        bool active = true;
        public bool activeSelf => active;
        public bool activeInHierarchy => active && (transform.parent == null || transform.parent.gameObject.activeInHierarchy);
        public GameObject gameObject => this;

        public GameObject() : this("GameObject") { }
        public GameObject(string n, params Type[] comps)
        {
            name = n;
            transform = Add(typeof(RectTransform).IsAssignableFrom(comps.FirstOrDefault() ?? typeof(int)) ? typeof(RectTransform) : typeof(Transform)) as Transform;
            FakeEngine.Objects.Add(this);
            foreach (var c in comps) if (!typeof(Transform).IsAssignableFrom(c)) AddComponent(c);
        }
        Component Add(Type t)
        {
            var c = (Component)Activator.CreateInstance(t, true);
            c.gameObject = this; c.name = name;
            components.Add(c);
            return c;
        }
        public Component AddComponent(Type t)
        {
            var c = Add(t);
            if (c is ParticleSystem) Add(typeof(ParticleSystemRenderer));
            if (c is MonoBehaviour mb) FakeEngine.Awake(mb);
            return c;
        }
        public T AddComponent<T>() where T : Component => (T)AddComponent(typeof(T));
        /// <summary>Like a scene object: set serialized fields first, then Awake runs.</summary>
        public T AddConfigured<T>(Action<T> init) where T : Component
        {
            var c = (T)Add(typeof(T));
            init(c);
            if (c is MonoBehaviour mb) FakeEngine.Awake(mb);
            return c;
        }
        public T GetComponent<T>() { for (int i = 0; i < components.Count; i++) if (!components[i].destroyed && components[i] is T t) return t; return default; }
        public Component GetComponent(Type t) => components.Where(c => !c.destroyed).FirstOrDefault(c => t.IsInstanceOfType(c));
        public T[] GetComponentsInChildren<T>(bool inc = false) => transform.GetComponentsInChildren<T>(inc);
        public T GetComponentInChildren<T>() => transform.GetComponentsInChildren<T>(false).FirstOrDefault();
        public void SetActive(bool v) => active = v;
        public static GameObject CreatePrimitive(PrimitiveType p)
        {
            var g = new GameObject(p.ToString());
            g.AddComponent<MeshFilter>(); g.AddComponent<MeshRenderer>(); g.AddComponent<BoxCollider>();
            return g;
        }
        public static GameObject Find(string n) => FakeEngine.Objects.FirstOrDefault(g => !g.destroyed && g.name == n);
        public static GameObject FindGameObjectWithTag(string t) => FakeEngine.Objects.FirstOrDefault(g => !g.destroyed && g.tag == t);
    }

    public class Component : Object
    {
        public GameObject gameObject { get; internal set; }
        public Transform transform => gameObject.transform;
        public string tag { get => gameObject.tag; set => gameObject.tag = value; }
        public T GetComponent<T>() => gameObject.GetComponent<T>();
        public void SendMessage(string m, object v, SendMessageOptions o) { foreach (var c in gameObject.components.OfType<MonoBehaviour>().ToList()) { var mi = c.GetType().GetMethod(m, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic); if (mi != null && mi.GetParameters().Length == 1) mi.Invoke(c, new[] { v }); } }
        public Component GetComponent(Type t) => gameObject.GetComponent(t);
        public bool TryGetComponent<T>(out T c) { c = GetComponent<T>(); return c != null; }
        public T GetComponentInParent<T>()
        {
            for (var t = transform; t != null; t = t.parent) { var c = t.gameObject.GetComponent<T>(); if (c != null) return c; }
            return default;
        }
        public T GetComponentInChildren<T>() => GetComponentsInChildren<T>(false).FirstOrDefault();
        public T[] GetComponentsInChildren<T>() => GetComponentsInChildren<T>(false);
        public T[] GetComponentsInChildren<T>(bool inc) => transform.GetComponentsInChildren<T>(inc);
    }
    public class Behaviour : Component { public bool enabled = true; public bool isActiveAndEnabled => enabled && gameObject.activeInHierarchy; }
    public class MonoBehaviour : Behaviour
    {
        internal bool started;
        public bool useGUILayout = true;
        public void Invoke(string m, float t) => FakeEngine.Invokes.Add((this, m, Time.time + t, 0));
        public void InvokeRepeating(string m, float t, float r) => FakeEngine.Invokes.Add((this, m, Time.time + t, Math.Max(0.0001f, r)));
        public void CancelInvoke(string m) => FakeEngine.Invokes.RemoveAll(x => x.mb == this && x.method == m);
        public void CancelInvoke() => FakeEngine.Invokes.RemoveAll(x => x.mb == this);
        public Coroutine StartCoroutine(IEnumerator e) { FakeEngine.Coroutines.Add((this, e, Time.time)); return new Coroutine(); }
    }
    public class Coroutine { }
    public class WaitForSecondsRealtime { public float seconds; public WaitForSecondsRealtime(float s) { seconds = s; } }
    public class WaitForSeconds { public float seconds; public WaitForSeconds(float s) { seconds = s; } }
    public class ScriptableObject : Object
    {
        public static T CreateInstance<T>() where T : ScriptableObject => Activator.CreateInstance<T>();
        public static ScriptableObject CreateInstance(Type t) => (ScriptableObject)Activator.CreateInstance(t);
    }
    public static class ObjectCloner
    {
        public static T Clone<T>(T o) where T : class => (T)typeof(object).GetMethod("MemberwiseClone", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(o, null);
    }

    // ------------------------------------------------------------------ transforms
    public class Transform : Component, IEnumerable
    {
        Transform _parent;
        readonly List<Transform> children = new List<Transform>();
        public Vector3 localPosition, localScale = Vector3.one;
        public Quaternion localRotation = Quaternion.identity;
        public Transform parent { get => _parent; set => SetParent(value); }
        public int childCount => children.Count;
        public Vector3 InverseTransformDirection(Vector3 d) => Quaternion.Inverse(rotation) * d;
        public Transform GetChild(int i) => children[i];
        public int GetSiblingIndex() => _parent != null ? _parent.children.IndexOf(this) : 0;
        public IEnumerator GetEnumerator() => children.GetEnumerator();
        internal IEnumerable<Transform> AllChildren() { foreach (var c in children.ToList()) { yield return c; foreach (var d in c.AllChildren()) yield return d; } }
        public void SetParent(Transform p) => SetParent(p, true);
        public void SetAsLastSibling() { if (_parent != null) { _parent.children.Remove(this); _parent.children.Add(this); } }
        public void SetSiblingIndex(int i) { if (_parent != null) { _parent.children.Remove(this); _parent.children.Insert(Math.Max(0, Math.Min(i, _parent.children.Count)), this); } }
        public void SetAsFirstSibling() { if (_parent != null) { _parent.children.Remove(this); _parent.children.Insert(0, this); } }
        public void SetParent(Transform p, bool worldStays)
        {
            Vector3 wp = position; Quaternion wr = rotation;
            if (_parent != null) _parent.children.Remove(this);
            _parent = p;
            if (p != null) p.children.Add(this);
            if (worldStays) { position = wp; rotation = wr; }
        }
        public Quaternion rotation
        {
            get => _parent == null ? localRotation : _parent.rotation * localRotation;
            set => localRotation = _parent == null ? value : Quaternion.Inverse(_parent.rotation) * value;
        }
        public Vector3 position
        {
            get => _parent == null ? localPosition : _parent.TransformPoint(localPosition);
            set => localPosition = _parent == null ? value : _parent.InverseTransformPoint(value);
        }
        public Vector3 eulerAngles { get => rotation.eulerAngles; set => rotation = Quaternion.Euler(value); }
        public Vector3 localEulerAngles { get => localRotation.eulerAngles; set => localRotation = Quaternion.Euler(value); }
        public Vector3 forward { get => rotation * Vector3.forward; set => rotation = Quaternion.LookRotation(value); }
        public Vector3 right => rotation * Vector3.right;
        public Vector3 up => rotation * Vector3.up;
        public Vector3 lossyScale => _parent == null ? localScale : Vector3.Scale(_parent.lossyScale, localScale);
        public Vector3 TransformPoint(Vector3 p) => position + rotation * Vector3.Scale(lossyScale, p);
        public Vector3 InverseTransformPoint(Vector3 p)
        {
            var s = lossyScale; var l = Quaternion.Inverse(rotation) * (p - position);
            return new Vector3(s.x != 0 ? l.x / s.x : 0, s.y != 0 ? l.y / s.y : 0, s.z != 0 ? l.z / s.z : 0);
        }
        public void SetPositionAndRotation(Vector3 p, Quaternion r) { position = p; rotation = r; }
        public void Rotate(Vector3 axis, float deg, Space s = Space.Self) { localRotation = localRotation * Quaternion.AngleAxis(deg, axis); }
        public void Rotate(Vector3 euler) { localRotation = localRotation * Quaternion.Euler(euler); }
        public void LookAt(Vector3 t) { var d = t - position; if (d.sqrMagnitude > 0) rotation = Quaternion.LookRotation(d); }
        public void LookAt(Transform t) => LookAt(t.position);
        public Matrix4x4 localToWorldMatrix => Matrix4x4.identity; public Matrix4x4 worldToLocalMatrix => Matrix4x4.identity;
        public bool IsChildOf(Transform p) { for (var t = this; t != null; t = t._parent) if (t == p) return true; return false; }
        public Transform Find(string n) => children.FirstOrDefault(c => c.name == n || c.gameObject.name == n);
        internal T[] GetComponentsInChildren<T>(bool inc)
        {
            var list = new List<T>();
            if (inc || gameObject.activeInHierarchy) list.AddRange(gameObject.components.Where(c => !c.destroyed).OfType<T>());
            foreach (var c in children) if (inc || c.gameObject.activeInHierarchy) list.AddRange(c.GetComponentsInChildren<T>(inc));
            return list.ToArray();
        }
    }
    public class RectTransform : Transform
    {
        // as in Unity: centred by default, and offsetMin / offsetMax are another way to write anchoredPosition and sizeDelta
        public Vector2 anchorMin = new Vector2(0.5f, 0.5f), anchorMax = new Vector2(0.5f, 0.5f), pivot = new Vector2(0.5f, 0.5f), anchoredPosition, sizeDelta;
        public Vector2 offsetMin
        {
            get => new Vector2(anchoredPosition.x - sizeDelta.x * pivot.x, anchoredPosition.y - sizeDelta.y * pivot.y);
            set { float x = value.x - offsetMin.x, y = value.y - offsetMin.y; sizeDelta = new Vector2(sizeDelta.x - x, sizeDelta.y - y); anchoredPosition = new Vector2(anchoredPosition.x + x * (1f - pivot.x), anchoredPosition.y + y * (1f - pivot.y)); }
        }
        public Vector2 offsetMax
        {
            get => new Vector2(anchoredPosition.x + sizeDelta.x * (1f - pivot.x), anchoredPosition.y + sizeDelta.y * (1f - pivot.y));
            set { float x = value.x - offsetMax.x, y = value.y - offsetMax.y; sizeDelta = new Vector2(sizeDelta.x + x, sizeDelta.y + y); anchoredPosition = new Vector2(anchoredPosition.x + x * pivot.x, anchoredPosition.y + y * pivot.y); }
        }
        public Rect rect => new Rect(0f, 0f, sizeDelta.x, sizeDelta.y);   // real: computed by the layout (no layout here)
    }

    // ------------------------------------------------------------------ math
    public struct Vector2
    {
        public float x, y;
        public Vector2(float x, float y) { this.x = x; this.y = y; }
        public static Vector2 zero => new Vector2(0, 0);
        public float sqrMagnitude => x * x + y * y;
        public float magnitude => (float)Math.Sqrt(x * x + y * y);
        public static Vector2 one => new Vector2(1, 1);
        public static Vector2 operator *(Vector2 a, float k) => new Vector2(a.x * k, a.y * k);
        public static Vector2 operator +(Vector2 a, Vector2 b) => new Vector2(a.x + b.x, a.y + b.y);
        public static Vector2 Lerp(Vector2 a, Vector2 b, float t) { t = t < 0 ? 0 : t > 1 ? 1 : t; return new Vector2(a.x + (b.x - a.x) * t, a.y + (b.y - a.y) * t); }
        public static implicit operator Vector3(Vector2 v) => new Vector3(v.x, v.y, 0);
    }
    public struct Vector3
    {
        public float x, y, z;
        public Vector3(float x, float y, float z = 0) { this.x = x; this.y = y; this.z = z; }
        public float this[int i] { get => i == 0 ? x : i == 1 ? y : z; set { if (i == 0) x = value; else if (i == 1) y = value; else z = value; } }
        public static Vector3 MoveTowards(Vector3 a, Vector3 b, float m) { var d = b - a; float l = d.magnitude; return l <= m || l < 1e-9f ? b : a + d * (m / l); }
        public static Vector3 LerpUnclamped(Vector3 a, Vector3 b, float t) => new Vector3(a.x + (b.x - a.x) * t, a.y + (b.y - a.y) * t, a.z + (b.z - a.z) * t);
        public static Vector3 Min(Vector3 a, Vector3 b) => new Vector3(Math.Min(a.x, b.x), Math.Min(a.y, b.y), Math.Min(a.z, b.z));
        public static Vector3 Max(Vector3 a, Vector3 b) => new Vector3(Math.Max(a.x, b.x), Math.Max(a.y, b.y), Math.Max(a.z, b.z));
        public static Vector3 zero => new Vector3(0, 0, 0);
        public static Vector3 one => new Vector3(1, 1, 1);
        public static Vector3 up => new Vector3(0, 1, 0);
        public static Vector3 down => new Vector3(0, -1, 0);
        public static Vector3 forward => new Vector3(0, 0, 1);
        public static Vector3 right => new Vector3(1, 0, 0);
        public static Vector3 left => new Vector3(-1, 0, 0);
        public static Vector3 back => new Vector3(0, 0, -1);
        public void Normalize() { this = normalized; }
        public float magnitude => (float)Math.Sqrt(x * x + y * y + z * z);
        public float sqrMagnitude => x * x + y * y + z * z;
        public Vector3 normalized { get { float m = magnitude; return m > 1e-6f ? this / m : zero; } }
        public static Vector3 operator +(Vector3 a, Vector3 b) => new Vector3(a.x + b.x, a.y + b.y, a.z + b.z);
        public static Vector3 operator -(Vector3 a, Vector3 b) => new Vector3(a.x - b.x, a.y - b.y, a.z - b.z);
        public static Vector3 operator -(Vector3 a) => new Vector3(-a.x, -a.y, -a.z);
        public static Vector3 operator *(Vector3 a, float k) => new Vector3(a.x * k, a.y * k, a.z * k);
        public static Vector3 operator *(float k, Vector3 a) => a * k;
        public static Vector3 operator /(Vector3 a, float k) => new Vector3(a.x / k, a.y / k, a.z / k);
        public static bool operator ==(Vector3 a, Vector3 b) => (a - b).sqrMagnitude < 1e-10f;
        public static bool operator !=(Vector3 a, Vector3 b) => !(a == b);
        public override bool Equals(object o) => o is Vector3 v && v == this;
        public override int GetHashCode() => x.GetHashCode() ^ y.GetHashCode() ^ z.GetHashCode();
        public static Vector3 Scale(Vector3 a, Vector3 b) => new Vector3(a.x * b.x, a.y * b.y, a.z * b.z);
        public static float Dot(Vector3 a, Vector3 b) => a.x * b.x + a.y * b.y + a.z * b.z;
        public static Vector3 Cross(Vector3 a, Vector3 b) => new Vector3(a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x);
        public static float Distance(Vector3 a, Vector3 b) => (a - b).magnitude;
        public static Vector3 Lerp(Vector3 a, Vector3 b, float t) => a + (b - a) * Mathf.Clamp01(t);
        public static Vector3 ProjectOnPlane(Vector3 v, Vector3 n) { var nn = n.normalized; return v - nn * Dot(v, nn); }
        public static float Angle(Vector3 a, Vector3 b) { float d = Mathf.Clamp(Dot(a.normalized, b.normalized), -1f, 1f); return (float)(Math.Acos(d) * 180 / Math.PI); }
        public static float SignedAngle(Vector3 a, Vector3 b, Vector3 axis) { float ang = Angle(a, b); return Dot(axis, Cross(a, b)) < 0 ? -ang : ang; }
        public override string ToString() => $"({x:F2}, {y:F2}, {z:F2})";
    }
    public partial struct Quaternion
    {
        public float x, y, z, w;
        public Quaternion(float x, float y, float z, float w) { this.x = x; this.y = y; this.z = z; this.w = w; }
        public static Quaternion identity => new Quaternion(0, 0, 0, 1);
        public static Quaternion AngleAxis(float deg, Vector3 axis)
        {
            var a = axis.normalized; double h = deg * Math.PI / 360; float s = (float)Math.Sin(h);
            return new Quaternion(a.x * s, a.y * s, a.z * s, (float)Math.Cos(h));
        }
        // Unity order: Z, then X, then Y
        public static Quaternion Euler(float ex, float ey, float ez) => AngleAxis(ey, Vector3.up) * AngleAxis(ex, Vector3.right) * AngleAxis(ez, Vector3.forward);
        public static Quaternion Euler(Vector3 e) => Euler(e.x, e.y, e.z);
        public static Quaternion operator *(Quaternion a, Quaternion b) => new Quaternion(
            a.w * b.x + a.x * b.w + a.y * b.z - a.z * b.y,
            a.w * b.y - a.x * b.z + a.y * b.w + a.z * b.x,
            a.w * b.z + a.x * b.y - a.y * b.x + a.z * b.w,
            a.w * b.w - a.x * b.x - a.y * b.y - a.z * b.z);
        public static Vector3 operator *(Quaternion q, Vector3 v)
        {
            var u = new Vector3(q.x, q.y, q.z); float s = q.w;
            return u * (2f * Vector3.Dot(u, v)) + v * (s * s - Vector3.Dot(u, u)) + Vector3.Cross(u, v) * (2f * s);
        }
        public static Quaternion Inverse(Quaternion q) => new Quaternion(-q.x, -q.y, -q.z, q.w);
        public static Quaternion FromToRotation(Vector3 a, Vector3 b)
        {
            a = a.normalized; b = b.normalized; float d = Vector3.Dot(a, b);
            if (d > 0.99999f) return identity;
            Vector3 c = d < -0.99999f ? Vector3.Cross(Math.Abs(a.x) < 0.9f ? Vector3.right : Vector3.up, a).normalized : Vector3.Cross(a, b);
            float w = d < -0.99999f ? 0f : 1f + d, l = (float)Math.Sqrt(c.x * c.x + c.y * c.y + c.z * c.z + w * w);
            return new Quaternion(c.x / l, c.y / l, c.z / l, w / l);
        }
        public static Quaternion LookRotation(Vector3 fwd) => LookRotation(fwd, Vector3.up);
        public static Quaternion LookRotation(Vector3 fwd, Vector3 up)
        {
            fwd = fwd.normalized; if (fwd.sqrMagnitude < 1e-8f) return identity;
            float yaw = (float)(Math.Atan2(fwd.x, fwd.z) * 180 / Math.PI);
            float pitch = (float)(-Math.Asin(Mathf.Clamp(fwd.y, -1, 1)) * 180 / Math.PI);
            var q = Euler(pitch, yaw, 0); if (up.x == 0f && up.z == 0f && up.y > 0f) return q;
            var l = Inverse(q) * up; return Mathf.Abs(l.x) + Mathf.Abs(l.y) < 1e-6f ? q : q * AngleAxis((float)(-Math.Atan2(l.x, l.y) * 180 / Math.PI), Vector3.forward);
        }
        public static Quaternion Slerp(Quaternion a, Quaternion b, float t)
        {
            t = Mathf.Clamp01(t); float d = a.x * b.x + a.y * b.y + a.z * b.z + a.w * b.w; if (d < 0) { b = new Quaternion(-b.x, -b.y, -b.z, -b.w); }
            var r = new Quaternion(a.x + (b.x - a.x) * t, a.y + (b.y - a.y) * t, a.z + (b.z - a.z) * t, a.w + (b.w - a.w) * t);
            float m = (float)Math.Sqrt(r.x * r.x + r.y * r.y + r.z * r.z + r.w * r.w); return new Quaternion(r.x / m, r.y / m, r.z / m, r.w / m);
        }
        public static Quaternion RotateTowards(Quaternion a, Quaternion b, float maxDeg) => Slerp(a, b, Mathf.Clamp01(maxDeg / 180f * 4f));
        public Vector3 eulerAngles
        {
            get
            {
                var f = this * Vector3.forward;
                float yaw = (float)(Math.Atan2(f.x, f.z) * 180 / Math.PI); if (yaw < 0) yaw += 360;
                float pitch = (float)(-Math.Asin(Mathf.Clamp(f.y, -1, 1)) * 180 / Math.PI); if (pitch < 0) pitch += 360;
                return new Vector3(pitch, yaw, 0);
            }
        }
    }
    public partial struct Color
    {
        public float r, g, b, a;
        public Color(float r, float g, float b, float a = 1) { this.r = r; this.g = g; this.b = b; this.a = a; }
        public static Color white => new Color(1, 1, 1); public static Color black => new Color(0, 0, 0);
        public static Color green => new Color(0, 1, 0); public static Color red => new Color(1, 0, 0); public static Color yellow => new Color(1, 0.92f, 0.016f);
        public static Color operator *(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, c.a * k);
        public static void RGBToHSV(Color c, out float h, out float s, out float v)
        {
            float max = Math.Max(c.r, Math.Max(c.g, c.b)), min = Math.Min(c.r, Math.Min(c.g, c.b)), d = max - min;
            v = max; s = max > 0f ? d / max : 0f; h = 0f;
            if (d > 0f) { if (max == c.r) h = ((c.g - c.b) / d) % 6f; else if (max == c.g) h = (c.b - c.r) / d + 2f; else h = (c.r - c.g) / d + 4f; h /= 6f; if (h < 0f) h += 1f; }
        }
        public static Color Lerp(Color a, Color b, float t) { t = Mathf.Clamp01(t); return new Color(a.r + (b.r - a.r) * t, a.g + (b.g - a.g) * t, a.b + (b.b - a.b) * t, a.a + (b.a - a.a) * t); }
    }
    public static class ColorUtility
    {
        /// <summary>"#RRGGBB" only.</summary>
        public static bool TryParseHtmlString(string t, out Color c)
        {
            c = default; int v;
            if (t == null || t.Length != 7 || t[0] != '#' || !int.TryParse(t.Substring(1), System.Globalization.NumberStyles.HexNumber, null, out v)) return false;
            c = new Color((v >> 16 & 255) / 255f, (v >> 8 & 255) / 255f, (v & 255) / 255f); return true;
        }
        static string H(float v) => ((int)Math.Round(Mathf.Clamp01(v) * 255)).ToString("X2");
        public static string ToHtmlStringRGB(Color c) => H(c.r) + H(c.g) + H(c.b);
        public static string ToHtmlStringRGBA(Color c) => H(c.r) + H(c.g) + H(c.b) + H(c.a);
    }
    public partial struct Bounds
    {
        public Vector3 center, size; public Vector3 extents => size * 0.5f;
        public Bounds(Vector3 c, Vector3 s) { center = c; size = s; }
        public Vector3 min => center - size * 0.5f; public Vector3 max => center + size * 0.5f;
        public void Encapsulate(Vector3 p)
        {
            var mn = new Vector3(Math.Min(min.x, p.x), Math.Min(min.y, p.y), Math.Min(min.z, p.z));
            var mx = new Vector3(Math.Max(max.x, p.x), Math.Max(max.y, p.y), Math.Max(max.z, p.z));
            center = (mn + mx) * 0.5f; size = mx - mn;
        }
        public void Encapsulate(Bounds b) { Encapsulate(b.min); Encapsulate(b.max); }
    }
    public static partial class Mathf
    {
        public const float PI = (float)Math.PI, Rad2Deg = 57.29578f, Deg2Rad = 0.0174533f;
        public static float Abs(float v) => Math.Abs(v); public static int Abs(int v) => Math.Abs(v);
        public static float Repeat(float t, float length) => Math.Max(0f, Math.Min(t - (float)Math.Floor(t / length) * length, length));
        public static float Max(float a, float b) => Math.Max(a, b); public static int Max(int a, int b) => Math.Max(a, b);
        public static float Max(params float[] v) => v.Max();
        public static float Min(float a, float b) => Math.Min(a, b); public static int Min(int a, int b) => Math.Min(a, b);
        public static float Clamp(float v, float a, float b) => v < a ? a : v > b ? b : v;
        public static int Clamp(int v, int a, int b) => v < a ? a : v > b ? b : v;
        public static float Clamp01(float v) => Clamp(v, 0, 1);
        public static float Lerp(float a, float b, float t) => a + (b - a) * Clamp01(t);
        public static float MoveTowardsAngle(float current, float target, float maxDelta) { float d = DeltaAngle(current, target); return -maxDelta < d && d < maxDelta ? target : MoveTowards(current, current + d, maxDelta); }
        public static float DeltaAngle(float current, float target) { float d = Repeat(target - current, 360f); if (d > 180f) d -= 360f; return d; }
        public static float LerpAngle(float a, float b, float t) { float d = ((b - a) % 360 + 540) % 360 - 180; return a + d * Clamp01(t); }
        public static float MoveTowards(float c, float t, float m) => Math.Abs(t - c) <= m ? t : c + Math.Sign(t - c) * m;
        public static float Sign(float v) => v >= 0 ? 1 : -1;
        public static float Tan(float f) => (float)System.Math.Tan(f);
    public static float Sin(float v) => (float)Math.Sin(v); public static float Cos(float v) => (float)Math.Cos(v);
        public static float Exp(float v) => (float)Math.Exp(v); public static float Sqrt(float v) => (float)Math.Sqrt(v);
        public static float Round(float v) => (float)Math.Round(v, MidpointRounding.ToEven);
        public static int RoundToInt(float v) => (int)Math.Round(v, MidpointRounding.ToEven);
        public static float Ceil(float v) => (float)Math.Ceiling(v);
        public static int FloorToInt(float v) => (int)Math.Floor(v); public static int CeilToInt(float v) => (int)Math.Ceiling(v);
        public static float Floor(float v) => (float)Math.Floor(v);
        public static float Pow(float a, float b) => (float)Math.Pow(a, b);
        public static float InverseLerp(float a, float b, float v) => a == b ? 0 : Clamp01((v - a) / (b - a));
        public static float Asin(float v) => (float)Math.Asin(v);
        public static float Atan2(float y, float x) => (float)Math.Atan2(y, x);
        public static float PerlinNoise(float x, float y) => 0.5f + 0.25f * (float)(Math.Sin(x * 1.7 + y * 0.3) + Math.Sin(y * 1.3 - x * 0.2)) * 0.5f;
    }
    public static class Random
    {
        public static System.Random R = new System.Random(1234);
        public static float value => (float)R.NextDouble();
        public static Vector2 insideUnitCircle { get { double a = R.NextDouble() * Math.PI * 2, r = Math.Sqrt(R.NextDouble()); return new Vector2((float)(Math.Cos(a) * r), (float)(Math.Sin(a) * r)); } }
        public static float Range(float a, float b) => a + (float)R.NextDouble() * (b - a);
        public static int Range(int a, int b) => b <= a ? a : R.Next(a, b);
    }
    public static class Time
    {
        public static float deltaTime, unscaledDeltaTime, fixedDeltaTime = 0.02f, time, unscaledTime, timeScale = 1;
        public static int frameCount;
    }
    public static class Debug
    {
        public static bool isDebugBuild = false;
        public static void Log(object o) => FakeEngine.Logs.Add("" + o);
        public static void LogWarning(object o) => FakeEngine.Logs.Add("WARN " + o);
        public static void LogException(Exception e) => FakeEngine.Errors.Add("EXC " + e);
        public static void LogError(object o) => FakeEngine.Errors.Add("" + o);
    }
    public enum RuntimePlatform { WindowsPlayer, WebGLPlayer, LinuxEditor }
    public enum SystemLanguage { Arabic = 1, English = 10 }
    public static class Application
    { public static bool isPlaying => true;
        public static string persistentDataPath => FakeEngine.PersistentPath;
        public static RuntimePlatform platform => RuntimePlatform.LinuxEditor;
        public static bool isEditor => true; public static bool isFocused = true, runInBackground; public static SystemLanguage systemLanguage = SystemLanguage.English;
        public static string version => "0.9.0";
        public static void Quit() { }
        public static string LastUrl;
        public static void OpenURL(string url) { LastUrl = url; }
        public static bool isMobilePlatform => false;
        public static int targetFrameRate = -1;
    }
    public static class PlayerPrefs
    {
        static readonly Dictionary<string, object> d = new Dictionary<string, object>();
        public static void Clear() => d.Clear();
        public static int GetInt(string k, int def = 0) => d.TryGetValue(k, out var v) && v is int i ? i : def;
        public static float GetFloat(string k, float def = 0) => d.TryGetValue(k, out var v) && v is float f ? f : def;
        public static string GetString(string k, string def = "") => d.TryGetValue(k, out var v) && v is string s ? s : def;
        public static void SetInt(string k, int v) => d[k] = v; public static void SetFloat(string k, float v) => d[k] = v; public static void SetString(string k, string v) => d[k] = v;
        public static bool HasKey(string k) => d.ContainsKey(k); public static void DeleteKey(string k) => d.Remove(k); public static void Save() { }
    }
    public static class JsonUtility
    {
        static readonly Newtonsoft.Json.JsonSerializerSettings S = new Newtonsoft.Json.JsonSerializerSettings { ObjectCreationHandling = Newtonsoft.Json.ObjectCreationHandling.Replace };
        public static T FromJson<T>(string json) => Newtonsoft.Json.JsonConvert.DeserializeObject<T>(json, S);
        public static string ToJson(object o, bool pretty = false) => Newtonsoft.Json.JsonConvert.SerializeObject(o, pretty ? Newtonsoft.Json.Formatting.Indented : Newtonsoft.Json.Formatting.None);
    }
    public static partial class Resources
    { public static void UnloadAsset(Object o) { }
        public static T[] FindObjectsOfTypeAll<T>() where T : Object => new T[0];
        public static T[] LoadAll<T>(string path) where T : Object
        {
            var dir = Path.Combine(FakeEngine.ResourcesRoot, path);
            if (typeof(T) != typeof(TextAsset) || !Directory.Exists(dir)) return new T[0];
            return Directory.GetFiles(dir).Where(f => f.EndsWith(".json") || f.EndsWith(".txt")).OrderBy(f => f, StringComparer.Ordinal)
                .Select(f => (T)(Object)new TextAsset { text = File.ReadAllText(f), name = Path.GetFileNameWithoutExtension(f) }).ToArray();
        }
        public static T Load<T>(string path) where T : Object
        {
            if (typeof(T) == typeof(TextAsset))
            {
                var f = Path.Combine(FakeEngine.ResourcesRoot, path + ".json");
                if (File.Exists(Path.Combine(FakeEngine.ResourcesRoot, path + ".bytes"))) return (T)(Object)new TextAsset { bytes = File.ReadAllBytes(Path.Combine(FakeEngine.ResourcesRoot, path + ".bytes")), name = path };
                if (!File.Exists(f)) f = Path.Combine(FakeEngine.ResourcesRoot, path + ".txt");
                return File.Exists(f) ? new TextAsset { text = File.ReadAllText(f), name = path } as T : null;
            }
            if (typeof(T) == typeof(GameObject) && FakeEngine.HideModels.Any(h => path.StartsWith(h, StringComparison.Ordinal))) return null;
            if (typeof(T) == typeof(GameObject) && path.StartsWith("Models/") && File.Exists(Path.Combine(FakeEngine.ResourcesRoot, path + ".fbx")))
            {   // stand-in for an imported model: an inactive template the game instantiates
                var g = new GameObject(path); g.SetActive(false); FakeEngine.Objects.Remove(g);
                return g as T;
            }
            if (typeof(T) == typeof(AudioClip))
            {   // stand-in for an imported .ogg: name and real length (last page's sample position), no samples
                var f = Path.Combine(FakeEngine.ResourcesRoot, path + ".ogg");
                if (!File.Exists(f)) return null;
                byte[] b; using (var fs = File.OpenRead(f)) { b = new byte[Math.Min(fs.Length, 70000)]; fs.Seek(-b.Length, SeekOrigin.End); int got = 0; while (got < b.Length) got += fs.Read(b, got, b.Length - got); }   // the end only: the game streams music, it never reads a whole piece (2 MB in one frame looked like a spike of MusicDirector)
                int at = b.Length - 27;
                while (at > 0 && !(b[at] == 'O' && b[at + 1] == 'g' && b[at + 2] == 'g' && b[at + 3] == 'S')) at--;
                return new AudioClip { name = Path.GetFileName(path), frequency = 44100, channels = 2, samples = (int)BitConverter.ToInt64(b, at + 6) } as T;
            }
            return LoadLook<T>(path); // look materials / textures (FakeLook.cs); fonts etc.: placeholders are used
        }
    }
    public class TextAsset : Object { public string text; public byte[] bytes; }
    public class Font : Object { }
    public partial class Shader : Object { public static Shader Find(string n) => new Shader { name = n }; public bool isSupported = true; }
    public enum MaterialGlobalIlluminationFlags { None }
    public partial class Material : Object
    {
        public void SetVector(string n, Vector4 v) { }
        public Material(Shader s) { shader = s; } public Material(Material m) { shader = m != null ? m.shader : null; if (m != null) { mainTexture = m.mainTexture; renderQueue = m.renderQueue; enableInstancing = m.enableInstancing; color = m.color; foreach (var kv in m.texs) texs[kv.Key] = kv.Value; foreach (var kv in m.floats) floats[kv.Key] = kv.Value; foreach (var k in m.keywords) keywords.Add(k); } } public Shader shader;
        // floats / keywords are recorded (unset floats still read 1, as before) so material setup can be tested
        internal readonly System.Collections.Generic.Dictionary<string, float> floats = new System.Collections.Generic.Dictionary<string, float>();
        internal readonly System.Collections.Generic.HashSet<string> keywords = new System.Collections.Generic.HashSet<string>();
        public bool IsKeywordEnabled(string k) => keywords.Contains(k);
        public Color color; public MaterialGlobalIlluminationFlags globalIlluminationFlags; public int renderQueue; public Texture mainTexture; public void SetTexture(string n, Texture t) { if (n != "_BumpMap" && n != "_NormalMap" && n != "_MaskMap" && n != "_HeightMap" && n != "_OcclusionMap" && n != "_MetallicGlossMap" && n != "_ParallaxMap" && !n.StartsWith("_Detail")) mainTexture = t; texs[n] = t; }
        public void SetColor(string n, Color c) { } public void SetFloat(string n, float v) { floats[n] = v; } public float GetFloat(string n) => floats.TryGetValue(n, out var v) ? v : 1; public bool HasProperty(string n) => true; public void EnableKeyword(string k) { keywords.Add(k); }
    }
    public partial class Mesh : Object { public bool isReadable = true; public int subMeshCount = 1; public Bounds bounds; public int vertexCount => vertices.Length; public void CombineMeshes(CombineInstance[] c, bool merge, bool useMatrices) { } public Vector3[] vertices = new Vector3[0]; public int[] triangles = new int[0]; public Rendering.IndexFormat indexFormat; public void RecalculateNormals() { } public void RecalculateBounds() { } public void MeasureBounds() { if (vertices.Length == 0) return; Vector3 a = vertices[0], b = a; foreach (var v in vertices) { a = new Vector3(Math.Min(a.x, v.x), Math.Min(a.y, v.y), Math.Min(a.z, v.z)); b = new Vector3(Math.Max(b.x, v.x), Math.Max(b.y, v.y), Math.Max(b.z, v.z)); } bounds = new Bounds((a + b) * 0.5f, b - a); } }
    public class MeshCollider : Collider { public Mesh sharedMesh; }
    public struct CombineInstance { public Mesh mesh; public Matrix4x4 transform; public int subMeshIndex; }
    public partial struct Matrix4x4 { public static Matrix4x4 identity => new Matrix4x4(); public static Matrix4x4 operator *(Matrix4x4 a, Matrix4x4 b) => a; }
    public partial class TerrainCollider : Collider { }
    public static class StaticBatchingUtility { public static void Combine(GameObject root) { } }
    public class MeshFilter : Component { public Mesh mesh, sharedMesh = new Mesh(); }
    public partial class Renderer : Component
    {
        public bool enabled = true; public Material material, sharedMaterial; public Material[] materials, sharedMaterials;
        public Rendering.ShadowCastingMode shadowCastingMode; public bool receiveShadows; public MaterialPropertyBlock block;
        public void GetPropertyBlock(MaterialPropertyBlock b) { } public void SetPropertyBlock(MaterialPropertyBlock b) { block = b; }
        public Bounds bounds => new Bounds(transform.position, transform.lossyScale);
    }
    public class MeshRenderer : Renderer { public bool isPartOfStaticBatch; public int subMeshStartIndex; }
    public class Animator : Behaviour { }
    public partial struct Bounds { public Vector3 ClosestPoint(Vector3 p) => new Vector3(Mathf.Clamp(p.x, min.x, max.x), Mathf.Clamp(p.y, min.y, max.y), Mathf.Clamp(p.z, min.z, max.z)); }
    public partial class SkinnedMeshRenderer : Renderer { public bool updateWhenOffscreen; }
    public class Collider : Component { public bool enabled = true, isTrigger; public PhysicsMaterial material; public Bounds bounds => this is BoxCollider b ? FakePhysics.WorldBounds(b) : new Bounds(transform.position, transform.lossyScale); }
    public class BoxCollider : Collider { public Vector3 center, size; }
    // Unity defaults (CharacterController component): height 2, radius 0.5, step offset 0.3, slope limit 45, skin width 0.08.
    public class CharacterController : Collider { public float height = 2f, radius = 0.5f, stepOffset = 0.3f, slopeLimit = 45f, skinWidth = 0.08f; public Vector3 center; public void Move(Vector3 by) { transform.position += by; } }
    public class PhysicsMaterial : Object { public PhysicsMaterial(string n) { name = n; } public float dynamicFriction, staticFriction; public PhysicsMaterialCombine frictionCombine; }
    public enum PhysicsMaterialCombine { Average, Minimum }
    public enum RigidbodyInterpolation { None, Interpolate }
    public enum CollisionDetectionMode { Discrete, ContinuousDynamic }
    [Flags] public enum RigidbodyConstraints { None = 0, FreezePositionX = 2, FreezePositionY = 4, FreezePositionZ = 8, FreezeRotationX = 16, FreezeRotationY = 32, FreezeRotationZ = 64, FreezePosition = 14, FreezeRotation = 112, FreezeAll = 126 }
    public class Rigidbody : Component
    {
        public float mass; public RigidbodyInterpolation interpolation; public CollisionDetectionMode collisionDetectionMode; public bool freezeRotation, useGravity = true, isKinematic; public RigidbodyConstraints constraints;
        public Vector3 linearVelocity; public float maxDepenetrationVelocity;
        public Vector3 position { get => transform.position; set => transform.position = value; }
        public Quaternion rotation { get => transform.rotation; set => transform.rotation = value; }
        public void MoveRotation(Quaternion q) => transform.rotation = q;
        public void MovePosition(Vector3 p) => transform.position = p;
        internal void Integrate(float dt) { transform.position = transform.position + linearVelocity * dt; }
        // Like Unity: sweeps every collider of this body; colliders it already overlaps at the start are not reported.
        public bool SweepTest(Vector3 direction, out RaycastHit hit, float maxDistance, QueryTriggerInteraction q) => FakePhysics.Sweep(this, direction, out hit, maxDistance);
        public bool SweepTest(Vector3 direction, out RaycastHit hit, float maxDistance) => FakePhysics.Sweep(this, direction, out hit, maxDistance);
    }
    /// <summary>Box-only physics queries (oriented boxes, separating axis test) for the sweep tests.</summary>
    public static class FakePhysics
    {
        /// <summary>World AABB of a box collider (its centre and size through the transform, like Collider.bounds).</summary>
        public static Bounds WorldBounds(BoxCollider b)
        {
            var o = Of(b, Vector3.zero);
            Vector3 ext = Vector3.zero;
            for (int i = 0; i < 3; i++) ext += new Vector3(Math.Abs(o.ax[i].x), Math.Abs(o.ax[i].y), Math.Abs(o.ax[i].z)) * o.e[i];
            return new Bounds(o.c, ext * 2f);
        }
        public struct Box { public Vector3 c; public Vector3[] ax; public float[] e; public BoxCollider col; }
        public static Box Of(BoxCollider b, Vector3 offset)
        {
            var t = b.transform; var s = t.lossyScale; var r = t.rotation;
            return new Box { c = t.TransformPoint(b.center) + offset, ax = new[] { r * Vector3.right, r * Vector3.up, r * Vector3.forward },
                e = new[] { Math.Abs(b.size.x * s.x) * 0.5f, Math.Abs(b.size.y * s.y) * 0.5f, Math.Abs(b.size.z * s.z) * 0.5f }, col = b };
        }
        static float Proj(Box b, Vector3 axis) { float p = 0; for (int i = 0; i < 3; i++) p += b.e[i] * Math.Abs(Vector3.Dot(b.ax[i], axis)); return p; }
        public static bool Overlap(Box a, Box b)
        {
            var axes = new List<Vector3>(); axes.AddRange(a.ax); axes.AddRange(b.ax);
            foreach (var x in a.ax) foreach (var y in b.ax) { var c = Vector3.Cross(x, y); if (c.sqrMagnitude > 1e-6f) axes.Add(c.normalized); }
            Vector3 d = b.c - a.c;
            foreach (var ax in axes) if (Math.Abs(Vector3.Dot(d, ax)) > Proj(a, ax) + Proj(b, ax)) return false;
            return true;
        }
        public static bool Sweep(Rigidbody rb, Vector3 dir, out RaycastHit hit, float maxDistance)
        {
            hit = default;
            dir = dir.normalized;
            var own = rb.gameObject.GetComponentsInChildren<BoxCollider>().Where(c => c.enabled).ToList();
            var others = FakeEngine.Objects.Where(g => !g.destroyed && g.activeInHierarchy).SelectMany(g => g.components).OfType<BoxCollider>()
                .Where(c => !c.destroyed && c.enabled && !c.isTrigger && !own.Contains(c) && c.GetComponentInParent<Rigidbody>() != rb).ToList();
            var start = new HashSet<BoxCollider>(others.Where(o => own.Any(m => Overlap(Of(m, Vector3.zero), Of(o, Vector3.zero)))));
            const float step = 0.02f;
            int n = (int)Math.Ceiling(maxDistance / step);
            for (int k = 1; k <= n; k++)
            {
                float dist = Math.Min(k * step, maxDistance);
                foreach (var o in others)
                {
                    if (start.Contains(o)) continue;
                    var ob = Of(o, Vector3.zero);
                    if (!own.Any(m => Overlap(Of(m, dir * dist), ob))) continue;
                    // normal: the face of the other box that faces the mover
                    var me = Of(own[0], dir * dist);
                    Vector3 rel = me.c - ob.c; int best = 0; float bestV = -1; float sgn = 1;
                    for (int i = 0; i < 3; i++) { float v = Vector3.Dot(rel, ob.ax[i]) / Math.Max(1e-4f, ob.e[i] + Proj(me, ob.ax[i])); if (Math.Abs(v) > bestV) { bestV = Math.Abs(v); best = i; sgn = Math.Sign(v) == 0 ? 1 : Math.Sign(v); } }
                    hit.normal = ob.ax[best] * sgn; hit.distance = Math.Max(0f, dist - step); hit.collider = o; hit.point = ob.c + ob.ax[best] * sgn * ob.e[best];
                    return true;
                }
            }
            return false;
        }
    }
    public struct ContactPoint { public Vector3 normal, point; }
    public class Collision { public int contactCount; public Collider collider; public ContactPoint GetContact(int i) => default; }
    public struct RaycastHit { public Vector3 point, normal; public float distance; public Collider collider; public Rigidbody rigidbody => null; }
    public struct Ray { public Vector3 origin, direction; }
    public struct LayerMask { public int value; public static implicit operator int(LayerMask m) => m.value; }
    public enum QueryTriggerInteraction { UseGlobal, Ignore, Collide }
    public static partial class Physics
    {
        public static void SyncTransforms() { }
    }
    public static partial class Physics
    {
        public static bool Raycast(Vector3 o, Vector3 d, out RaycastHit h, float dist, int mask, QueryTriggerInteraction q)
        {   // flat ground at y = 0
            h = default;
            if (GroundFn != null && d.y < -0.99f)
            {   // tests can shape the ground
                float g = GroundFn(o.x, o.z), k = o.y - g;
                if (float.IsNaN(g) || k < 0 || k > dist) return false;
                h.point = new Vector3(o.x, g, o.z); h.normal = Vector3.up; h.distance = k; return true;
            }
            if (d.y >= 0 || o.y < 0) return false;
            float t = o.y / -d.y; if (t > dist) return false;
            h.point = o + d * t; h.normal = Vector3.up; h.distance = t; return true;
        }
        public static bool Raycast(Ray r, out RaycastHit h, float dist, int mask) { h = default; return false; }
        public static int RaycastNonAlloc(Vector3 o, Vector3 d, RaycastHit[] into, float dist, int mask, QueryTriggerInteraction q) => 0;
        public static Collider[] OverlapSphere(Vector3 p, float r) => new Collider[0];   // no scenery colliders here: placement is checked in the 3D game
        public static int OverlapCapsuleNonAlloc(Vector3 start, Vector3 end, float radius, Collider[] into, int layerMask, QueryTriggerInteraction q)
        {
            Vector3 c = (start + end) * 0.5f; int n = 0; var cap = new FakePhysics.Box { c = c, ax = new[] { Vector3.right, Vector3.up, Vector3.forward }, e = new[] { radius, (end - start).magnitude * 0.5f + radius, radius } };
            foreach (var g in FakeEngine.Objects)
            {
                if (g.destroyed || !g.activeInHierarchy || (layerMask & (1 << g.layer)) == 0) continue;
                foreach (var col in g.components.OfType<BoxCollider>()) if (n < into.Length && !col.destroyed && col.enabled && !col.isTrigger && FakePhysics.Overlap(cap, FakePhysics.Of(col, Vector3.zero))) into[n++] = col;
            }
            return n;
        }
        /// <summary>Like Unity: true if any enabled, non-trigger collider of the mask overlaps the capsule (box colliders only here).</summary>
        public static bool CheckCapsule(Vector3 start, Vector3 end, float radius, int layerMask, QueryTriggerInteraction q)
        {
            Vector3 c = (start + end) * 0.5f, d = end - start; float len = d.magnitude;
            var cap = new FakePhysics.Box { c = c, ax = new[] { Vector3.right, Vector3.up, Vector3.forward }, e = new[] { radius, len * 0.5f + radius, radius } };
            foreach (var g in FakeEngine.Objects)
            {
                if (g.destroyed || !g.activeInHierarchy || (layerMask & (1 << g.layer)) == 0) continue;
                foreach (var col in g.components.OfType<BoxCollider>())
                    if (!col.destroyed && col.enabled && !col.isTrigger && FakePhysics.Overlap(cap, FakePhysics.Of(col, Vector3.zero))) return true;
            }
            return false;
        }
        // Real Unity signature (Physics.SphereCast(origin, radius, direction, out hit, maxDistance, layerMask, queryTriggerInteraction)); flat ground at y = 0.
        public static bool SphereCast(Vector3 o, float radius, Vector3 d, out RaycastHit h, float dist, int mask, QueryTriggerInteraction q)
        {
            h = default;
            if (d.y >= 0 || o.y < radius) return false;
            float t = (o.y - radius) / -d.y; if (t > dist) return false;
            h.point = o + d * t - Vector3.up * radius; h.normal = Vector3.up; h.distance = t; return true;
        }
        /// <summary>Ground height for downward rays (null = flat at 0, NaN = a hole).</summary>
        public static Func<float, float, float> GroundFn;
        // Real Unity signatures; box colliders only.
        public static int SphereCastNonAlloc(Vector3 o, float radius, Vector3 d, RaycastHit[] results, float dist, int mask, QueryTriggerInteraction q)
        {
            int n = 0; d = d.normalized; var objs = FakeEngine.Objects;   // Unity's NonAlloc casts make no garbage: neither may this one until a box is near (PerfBudgetTests counts it as the caller's)
            for (int gi = 0; gi < objs.Count; gi++)
            {
                var g = objs[gi]; if (g.destroyed || (mask & (1 << g.layer)) == 0) continue;
                for (int ci = 0; ci < g.components.Count; ci++)
                {
                    var col = g.components[ci] as BoxCollider; if (col == null || col.destroyed || !col.enabled || col.isTrigger || n >= results.Length || !g.activeInHierarchy) continue;
                    var ct = col.transform; var cs = ct.lossyScale; Vector3 off = ct.TransformPoint(col.center) - o;
                    float half = (Math.Abs(col.size.x * cs.x) + Math.Abs(col.size.y * cs.y) + Math.Abs(col.size.z * cs.z)) * 0.5f + radius, along = Mathf.Clamp(Vector3.Dot(off, d), 0f, dist);
                    if ((off - d * along).sqrMagnitude > half * half) continue;   // too far from the ray to touch it
                    var box = FakePhysics.Of(col, Vector3.zero);
                    for (float t = 0f; t <= dist; t += 0.05f)
                    {
                        if (!FakePhysics.Overlap(new FakePhysics.Box { c = o + d * t, ax = new[] { Vector3.right, Vector3.up, Vector3.forward }, e = new[] { radius, radius, radius } }, box)) continue;
                        results[n++] = new RaycastHit { collider = col, distance = Math.Max(0f, t - 0.05f), point = o + d * t, normal = d * -1f };
                        break;
                    }
                }
            }
            return n;
        }
        public static int BoxCastNonAlloc(Vector3 c, Vector3 half, Vector3 d, RaycastHit[] results, Quaternion rot, float dist, int mask, QueryTriggerInteraction q)
        {
            int n = 0; d = d.normalized; var ax = new[] { rot * Vector3.right, rot * Vector3.up, rot * Vector3.forward }; var e = new[] { half.x, half.y, half.z };
            foreach (var g in FakeEngine.Objects)
            {
                if (g.destroyed || !g.activeInHierarchy || (mask & (1 << g.layer)) == 0) continue;
                foreach (var col in g.components.OfType<BoxCollider>())
                {
                    if (n >= results.Length || col.destroyed || !col.enabled || col.isTrigger) continue; var box = FakePhysics.Of(col, Vector3.zero);
                    for (float t = 0f; t <= dist + 0.02f; t += 0.02f) if (FakePhysics.Overlap(new FakePhysics.Box { c = c + d * Math.Min(t, dist), ax = ax, e = e }, box)) { results[n++] = new RaycastHit { collider = col, distance = Math.Max(0f, t - 0.02f), point = c + d * t, normal = d * -1f }; break; }
                }
            }
            return n;
        }
        static readonly RaycastHit[] oneHit = new RaycastHit[1];
        public static long CastBytes;
        public static bool Linecast(Vector3 a, Vector3 b, int mask, QueryTriggerInteraction q)
        {
            var one = oneHit; Vector3 d = b - a;
            long was = GC.GetAllocatedBytesForCurrentThread();
            try { return d.magnitude > 1e-4f && SphereCastNonAlloc(a, 0.01f, d, one, d.magnitude, mask, q) > 0; }
            finally { CastBytes += GC.GetAllocatedBytesForCurrentThread() - was; }   // Unity's Linecast makes no garbage: what the fake's box maths makes is not the caller's
        }
        public static void IgnoreCollision(Collider a, Collider b, bool i) { }
    }
    // Terrain: only members that exist in Unity 6 with the same signatures (UnityEngine.TerrainModule).
    public partial class Terrain : Behaviour
    {
        public static Terrain activeTerrain;
        public TerrainData terrainData;
        public float heightmapPixelError = 5f;
        public MaterialPropertyBlock splatBlock; public void SetSplatMaterialPropertyBlock(MaterialPropertyBlock b) { splatBlock = b; }
        public bool drawTreesAndFoliage = true, drawInstanced, allowAutoConnect = true;
        public int groupingID;
        public Terrain leftNeighbor, rightNeighbor, topNeighbor, bottomNeighbor;
        public void SetNeighbors(Terrain left, Terrain top, Terrain right, Terrain bottom) { leftNeighbor = left; topNeighbor = top; rightNeighbor = right; bottomNeighbor = bottom; }
        /// <summary>Height above the terrain's own y at a world position (bilinear, like Unity).</summary>
        public float SampleHeight(Vector3 p) => terrainData == null ? 0 : terrainData.Sample((p.x - transform.position.x) / Math.Max(1e-4f, terrainData.size.x), (p.z - transform.position.z) / Math.Max(1e-4f, terrainData.size.z));
        public static GameObject CreateTerrainGameObject(TerrainData data)
        {
            var go = new GameObject("Terrain");
            go.AddComponent<Terrain>().terrainData = data;
            go.AddComponent<TerrainCollider>().terrainData = data;
            return go;
        }
    }
    public partial class TerrainData : Object
    {
        int res = 33; Vector3 _size = new Vector3(1000, 600, 1000);
        float[,] heights = new float[33, 33];
        public int heightmapResolution { get => res; set { res = value; heights = new float[value, value]; } }
        public Vector3 size { get => _size; set => _size = value; }
        public int baseMapResolution = 16;
        public void SetHeights(int xBase, int yBase, float[,] h) { for (int y = 0; y < h.GetLength(0); y++) for (int x = 0; x < h.GetLength(1); x++) heights[yBase + y, xBase + x] = h[y, x]; }
        public float[,] GetHeights(int xBase, int yBase, int w, int hgt) { var o = new float[hgt, w]; for (int y = 0; y < hgt; y++) for (int x = 0; x < w; x++) o[y, x] = heights[yBase + y, xBase + x]; return o; }
        public float GetInterpolatedHeight(float x, float y) => Sample(x, y);
        internal TerrainData Copy() { var c = (TerrainData)MemberwiseClone(); c.heights = (float[,])heights.Clone(); if (c.alphamaps != null) c.alphamaps = (float[,,])c.alphamaps.Clone(); return c; }   // like Unity's Instantiate: every setting copied
        internal float Sample(float u, float v)
        {
            u = Mathf.Clamp01(u) * (res - 1); v = Mathf.Clamp01(v) * (res - 1);
            int x0 = Math.Min((int)u, res - 2), y0 = Math.Min((int)v, res - 2); float fx = u - x0, fy = v - y0;
            float h = (heights[y0, x0] * (1 - fx) + heights[y0, x0 + 1] * fx) * (1 - fy) + (heights[y0 + 1, x0] * (1 - fx) + heights[y0 + 1, x0 + 1] * fx) * fy;
            return h * _size.y;
        }
    }
    public static class RectTransformUtility
    {
        public static bool ScreenPointToLocalPointInRectangle(RectTransform rect, Vector2 screenPoint, Camera cam, out Vector2 localPoint) { localPoint = screenPoint; return rect != null; }
    }
    public enum LightType { Spot, Directional, Point }
    public enum LightShadows { None, Hard, Soft }
    public partial class Light : Behaviour { public UnityEngine.Rendering.LightUnit lightUnit; public LightType type; public float intensity = 1, range, spotAngle; public Color color; public LightShadows shadows; }
    public class LightProbes { } public class LightmapData { } public static class LightmapSettings { public static LightProbes lightProbes; public static LightmapData[] lightmaps = new LightmapData[0]; }
    public static class RenderSettings { public static UnityEngine.Rendering.SphericalHarmonicsL2 ambientProbe; public static Light sun; public static float ambientIntensity = 1; public static Color ambientLight; public static Material skybox; public static bool fog; public static float fogDensity = 0.01f; public static Color fogColor; public static FogMode fogMode = FogMode.Exponential; }
    public enum FogMode { Linear = 1, Exponential = 2, ExponentialSquared = 3 }
    public class Camera : Behaviour
    {
        static Camera mainCam;
        public static Camera main => mainCam != null && mainCam.tag == "MainCamera" && mainCam.gameObject.activeInHierarchy && FakeEngine.Objects.Contains(mainCam.gameObject) ? mainCam : mainCam = FindObjectsByType<Camera>(FindObjectsSortMode.None).FirstOrDefault(c => c.tag == "MainCamera");
        public static Camera[] allCameras => FindObjectsByType<Camera>(FindObjectsSortMode.None).Where(c => c.isActiveAndEnabled).ToArray();
        public static int allCamerasCount => allCameras.Length;
        public static int GetAllCameras(Camera[] into) { var a = allCameras; int n = Math.Min(a.Length, into.Length); Array.Copy(a, into, n); return n; }
        public float fieldOfView, nearClipPlane, farClipPlane = 1000;
        public Ray ViewportPointToRay(Vector3 v) => new Ray { origin = transform.position, direction = transform.forward };
        public bool orthographic; public float orthographicSize = 5, depth; public RenderTexture targetTexture; public int cullingMask = -1; public CameraClearFlags clearFlags; public Color backgroundColor;
        public Vector3 ViewportToWorldPoint(Vector3 v) => v; public Vector3 WorldToViewportPoint(Vector3 p) => new Vector3(0.5f, 0.5f, 5f);
        public Vector3 WorldToScreenPoint(Vector3 p) => new Vector3(0, 0, 1);
        public void CopyFrom(Camera o) { if (o == null) return; fieldOfView = o.fieldOfView; nearClipPlane = o.nearClipPlane; farClipPlane = o.farClipPlane; cullingMask = o.cullingMask; clearFlags = o.clearFlags; depth = o.depth; }
    }
    public class AudioListener : Behaviour { public static float volume = 1f; }
    public class AudioLowPassFilter : Behaviour { public float cutoffFrequency = 5000f, lowpassResonanceQ = 1f; }
    public class AudioClip : Object { public int samples, channels, frequency; public float[] data; public float length => frequency > 0 ? samples / (float)frequency : 0; public static AudioClip Create(string n, int len, int ch, int freq, bool stream) => new AudioClip { name = n, samples = len, channels = ch, frequency = freq }; public bool SetData(float[] d, int off) { data = d; return true; } }
    public class AudioSource : Behaviour
    {   // a clip that does not loop ends by itself after its length (real seconds), like in Unity
        public bool loop, playOnAwake = true; public AudioClip clip; public float volume = 1, pitch = 1, spatialBlend, dopplerLevel = 1, minDistance = 1, maxDistance = 500, spread; public int priority = 128; public AudioRolloffMode rolloffMode; public int oneShots; public float lastOneShotVolume;
        private bool on; private float since;
        public bool isPlaying => on && (loop || clip == null || clip.length <= 0f || Time.unscaledTime - since < clip.length);
        public void Play() { on = true; since = Time.unscaledTime; } public void Stop() => on = false; public void Pause() => on = false; public void UnPause() => on = true;
        public void PlayOneShot(AudioClip c) => PlayOneShot(c, 1f); public void PlayOneShot(AudioClip c, float v) { oneShots++; lastOneShotVolume = v * volume; }
    }
    public enum AudioRolloffMode { Logarithmic, Linear, Custom }
    public enum WrapMode { Once, Loop, ClampForever }
    public partial class AnimationState { public string name; public WrapMode wrapMode; }
    public partial class Animation : Behaviour, IEnumerable { public IEnumerator GetEnumerator() { yield break; } public void CrossFade(string n, float t) { Fade(n, t); } }
    public enum CursorLockMode { None, Locked }
    public static class Cursor { public static CursorLockMode lockState; public static bool visible; }
    public enum RenderMode { ScreenSpaceOverlay, ScreenSpaceCamera, WorldSpace }
    public class Canvas : Behaviour { public RenderMode renderMode; public int sortingOrder; public bool isRootCanvas => transform.parent == null || transform.parent.GetComponentInParent<Canvas>() == null; }
    public class CanvasGroup : Component { public bool blocksRaycasts = true, interactable = true; public float alpha; }
    public class RectOffset { public int left, right, top, bottom; public RectOffset(int a, int b, int c, int d) { left = a; right = b; top = c; bottom = d; } }
    public enum ParticleSystemStopBehavior { StopEmittingAndClear }
    public enum ParticleSystemSimulationSpace { Local, World }
    public enum ParticleSystemShapeType { Box }
    public enum ParticleSystemRenderMode { Billboard, Stretch, HorizontalBillboard }
    public partial class ParticleSystem : Component
    {
        public bool isPlaying; public void Play() => isPlaying = true; public void Stop() => isPlaying = false; public void Pause() => isPlaying = false; public void UnPause() => isPlaying = true; public void Stop(bool c, ParticleSystemStopBehavior b) => isPlaying = false;
        public MainModule main => new MainModule(); public EmissionModule emission => new EmissionModule(); public ShapeModule shape => new ShapeModule();
        public partial struct MainModule { public float startLifetime { set { } } public float startSpeed { set { } } public float startSize { set { } } public int maxParticles { set { } } public Color startColor { set { } } public ParticleSystemSimulationSpace simulationSpace { set { } } public float gravityModifier { set { } } }
        public partial struct EmissionModule { public float rateOverTime { set { } } }
        public partial struct ShapeModule { public ParticleSystemShapeType shapeType { set { } } public Vector3 scale { set { } } }
    }
    public partial class ParticleSystemRenderer : Renderer { public ParticleSystemRenderMode renderMode; public float lengthScale; }

    public enum TextureWrapMode { Repeat, Clamp }
    public enum SpriteMeshType { FullRect, Tight }
    public class Sprite : Object { public Texture2D texture; public Vector4 border; public static Sprite Create(Texture2D t, Rect r, Vector2 pivot, float ppu) => new Sprite { texture = t }; public static Sprite Create(Texture2D t, Rect r, Vector2 pivot, float ppu, uint extrude, SpriteMeshType mesh, Vector4 border) => new Sprite { texture = t, border = border }; }

    // attributes
    public class SerializeField : Attribute { }
    public class HideInInspector : Attribute { }
    public class HeaderAttribute : Attribute { public HeaderAttribute(string s) { } }
    public class SpaceAttribute : Attribute { }
    public class TooltipAttribute : Attribute { public TooltipAttribute(string s) { } }
    public class RangeAttribute : Attribute { public RangeAttribute(float a, float b) { } }
    public class ContextMenu : Attribute { public ContextMenu(string s) { } }
    public class CreateAssetMenuAttribute : Attribute { public string menuName; }
    public class RequireComponent : Attribute { public RequireComponent(Type t) { } }
    public enum RuntimeInitializeLoadType { BeforeSceneLoad = 1, AfterSceneLoad, SubsystemRegistration }
    public class RuntimeInitializeOnLoadMethodAttribute : Attribute { public RuntimeInitializeOnLoadMethodAttribute(RuntimeInitializeLoadType t) { } }
}
namespace UnityEngine.Serialization { public class FormerlySerializedAsAttribute : System.Attribute { public FormerlySerializedAsAttribute(string s) { } } }
namespace UnityEngine.Rendering
{
    public enum ShadowCastingMode { Off, On, TwoSided, ShadowsOnly }
    public enum IndexFormat { UInt16, UInt32 }
    public enum BlendMode { Zero, One, DstColor, SrcColor, OneMinusDstColor, SrcAlpha, OneMinusSrcColor, DstAlpha, OneMinusDstAlpha, SrcAlphaSaturate, OneMinusSrcAlpha }
    public class RenderPipeline { }
    public abstract class RenderPipelineAsset : UnityEngine.ScriptableObject { public abstract RenderPipeline CreatePipeline(); }
    public static class GraphicsSettings { public static RenderPipelineAsset currentRenderPipeline; }
}
namespace UnityEngine.Events { public class UnityEvent { readonly System.Collections.Generic.List<System.Action> l = new System.Collections.Generic.List<System.Action>(); public void AddListener(System.Action a) => l.Add(a); public void Invoke() { foreach (var a in l) a(); } } }
// IMGUI (used by the co-op menu; OnGUI is never called headless)
namespace UnityEngine
{
    public struct Rect { public float x, y, width, height; public Rect(float x, float y, float w, float h) { this.x = x; this.y = y; width = w; height = h; } public float xMin => x; public float yMin => y; public float xMax => x + width; public float yMax => y + height; }
    public static class Screen
    {
        public static int width = 1920, height = 1080, sleepTimeout; public static float dpi = 96f; public static Rect? FakeSafe; public static Rect safeArea => FakeSafe ?? new Rect(0f, 0f, width, height);
        // Settings > Display (fake: remembers the last call)
        public static Resolution[] resolutions = { new Resolution { width = 1280, height = 720 }, new Resolution { width = 1920, height = 1080 }, new Resolution { width = 2560, height = 1440 } };
        public static Resolution currentResolution => new Resolution { width = 2560, height = 1440 };
        public static FullScreenMode fullScreenMode = FullScreenMode.FullScreenWindow;
        public static int SetResolutionCalls;
        public static void SetResolution(int w, int h, FullScreenMode m) { width = w; height = h; fullScreenMode = m; SetResolutionCalls++; }
    }
    public struct Resolution { public int width, height; }
    public enum FullScreenMode { ExclusiveFullScreen, FullScreenWindow, MaximizedWindow, Windowed }
    public enum ShadowQuality { Disable, HardOnly, All }
    public enum ShadowResolution { Low, Medium, High, VeryHigh }
    public static class QualitySettings { public static int vSyncCount = 1, globalTextureMipmapLimit, antiAliasing; public static float lodBias = 1f, shadowDistance = 150f; public static ShadowQuality shadows = ShadowQuality.All; public static ShadowResolution shadowResolution = ShadowResolution.High;
        public static string[] names = { "Low", "Medium", "High", "Ultra" }; public static int level = 2, levelChanges; public static int GetQualityLevel() => level; public static void SetQualityLevel(int l, bool applyExpensiveChanges = true) { if (l != level) levelChanges++; level = l; } }
    public struct Vector2Int { public int x, y; public Vector2Int(int x, int y) { this.x = x; this.y = y; } }
    public class WaitForEndOfFrame { }
    public static class ScreenCapture { public static string LastPath; public static int Count; public static Texture2D CaptureScreenshotAsTexture() => null; public static void CaptureScreenshot(string path, int superSize = 1) { LastPath = path; Count++; } }
    public enum TextAnchor { UpperLeft, MiddleLeft, MiddleCenter, MiddleRight }
    public class GUIStyleState { public Color textColor; }
    public class GUIStyle
    {
        public GUIStyle() { }
        public GUIStyle(GUIStyle other) { if (other != null) { font = other.font; fontSize = other.fontSize; alignment = other.alignment; wordWrap = other.wordWrap; } }
        public Font font; public int fontSize; public TextAnchor alignment; public bool wordWrap;
        public GUIStyleState normal = new GUIStyleState();
    }
    public class GUISkin { public GUIStyle label = new GUIStyle(), button = new GUIStyle(), box = new GUIStyle(), textField = new GUIStyle(); }
    public static class GUI
    {
        public static GUISkin skin = new GUISkin();
        public static bool enabled = true;   // real: UnityEngine.GUI.enabled
        public static void Box(Rect r, string t, GUIStyle s) { }
        public static void DrawTexture(Rect r, Texture t) { }
        public static void Label(Rect r, string t, GUIStyle s) { }
        public static bool Button(Rect r, string t, GUIStyle s) => false;
        public static string TextField(Rect r, string t, int max, GUIStyle s) => t;
        public static void SetNextControlName(string n) { }
        public static void FocusControl(string n) { }
    }
}
