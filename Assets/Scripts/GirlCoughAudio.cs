using UnityEngine;

[RequireComponent(typeof(AudioSource))]
[RequireComponent(typeof(AudioHighPassFilter))]
public class GirlCoughAudio : MonoBehaviour
{
    [Header("Öksürük Ses Klipleri")]
    public AudioClip[] coughClips;

    [Header("3D Uzamsal Ses Ayarları")]
    [Range(0f, 1f)] public float baseVolume = 0.62f;
    [Range(0f, 0.15f)] public float volumeJitter = 0.06f;
    [Range(0f, 1f)] public float spatialBlend = 0.65f;
    public float minDistance = 4.0f;
    public float maxDistance = 18.0f;
    public bool requirePlayerInRange = true;

    [Header("Ses İnceltme / Yüksek Geçiren Filtre")]
    [Tooltip("Alt bas ve tok göğüs rezonansını temizler (Hz).")]
    [Range(80f, 1500f)] public float highPassCutoffHz = 460f;
    [Range(0.5f, 4.0f)] public float highPassResonanceQ = 1.0f;

    [Header("İlk Öksürük & Doğal Tekrar Aralıkları (Saniye)")]
    public float initialMinDelay = 2.0f;
    public float initialMaxDelay = 3.5f;
    public float minInterval = 8.0f;
    public float maxInterval = 14.0f;
    public float minPitch = 1.32f;
    public float maxPitch = 1.46f;
    public float minCoughCooldown = 2.2f;

    [Header("Hastalık / İyileşme Kilidi")]
    [Tooltip("Bu gün ve sonrasında (4. gün / iyileşme) öksürük kesinlikle çalmaz.")]
    public int healedDayThreshold = 4;

    private AudioSource spatialSource;
    private AudioHighPassFilter highPassFilter;
    private float lastAppliedCutoff = -1f;
    private float lastAppliedQ = -1f;
    private float nextCoughTimer = 3.0f;
    private float lastPlayTime = -100f;
    private float stopBurstAtTime = -1f;
    private bool wasInRange = false;
    private bool warnedMissingClip = false;
    private Transform cachedPlayer;

    // lexieva-female-cough-149493.mp3 (12.38s) içindeki 3 doğal öksürük bölümü (ilk 1 sn sessizliği atlar)
    private static readonly Vector2[] LongClipBursts = new Vector2[]
    {
        new Vector2(0.95f, 3.05f),
        new Vector2(4.95f, 3.70f),
        new Vector2(9.95f, 2.20f)
    };

    void Awake()
    {
        ConfigureAudioSource();
        nextCoughTimer = Random.Range(initialMinDelay, initialMaxDelay);
    }

    void Start()
    {
        ConfigureAudioSource();
        PreloadClips();
        nextCoughTimer = Random.Range(initialMinDelay, initialMaxDelay);
    }

    void OnValidate()
    {
        minDistance = Mathf.Max(0.5f, minDistance);
        maxDistance = Mathf.Max(minDistance + 1.0f, maxDistance);
        initialMinDelay = Mathf.Max(0.5f, initialMinDelay);
        initialMaxDelay = Mathf.Max(initialMinDelay, initialMaxDelay);
        minInterval = Mathf.Max(2.0f, minInterval);
        maxInterval = Mathf.Max(minInterval, maxInterval);
        minPitch = Mathf.Clamp(minPitch, 0.7f, 2.0f);
        maxPitch = Mathf.Clamp(Mathf.Max(minPitch, maxPitch), 0.7f, 2.0f);
        minCoughCooldown = Mathf.Max(0.5f, minCoughCooldown);
        highPassCutoffHz = Mathf.Clamp(highPassCutoffHz, 80f, 1500f);
        highPassResonanceQ = Mathf.Clamp(highPassResonanceQ, 0.5f, 4.0f);
        ConfigureAudioSource();
    }

    void ConfigureAudioSource()
    {
        if (spatialSource == null) spatialSource = GetComponent<AudioSource>();
        if (spatialSource != null)
        {
            spatialSource.playOnAwake = false;
            spatialSource.loop = false;
            spatialSource.mute = false;
            spatialSource.volume = baseVolume;
            spatialSource.spatialBlend = spatialBlend;
            spatialSource.rolloffMode = AudioRolloffMode.Linear;
            spatialSource.minDistance = minDistance;
            spatialSource.maxDistance = maxDistance;
        }

        ConfigureHighPassFilter(force: true);
    }

    void ConfigureHighPassFilter(bool force)
    {
        if (highPassFilter == null) highPassFilter = GetComponent<AudioHighPassFilter>();
        if (highPassFilter == null) return;

        float cutoff = Mathf.Clamp(highPassCutoffHz, 80f, 1500f);
        float q = Mathf.Clamp(highPassResonanceQ, 0.5f, 4.0f);

        if (force || !Mathf.Approximately(lastAppliedCutoff, cutoff) || !Mathf.Approximately(lastAppliedQ, q) || !highPassFilter.enabled)
        {
            highPassFilter.enabled = true;
            highPassFilter.cutoffFrequency = cutoff;
            highPassFilter.highpassResonanceQ = q;
            lastAppliedCutoff = cutoff;
            lastAppliedQ = q;
        }
    }

    void PreloadClips()
    {
        if (!HasAnyValidClip())
        {
            if (!warnedMissingClip && Application.isPlaying)
            {
                warnedMissingClip = true;
                Debug.LogWarning($"[GirlCoughAudio] '{gameObject.name}' üzerinde coughClips boş! Lütfen Assets/Audio/SFX/ veya Resources/Audio/Ambience/ altından bir öksürük klibi atayın.");
            }
            return;
        }

        for (int i = 0; i < coughClips.Length; i++)
        {
            AudioClip c = coughClips[i];
            if (c != null && c.loadState == AudioDataLoadState.Unloaded)
                c.LoadAudioData();
        }
    }

