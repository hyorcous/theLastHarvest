using UnityEngine;

public class CatAudioController : MonoBehaviour
{
    [Header("Kedi Ses Klipleri")]
    public AudioClip[] meowClips;
    public AudioClip purrClip;

    [Header("3D AudioSource Referansları (Boşsa Otomatik Kurulur)")]
    public AudioSource meowSource;
    public AudioSource purrSource;

    [Header("Miyavlama Ayarları")]
    [Range(0f, 1f)] public float idleMeowVolume = 0.72f;
    [Range(0f, 1f)] public float interactMeowVolume = 0.80f;
    public float minMeowInterval = 14f;
    public float maxMeowInterval = 28f;
    public float meowMinDistance = 2f;
    public float meowMaxDistance = 15f;
    public float minPitch = 0.94f;
    public float maxPitch = 1.06f;
    [Tooltip("Oyuncu miyavlama duyma mesafesindeyken serbest miyav çalsın.")]
    public bool onlyIdleMeowNearPlayer = true;

    [Header("Mırlama / Gırlama Ayarları")]
    [Range(0f, 1f)] public float dialoguePurrVolume = 0.55f;
    [Range(0f, 1f)] public float proximityPurrVolume = 0.28f;
    public bool enableProximityPurr = true;
    public float proximityPurrRange = 3.2f;
    public float purrMinDistance = 1.2f;
    public float purrMaxDistance = 6.5f;
    [Min(0.1f)] public float purrFadeDuration = 0.8f;

    private InspectableObject inspectable;
    private Transform playerTransform;
    private bool isInteractingWithCat = false;
    private float nextMeowTimer = 0f;
    private float currentPurrVolume = 0f;
    private int lastMeowIndex = -1;

    void Awake()
    {
        inspectable = GetComponent<InspectableObject>();
        if (inspectable == null) inspectable = GetComponentInParent<InspectableObject>();

        EnsureAudioSources();

        if (inspectable != null)
        {
            inspectable.onInspectStarted += HandleCatInteractStarted;
            inspectable.onInspectEnded += HandleCatInteractEnded;
        }
    }

    void Start()
    {
        EnsurePlayerReference();
        nextMeowTimer = Random.Range(4f, Mathf.Max(5f, minMeowInterval));
    }

    void OnDisable()
    {
        isInteractingWithCat = false;
        currentPurrVolume = 0f;
        if (purrSource != null && purrSource.isPlaying)
        {
            purrSource.volume = 0f;
            purrSource.Stop();
        }
    }

    void OnDestroy()
    {
        if (inspectable != null)
        {
            inspectable.onInspectStarted -= HandleCatInteractStarted;
            inspectable.onInspectEnded -= HandleCatInteractEnded;
        }
    }

    void OnValidate()
    {
        minMeowInterval = Mathf.Max(2f, minMeowInterval);
        maxMeowInterval = Mathf.Max(minMeowInterval, maxMeowInterval);
        meowMinDistance = Mathf.Max(0.5f, meowMinDistance);
        meowMaxDistance = Mathf.Max(meowMinDistance + 1f, meowMaxDistance);
        purrMinDistance = Mathf.Max(0.3f, purrMinDistance);
        purrMaxDistance = Mathf.Max(purrMinDistance + 0.5f, purrMaxDistance);
        purrFadeDuration = Mathf.Max(0.1f, purrFadeDuration);
    }

    public void EnsureAudioSources()
    {
        AudioSource[] existing = GetComponents<AudioSource>();

        if (meowSource == null)
        {
            if (existing.Length > 0 && existing[0] != purrSource)
                meowSource = existing[0];
            else
                meowSource = gameObject.AddComponent<AudioSource>();
        }

        if (purrSource == null || purrSource == meowSource)
        {
            AudioSource found = null;
            for (int i = 0; i < existing.Length; i++)
            {
                if (existing[i] != null && existing[i] != meowSource)
                {
                    found = existing[i];
                    break;
                }
            }
            purrSource = found != null ? found : gameObject.AddComponent<AudioSource>();
        }

        ConfigureMeowSource();
        ConfigurePurrSource();
    }

    void ConfigureMeowSource()
    {
        if (meowSource == null) return;
        meowSource.playOnAwake = false;
        meowSource.loop = false;
        meowSource.spatialBlend = 1f;
        meowSource.rolloffMode = AudioRolloffMode.Logarithmic;
        meowSource.minDistance = meowMinDistance;
        meowSource.maxDistance = meowMaxDistance;
    }

