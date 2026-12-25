using System.Collections.Generic;
using StarterAssets;
using UnityEngine;

/// <summary>
/// V (or right stick press) switches between the original StarterAssets first-person view (default) and a
/// third-person camera behind and above the player capsule, with a visible farmer model
/// (Resources/Models/Characters/character-male-a, legacy idle / walk / sprint clips). Movement is unchanged:
/// the FirstPersonController still turns the capsule and pitches PlayerCameraRoot; this camera follows them.
/// Interaction keeps using the eye ray of the first-person camera, so reach is the same in both views.
/// The camera follows without lag in its angles (look stays direct), smooths only the height (steps, crouch) and
/// the boom length: walls pull it in at once (sphere cast, never through a wall), it eases back out afterwards.
/// </summary>
[MazraaSystem(70)]
[DefaultExecutionOrder(100)]   // after the FirstPersonController turned the capsule this frame (no one-frame lag / jitter)
public class ThirdPersonView : MonoBehaviour
{
    public const string ModelName = "Characters/character-male-a";
    public static ThirdPersonView Instance { get; private set; }

    public float distance = 4.2f, height = 0.35f, shoulder = 0.45f, modelHeight = 1.75f;
    public bool IsThirdPerson { get; private set; }
    public Camera Camera => cam;
    public GameObject Model => model;

    private Transform player, cameraRoot;
    private Camera fpCam, cam;
    private AudioListener fpListener;
    private GameObject model;
    private Animation anim;
    private PersonBody person;
    private readonly Dictionary<string, string> clips = new Dictionary<string, string>();
    private string playing;
    private Vector3 lastPos;
    private float speed;
    private float boom = -1f, pivotY;
    /// <summary>Building: stand further back, higher and with a wider view (BuildMode).</summary>
    public static bool Building;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Building = false;
    public const float CameraRadius = 0.22f, MinBoom = 0.35f;

    private bool pendingSwitch;

    private void Awake() => Instance = this;
    private void OnEnable() => GameEvents.VehicleChanged += OnVehicle;
    private void OnDisable() => GameEvents.VehicleChanged -= OnVehicle;
    private void OnDestroy() { if (Instance == this) Instance = null; }

    private void OnVehicle(bool entered)
    {
        if (entered || !pendingSwitch) return;
        pendingSwitch = false;
        Set(GameSettings.ThirdPerson);
    }

    private void Start()
    {
        // The game always starts in first person (V or Settings > Camera switches for this session).
        if (GameSettings.ThirdPerson) GameSettings.ThirdPerson = false;
        if (FindPlayer()) HideCapsule();
        else Invoke(nameof(HideLate), 1f);
    }

    // ---- the StarterAssets robot capsule is never drawn: in first person nobody sees it, films and third person show the farmer
    private void HideCapsule()
    {
        if (player == null) return;
        foreach (var r in player.GetComponentsInChildren<Renderer>(true))
            if (model == null || !r.transform.IsChildOf(model.transform)) r.enabled = false;
    }

    private bool inFilm;
    /// <summary>A film camera looks at the farm: show the player's dressed farmer (standing) while it runs, put it away after.</summary>
    public static void Film(bool on)
    {
        var v = Instance;
        if (v == null || v.inFilm == on) return;
        v.inFilm = on;
        if (!v.FindPlayer()) return;
        if (on) { v.EnsureModel(); v.HideCapsule(); if (v.model != null) v.model.SetActive(true); v.speed = 0f; v.lastPos = v.player.position; v.playing = null; v.Play("idle"); }
        else if (!v.IsThirdPerson && v.model != null) v.model.SetActive(false);
    }

    private void ApplySaved() { if (GameSettings.ThirdPerson && !IsThirdPerson) Set(true); }

    /// <summary>Switch view (Settings menu, V key). Saved in PlayerPrefs.</summary>
    public static void SetMode(bool thirdPerson)
    {
        GameSettings.ThirdPerson = thirdPerson;
        if (Instance != null) Instance.Set(thirdPerson);
    }

    private void Update()
    {
        if (Time.timeScale == 0f || (UIManager.Instance != null && UIManager.Instance.IsUIOpened)) return;
        if (Vehicle.Current == null && GameInput.Pressed(GameAction.View)) SetMode(!IsThirdPerson);
    }

    private void HideLate() { if (FindPlayer()) HideCapsule(); }

    private bool FindPlayer()
    {
        if (player != null && fpCam != null) return true;
        var inputs = FindAnyObjectByType<StarterAssetsInputs>();
        if (inputs == null) return false;
        player = inputs.transform;
        cameraRoot = FindChild(player, "PlayerCameraRoot");
        if (cameraRoot == null) cameraRoot = player;
        fpCam = Camera.main;
        if (fpCam == null) return false;
        fpListener = fpCam.GetComponent<AudioListener>();
        return true;
    }

