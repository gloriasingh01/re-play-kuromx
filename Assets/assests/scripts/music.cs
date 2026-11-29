using UnityEngine;

[RequireComponent(typeof(AudioSource))]
public class CourtyardMusicPlayer : MonoBehaviour
{
    [Header("Audio Clip")]
    public AudioClip musicClip;

    [Header("Music Volume & Ducking")]
    [Range(0f, 1f)] public float musicVolume = 0.25f;
    [Range(0.1f, 1f)] public float duckedVolumeMultiplier = 0.55f;
    public float fadeSpeed = 3.5f;

    private AudioSource audioSource;
    private GilliLauncher gilliLauncher;
    private Rigidbody gilliRb;
    private float currentGainScale = 1f;

    void Awake()
    {
        audioSource = GetComponent<AudioSource>();
        audioSource.loop = true;
        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 0f;

        if (musicClip != null)
        {
            audioSource.clip = musicClip;
        }

        gilliLauncher = FindAnyObjectByType<GilliLauncher>();
        if (gilliLauncher != null)
        {
            gilliRb = gilliLauncher.GetComponent<Rigidbody>();
        }
    }

    void Start()
    {
        currentGainScale = 1f;
        audioSource.volume = musicVolume;
        TryStartPlayback();
    }

    public void TryStartPlayback()
    {
        if (audioSource == null) return;
        if (musicClip != null && audioSource.clip != musicClip)
        {
            audioSource.clip = musicClip;
        }
        if (audioSource.clip != null && !audioSource.isPlaying)
        {
            audioSource.Play();
        }
    }

    void Update()
    {
        if (audioSource == null) return;

        // Ensure browser/mobile WebGL audio starts after first pointer/key/touch gesture if blocked
        if (!audioSource.isPlaying && audioSource.clip != null &&
            (Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1) || Input.touchCount > 0 || Input.anyKeyDown))
        {
            TryStartPlayback();
        }

        bool gilliInFlight = gilliRb != null && !gilliRb.isKinematic && gilliRb.linearVelocity.magnitude > 0.35f;
        float targetScale = gilliInFlight ? duckedVolumeMultiplier : 1f;
        currentGainScale = Mathf.MoveTowards(currentGainScale, targetScale, fadeSpeed * Time.unscaledDeltaTime);
        audioSource.volume = Mathf.Clamp01(musicVolume * currentGainScale);
    }
}