    void ConfigurePurrSource()
    {
        if (purrSource == null) return;
        purrSource.playOnAwake = false;
        purrSource.loop = true;
        purrSource.spatialBlend = 1f;
        purrSource.rolloffMode = AudioRolloffMode.Logarithmic;
        purrSource.minDistance = purrMinDistance;
        purrSource.maxDistance = purrMaxDistance;
        purrSource.clip = purrClip;
        purrSource.volume = 0f;
    }

    void EnsurePlayerReference()
    {
        if (playerTransform != null && playerTransform.gameObject.activeInHierarchy) return;
        GameObject player = GameObject.FindWithTag("Player");
        if (player == null) player = GameObject.Find("Mobile_FreeSample_male_1");
        if (player != null) playerTransform = player.transform;
    }

    void HandleCatInteractStarted()
    {
        isInteractingWithCat = true;
        PlayMeow(interactMeowVolume);
        nextMeowTimer = Random.Range(minMeowInterval, maxMeowInterval);
    }

    void HandleCatInteractEnded()
    {
        isInteractingWithCat = false;
        nextMeowTimer = Random.Range(minMeowInterval, maxMeowInterval);
    }

    bool IsGloballyMutedOrPaused()
    {
        if (Time.timeScale <= 0.0001f) return true;
        if (PauseMenuManager.isPaused) return true;
        if (EndingManager.isEndingActive) return true;
        if (FlowerBloomCinematic.isCinematicActive) return true;
        if (SceneFader.IsFading) return true;
        if (SleepDreamManager.Instance != null && SleepDreamManager.Instance.IsSleeping) return true;
        return false;
    }

    void Update()
    {
        if (inspectable != null)
        {
            isInteractingWithCat = inspectable.IsInspecting;
        }

        EnsurePlayerReference();
        bool globalBlock = IsGloballyMutedOrPaused();

        UpdatePurr(globalBlock);
        UpdateIdleMeow(globalBlock);
    }

    void UpdatePurr(bool globalBlock)
    {
        if (purrSource == null || purrClip == null) return;

        if (purrSource.clip != purrClip)
            purrSource.clip = purrClip;

        float targetVol = 0f;
        if (!globalBlock)
        {
            if (isInteractingWithCat)
            {
                targetVol = dialoguePurrVolume;
            }
            else if (enableProximityPurr && !NPCDialogue.isDialogueActive && !CozyDialogueUI.IsOpen && playerTransform != null)
            {
                float dist = Vector3.Distance(transform.position, playerTransform.position);
                if (dist <= proximityPurrRange)
                {
                    targetVol = proximityPurrVolume;
                }
            }
        }

        float fadeSpeed = 1f / Mathf.Max(0.1f, purrFadeDuration);
        currentPurrVolume = Mathf.MoveTowards(currentPurrVolume, targetVol, fadeSpeed * Time.unscaledDeltaTime);
        purrSource.volume = currentPurrVolume;

        if (currentPurrVolume > 0.001f)
        {
            if (!purrSource.isPlaying) purrSource.Play();
        }
        else if (purrSource.isPlaying && targetVol <= 0.0001f)
        {
            purrSource.Stop();
        }
    }

    void UpdateIdleMeow(bool globalBlock)
    {
        if (globalBlock || isInteractingWithCat) return;
        if (NPCDialogue.isDialogueActive || CozyDialogueUI.IsOpen) return;
        if (!HasAnyClip(meowClips)) return;

        nextMeowTimer -= Time.deltaTime;
        if (nextMeowTimer > 0f) return;

        nextMeowTimer = Random.Range(minMeowInterval, maxMeowInterval);

        if (onlyIdleMeowNearPlayer && playerTransform != null)
        {
            float dist = Vector3.Distance(transform.position, playerTransform.position);
            if (dist > meowMaxDistance + 3f) return;
        }

        PlayMeow(idleMeowVolume);
    }

    public void PlayMeow(float volume)
    {
        if (meowSource == null) EnsureAudioSources();
        AudioClip clip = PickMeowClip();
        if (clip == null || meowSource == null) return;

        meowSource.pitch = Random.Range(minPitch, maxPitch);
        meowSource.PlayOneShot(clip, Mathf.Clamp01(volume));
    }

    AudioClip PickMeowClip()
    {
        if (!HasAnyClip(meowClips)) return null;
        if (meowClips.Length == 1) return meowClips[0];

        int idx = Random.Range(0, meowClips.Length);
        if (idx == lastMeowIndex) idx = (idx + 1) % meowClips.Length;
        lastMeowIndex = idx;
        return meowClips[idx];
    }

    static bool HasAnyClip(AudioClip[] clips)
    {
        if (clips == null || clips.Length == 0) return false;
        for (int i = 0; i < clips.Length; i++)
        {
            if (clips[i] != null) return true;
        }
        return false;
    }
}