    private static Transform FindChild(Transform t, string name)
    {
        foreach (Transform c in t)
        {
            if (c.name == name) return c;
            var d = FindChild(c, name);
            if (d != null) return d;
        }
        return null;
    }

    public void Set(bool third)
    {
        if (third == IsThirdPerson) return;
        if (!FindPlayer()) return;
        // While driving the vehicle owns the camera; switch when the player gets out.
        if (Vehicle.Current != null) { pendingSwitch = true; return; }
        IsThirdPerson = third;
        if (third)
        {
            EnsureCamera();
            EnsureModel();
            // The TP camera becomes "the" main camera for prompts, markers and the vehicle code.
            fpCam.enabled = false;
            fpCam.tag = "Untagged";
            if (fpListener != null) fpListener.enabled = false;
            cam.tag = "MainCamera";
            cam.gameObject.SetActive(true);
            cam.enabled = true;
            if (model != null) model.SetActive(true);
            lastPos = player.position;
            boom = -1f;
            LateUpdate();
        }
        else
        {
            if (cam != null) { cam.tag = "Untagged"; cam.gameObject.SetActive(false); }
            fpCam.tag = "MainCamera";
            fpCam.enabled = true;
            if (fpListener != null) fpListener.enabled = true;
            if (model != null) model.SetActive(false);
        }
    }

    private void EnsureCamera()
    {
        if (cam != null) return;
        var go = new GameObject("Third Person Camera");
        cam = go.AddComponent<Camera>();
        cam.fieldOfView = 60f;
        cam.nearClipPlane = 0.15f;
        cam.farClipPlane = fpCam.farClipPlane;
        go.AddComponent<AudioListener>();
        GraphicsEnhancer.ConfigureCamera(cam);
        go.SetActive(false);
    }

    private void EnsureModel()
    {
        if (model != null) return;
        var holder = new GameObject("Player Model (third person)");
        holder.transform.SetParent(player, false);
        // The capsule pivot is at its feet in StarterAssets; the model stands on it and faces forward (+Z).
        model = Build.TryModelHeight(ModelName, holder.transform, modelHeight);
        if (model == null)
        {
            // Placeholder farmer if the model is missing: body + head.
            model = new GameObject("Placeholder");
            model.transform.SetParent(holder.transform, false);
            Build.Part(PrimitiveType.Capsule, model.transform, new Vector3(0, 0.8f, 0), new Vector3(0.6f, 0.8f, 0.6f), Build.Mat(new Color(0.3f, 0.45f, 0.7f)), "Body");
            Build.Part(PrimitiveType.Sphere, model.transform, new Vector3(0, 1.62f, 0), new Vector3(0.35f, 0.35f, 0.35f), Build.Mat(new Color(0.85f, 0.7f, 0.55f)), "Head");
        }
        // Hide the StarterAssets robot body that ships on the player capsule: only our farmer model is drawn.
        foreach (var r in player.GetComponentsInChildren<Renderer>(true))
            if (!r.transform.IsChildOf(holder.transform)) r.enabled = false;
        model = holder;
        // Dressed as a Saudi farmer (thobe + shemagh/ghutra or abaya, from Appearance) instead of the bare model.
        Appearance.ApplyTo(holder);
        anim = holder.GetComponentInChildren<Animation>();
        clips.Clear();
        person = People.BodyOf(holder);
        if (person != null) { anim = person.GetComponent<Animation>(); clips["idle"] = "idle"; clips["walk"] = "walk"; clips["run"] = "run"; clips["sprint"] = "sprint"; clips["sit"] = "sit"; clips["drive"] = "drive"; }
        else if (anim != null)
            foreach (AnimationState s in anim)
            {
                s.wrapMode = WrapMode.Loop;
                string n = s.name.ToLowerInvariant();
                foreach (var key in new[] { "idle", "walk", "sprint", "run" })
                    if (n.Contains(key) && !clips.ContainsKey(key) && !n.Contains("walkslow")) clips[key] = s.name;
            }
    }

    private void Play(params string[] keys)
    {
        if (anim == null) return;
        foreach (var k in keys)
        {
            string c;
            if (!clips.TryGetValue(k, out c)) continue;
            if (c != playing) { if (person != null) person.Play(c, Actor.BlendTime); else anim.CrossFade(c, Actor.BlendTime); playing = c; }
            // graphics makeover: feet match the ground speed (no sliding)
            var st = anim[c];
            if (st != null) st.speed = k == "idle" ? 1f : Mathf.Clamp(speed / (k == "walk" ? MoveFeel.WalkSpeed : MoveFeel.RunSpeed * 0.85f), 0.6f, 1.7f);
            return;
        }
    }

