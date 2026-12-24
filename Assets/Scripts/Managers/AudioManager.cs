using UnityEngine;

public class AudioManager : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private AudioSource musicAS;
    [SerializeField] private AudioSource waterAS;
    [SerializeField] private AudioSource sfxAS;
    [SerializeField] private AudioClip interactSFX;
    [SerializeField] private AudioClip harvestSFX;
    public static AudioManager Instance;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
        }
    }

    public void StartWaterSound()
    {
        if (waterAS != null && waterAS.clip != null && !waterAS.isPlaying) waterAS.Play();
    }

    public void PlaySFX()
    {
        if (sfxAS == null || interactSFX == null) return;
        sfxAS.PlayOneShot(interactSFX);
    }

    private float musicBase = -1f, sfxBase = -1f;

    /// <summary>Settings menu volumes (0..1), relative to the volumes set on the AudioSources in the scene.</summary>
    public void SetVolumes(float music, float sfx)
    {
        if (musicAS != null) { if (musicBase < 0f) musicBase = musicAS.volume; musicAS.volume = musicBase * Mathf.Clamp01(music); }
        if (sfxAS != null) { if (sfxBase < 0f) sfxBase = sfxAS.volume; sfxAS.volume = sfxBase * Mathf.Clamp01(sfx); }
        if (waterAS != null) { if (waterBase < 0f) waterBase = waterAS.volume; waterAS.volume = waterBase * Mathf.Clamp01(sfx); }
    }
    private float waterBase = -1f;

    // Picks close together climb the farm tune's scale (rast on D: whole, three-quarter, three-quarter, whole...), then start again.
    private static readonly float[] PickCents = { 0f, 200f, 350f, 500f, 700f, 900f, 1050f, 1200f };
    public const float PickChain = 1.5f;
    private readonly AudioSource[] picks = new AudioSource[3];
    private int nextPick;
    private float lastPick = -10f;
    /// <summary>Step of the picking scale that played last (0..7).</summary>
    public int PickStep { get; private set; }

    public void PlayHarvest()
    {
        if (harvestSFX == null) harvestSFX = ProceduralAudio.Get("harvest");
        AudioClip clip = harvestSFX != null ? harvestSFX : interactSFX;
        if (sfxAS == null || clip == null) return;
        PickStep = Time.unscaledTime - lastPick < PickChain ? Mathf.Min(PickStep + 1, PickCents.Length - 1) : 0;
        lastPick = Time.unscaledTime;
        // three voices in turn: a new pitch must not bend the note that still rings
        var v = picks[nextPick];
        if (v == null) { v = picks[nextPick] = gameObject.AddComponent<AudioSource>(); v.playOnAwake = false; v.spatialBlend = 0f; }
        nextPick = (nextPick + 1) % picks.Length;
        v.volume = sfxAS.volume;
        v.pitch = Mathf.Pow(2f, PickCents[PickStep] / 1200f);
        v.PlayOneShot(clip);
    }
}
