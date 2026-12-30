using UnityEngine;

[RequireComponent(typeof(AudioSource))]
public class GirlCoughAudio : MonoBehaviour
{
    [Header("Öksürük Ses Klipleri")]
    public AudioClip[] coughClips;

    [Header("3D Uzamsal Ses Ayarları")]
    [Range(0f, 1f)] public float baseVolume = 0.42f;
    [Range(0f, 0.2f)] public float volumeJitter = 0.06f;
    public float minDistance = 2.0f;
    public float maxDistance = 11.0f;

    [Header("Doğal Aralık & Pitch Varyasyonu")]
    public float minInterval = 8.0f;
    public float maxInterval = 16.0f;
    public float minPitch = 0.95f;
    public float maxPitch = 1.05f;
    public float minCoughCooldown = 2.5f;

    [Header("Hastalık / İyileşme Kilidi")]
    [Tooltip("Bu gün ve sonrasında (4. gün / iyileşme) öksürük kesinlikle çalmaz.")]
    public int healedDayThreshold = 4;

    private AudioSource spatialSource;
    private float nextCoughTimer = 4.0f;
    private float lastPlayTime = -100f;

    void Awake()
    {
        ConfigureAudioSource();
        nextCoughTimer = Random.Range(3.5f, 7.0f);
    }

    void OnValidate()
    {
        minDistance = Mathf.Max(0.5f, minDistance);
        maxDistance = Mathf.Max(minDistance + 0.5f, maxDistance);
        minInterval = Mathf.Max(2.0f, minInterval);
        maxInterval = Mathf.Max(minInterval, maxInterval);
        minPitch = Mathf.Clamp(minPitch, 0.7f, 1.3f);
        maxPitch = Mathf.Clamp(Mathf.Max(minPitch, maxPitch), 0.7f, 1.3f);
        minCoughCooldown = Mathf.Max(0.5f, minCoughCooldown);
        ConfigureAudioSource();
    }

    void ConfigureAudioSource()
    {
        if (spatialSource == null) spatialSource = GetComponent<AudioSource>();
        if (spatialSource == null) return;

        spatialSource.playOnAwake = false;
        spatialSource.loop = false;
        spatialSource.spatialBlend = 1.0f;
        spatialSource.rolloffMode = AudioRolloffMode.Logarithmic;
        spatialSource.minDistance = minDistance;
        spatialSource.maxDistance = maxDistance;
    }

    public bool IsGirlStillSick()
    {
        if (!gameObject.activeInHierarchy) return false;

        if (GameManager.Instance != null && GameManager.Instance.currentDay >= healedDayThreshold)
            return false;

        if (WorldProgressionManager.Instance != null && WorldProgressionManager.Instance.CurrentAppliedDay >= healedDayThreshold)
            return false;

        if (EndingManager.isEndingActive)
            return false;

        return true;
    }

    bool IsAmbientTimerPaused()
    {
        if (Time.timeScale <= 0.0001f) return true;
        if (PauseMenuManager.isPaused) return true;
        if (SceneFader.IsFading) return true;
        if (NPCDialogue.isDialogueActive || CozyDialogueUI.IsOpen) return true;
        if (SleepDreamManager.Instance != null && SleepDreamManager.Instance.IsSleeping) return true;
        if (FlowerBloomCinematic.isCinematicActive) return true;
        return false;
    }

    void Update()
    {
        if (!IsGirlStillSick()) return;
        if (coughClips == null || coughClips.Length == 0) return;
        if (IsAmbientTimerPaused()) return;

        nextCoughTimer -= Time.deltaTime;
        if (nextCoughTimer <= 0f)
        {
            PlayCoughOnce(1.0f);
            nextCoughTimer = Random.Range(minInterval, maxInterval);
        }
    }

    public bool PlayCoughOnce(float volumeScale = 1.0f)
    {
        if (!IsGirlStillSick()) return false;
        if (coughClips == null || coughClips.Length == 0) return false;
        if (Time.unscaledTime - lastPlayTime < minCoughCooldown) return false;

        ConfigureAudioSource();
        if (spatialSource == null) return false;

        AudioClip chosen = PickRandomClip();
        if (chosen == null) return false;

        float ambiencePref = Mathf.Clamp01(PlayerPrefs.GetFloat(StoryAmbienceManager.PrefAmbienceVolume, 1f));
        float jittered = baseVolume + Random.Range(-volumeJitter, volumeJitter);
        float finalVol = Mathf.Clamp01(jittered * volumeScale * ambiencePref);

        spatialSource.pitch = Random.Range(minPitch, maxPitch);
        spatialSource.PlayOneShot(chosen, finalVol);
        lastPlayTime = Time.unscaledTime;
        nextCoughTimer = Random.Range(minInterval, maxInterval);
        return true;
    }

    AudioClip PickRandomClip()
    {
        int start = Random.Range(0, coughClips.Length);
        for (int i = 0; i < coughClips.Length; i++)
        {
            AudioClip c = coughClips[(start + i) % coughClips.Length];
            if (c != null) return c;
        }
        return null;
    }

    public static bool TryPlayActiveCoughOnce(float volumeScale = 1.0f)
    {
        GirlCoughAudio[] found = FindObjectsByType<GirlCoughAudio>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        for (int i = 0; i < found.Length; i++)
        {
            GirlCoughAudio g = found[i];
            if (g != null && g.IsGirlStillSick() && g.PlayCoughOnce(volumeScale))
                return true;
        }
        return false;
    }
}