    /// <summary>Camera position for a pivot (eye), view yaw / pitch: behind, a little above and over the shoulder.</summary>
    public static Vector3 CameraPosition(Vector3 pivot, float yaw, float pitch, float distance, float height, float shoulder)
    {
        Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
        return pivot + rot * new Vector3(shoulder, height, -distance);
    }

    /// <summary>Boom length after a wall check: shorter at once, longer again smoothly (no popping).</summary>
    public static float SmoothBoom(float current, float target, float dt)
    {
        if (current < 0f || target <= current) return target;
        return Mathf.Lerp(current, target, MoveFeel.Ease(5f, dt));
    }

    /// <summary>Pivot height follows steps and crouching smoothly but never falls more than 0.35 m behind.</summary>
    public static float SmoothPivotY(float current, float target, float dt)
    {
        float y = Mathf.Lerp(current, target, MoveFeel.Ease(16f, dt));
        return Mathf.Clamp(y, target - 0.35f, target + 0.35f);
    }

    private void LateUpdate()
    {
        if (!IsThirdPerson || cam == null || player == null) return;
        if (!player.gameObject.activeInHierarchy) { boom = -1f; return; }      // driving: the vehicle camera is in charge
        float dt = Mathf.Max(Time.deltaTime, 0.0001f);
        float yaw = player.eulerAngles.y;
        float pitch = cameraRoot != player ? cameraRoot.localEulerAngles.x : 0f;
        if (pitch > 180f) pitch -= 360f;
        Vector3 eye = cameraRoot.position;
        pivotY = boom < 0f ? eye.y : SmoothPivotY(pivotY, eye.y, dt);
        Vector3 pivot = new Vector3(eye.x, pivotY, eye.z);
        Vector3 desired = Building ? CameraPosition(pivot, yaw, pitch, 5.2f, 0.7f, 0.85f) : CameraPosition(pivot, yaw, pitch, distance, height, shoulder);
        cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, Building ? 70f : 60f, MoveFeel.Ease(8f, dt));
        // Pull in when something is between the player and the camera (a sphere, so the near plane never clips a wall).
        Vector3 dir = desired - pivot;
        float len = dir.magnitude, target = len;
        RaycastHit hit;
        if (len > 0.01f && Physics.SphereCast(pivot, CameraRadius, dir / len, out hit, len, Build.GroundMask, QueryTriggerInteraction.Ignore))
            target = Mathf.Max(MinBoom, hit.distance);
        boom = SmoothBoom(boom, target, dt);
        cam.transform.position = len > 0.01f ? pivot + dir / len * Mathf.Min(boom, len) : desired;
        cam.transform.rotation = Quaternion.Euler(pitch, yaw, 0f);

        // Animation from the capsule's ground speed.
        Vector3 d = player.position - lastPos; d.y = 0f;
        lastPos = player.position;
        speed = Mathf.Lerp(speed, d.magnitude / dt, MoveFeel.Ease(12f, dt));
        if (Saddle()) return;
        if (speed > 3.2f) Play("sprint", "run", "walk");
        else if (speed > 0.3f) Play("walk", "run");
        else Play("idle");
        if (person != null && speed > 0.3f) person.Pace(speed);
    }

    private bool seated;
    /// <summary>On a camel or horse: the farmer sits in the saddle, knees apart, facing the way the animal goes. True while riding.</summary>
    private bool Saddle()
    {
        if (model == null) return false;
        if (!AnimalRide.Riding)
        {
            if (seated) { seated = false; model.transform.localPosition = Vector3.zero; model.transform.localRotation = Quaternion.identity; }
            return false;
        }
        seated = true; Play("drive", "sit", "idle");
        model.transform.rotation = Quaternion.Euler(0f, AnimalRide.Heading, 0f);
        float hips = 0.45f; Transform hip = null;
        if (person != null && person.Bones != null && person.Bones.Length > 0) { hip = person.Bones[0]; hips = hip.position.y - model.transform.position.y; }
        Vector3 at = AnimalRide.SaddlePoint; model.transform.position = new Vector3(at.x, at.y + 0.10f - hips, at.z);
        if (hip != null)
        {   // astride: thighs out over the flanks (after the clip has posed the bones)
            foreach (var b in person.Bones) { string n = b != null ? b.name.ToLowerInvariant() : ""; if (!(n.Contains("upperleg"))) continue; bool right = model.transform.InverseTransformPoint(b.position).x > 0f; b.rotation = Quaternion.AngleAxis(right ? 32f : -32f, Vector3.up) * Quaternion.AngleAxis(26f, model.transform.right) * b.rotation; }
        }
        return true;
    }

    public float GroundSpeed => speed;
}