    bool HasAnyValidClip()
    {
        if (coughClips == null || coughClips.Length == 0) return false;
        for (int i = 0; i < coughClips.Length; i++)
        {
            if (coughClips[i] != null) return true;
        }
        return false;
    }

    int GetCurrentDay()
    {
        if (GameManager.Instance != null)
            return Mathf.Clamp(GameManager.Instance.currentDay, 1, 99);
        if (WorldProgressionManager.Instance != null)
            return Mathf.Clamp(WorldProgressionManager.Instance.CurrentAppliedDay, 1, 99);
        return 1;
    }

    public bool IsGirlStillSick()
    {
        if (!gameObject.activeInHierarchy) return false;
        if (GetCurrentDay() >= healedDayThreshold) return false;
        if (EndingManager.isEndingActive) return false;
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

    bool IsListenerInRange()
    {
        if (!requirePlayerInRange) return true;

        float minDist = float.MaxValue;
        AudioListener listener = FindAnyObjectByType<AudioListener>();
        if (listener != null && listener.enabled && listener.gameObject.activeInHierarchy)
            minDist = Mathf.Min(minDist, Vector3.Distance(transform.position, listener.transform.position));

        if (cachedPlayer == null || !cachedPlayer.gameObject.activeInHierarchy)
        {
            GameObject p = GameObject.FindWithTag("Player");
            if (p == null) p = GameObject.Find("Mobile_FreeSample_male_1");
            if (p != null) cachedPlayer = p.transform;
        }
        if (cachedPlayer != null)
            minDist = Mathf.Min(minDist, Vector3.Distance(transform.position, cachedPlayer.position));

        return minDist <= maxDistance;
    }

    void Update()
    {
        ConfigureHighPassFilter(force: false);

        if (stopBurstAtTime > 0f && Time.unscaledTime >= stopBurstAtTime)
        {
            stopBurstAtTime = -1f;
            if (spatialSource != null && spatialSource.isPlaying && !spatialSource.loop)
                spatialSource.Stop();
        }

        if (!IsGirlStillSick())
        {
            if (spatialSource != null && spatialSource.isPlaying)
                spatialSource.Stop();
            return;
        }

        if (!HasAnyValidClip()) return;
        if (IsAmbientTimerPaused()) return;

        bool inRange = IsListenerInRange();
        if (inRange && !wasInRange)
        {
            // Menzile ilk girişte 15 sn bekletmeden kısa sürede ilk öksürüğü çal
            nextCoughTimer = Mathf.Min(nextCoughTimer, Random.Range(initialMinDelay, initialMaxDelay));
        }
        wasInRange = inRange;

        if (!inRange) return;

        nextCoughTimer -= Time.deltaTime;
        if (nextCoughTimer <= 0f)
        {
            PlayCoughOnce(1.0f);
        }
    }

    public bool PlayCoughOnce(float volumeScale = 1.0f)
    {
        if (!IsGirlStillSick()) return false;

        if (!HasAnyValidClip())
        {
            Debug.LogWarning($"[GirlCoughAudio] '{gameObject.name}' üzerinde coughClips boş olduğu için öksürük çalınamadı.");
            return false;
        }

        if (Time.unscaledTime - lastPlayTime < minCoughCooldown) return false;

        ConfigureAudioSource();
        if (spatialSource == null) return false;

        AudioClip chosen = PickRandomClip();
        if (chosen == null) return false;

        if (chosen.loadState == AudioDataLoadState.Unloaded)
            chosen.LoadAudioData();

        float ambiencePref = Mathf.Clamp01(PlayerPrefs.GetFloat(StoryAmbienceManager.PrefAmbienceVolume, 1f));
        float jitterFactor = 1.0f + Random.Range(-volumeJitter, volumeJitter);
        float relativeScale = Mathf.Clamp01(jitterFactor * volumeScale * ambiencePref);
        float pitch = Random.Range(minPitch, maxPitch);

        spatialSource.pitch = pitch;

        // Uzun (ör. 12.38 sn) çoklu öksürük dosyalarında sessiz girişi atlayıp tek doğal öksürük bölümü çal
        if (chosen.length > 6.0f && chosen.loadState == AudioDataLoadState.Loaded)
        {
            Vector2 seg = LongClipBursts[Random.Range(0, LongClipBursts.Length)];
            float startT = Mathf.Clamp(seg.x, 0f, Mathf.Max(0f, chosen.length - 0.5f));
            float dur = Mathf.Clamp(seg.y, 0.5f, chosen.length - startT);

            spatialSource.Stop();
            spatialSource.clip = chosen;
            spatialSource.volume = Mathf.Clamp01(baseVolume * relativeScale);
            spatialSource.time = startT;
            spatialSource.Play();
            stopBurstAtTime = Time.unscaledTime + (dur / Mathf.Max(0.5f, pitch));
        }
        else
        {
            stopBurstAtTime = -1f;
            spatialSource.volume = baseVolume;
            spatialSource.PlayOneShot(chosen, relativeScale);
        }

        lastPlayTime = Time.unscaledTime;
        nextCoughTimer = Random.Range(minInterval, maxInterval);

        Debug.Log($"[GirlCoughAudio] Playing: {chosen.name} (Day {GetCurrentDay()}, Pitch {pitch:F2}, HPF {highPassCutoffHz:F0}Hz)");
        return true;
    }

    [ContextMenu("Test Cough Now")]
    void TestCoughNowContextMenu()
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning("[GirlCoughAudio] 'Test Cough Now' yalnızca Play Mode sırasında ses çalar.");
            return;
        }
        lastPlayTime = -100f;
        PlayCoughOnce(1.0f);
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
