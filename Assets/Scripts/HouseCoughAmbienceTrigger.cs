using UnityEngine;

[RequireComponent(typeof(AudioSource))]
[RequireComponent(typeof(SphereCollider))]
public class HouseCoughAmbienceTrigger : MonoBehaviour
{
    [Header("Öksürük Ses Klibi (Boşsa Resources/Audio/Ambience/amb_cough_girl aranır)")]
    public AudioClip coughClip;
    [Tooltip("Opsiyonel ek varyasyon klipleri")]
    public AudioClip[] extraVariations;

    [Header("Aşamaya Göre Aralıklar (Saniye)")]
    public float stage1MinInterval = 12f;
    public float stage1MaxInterval = 20f;
    [Range(0f, 1f)] public float stage1Volume = 0.65f;

    public float stage2MinInterval = 25f;
    public float stage2MaxInterval = 40f;
    [Range(0f, 1f)] public float stage2Volume = 0.42f;

    [Header("3D Alan & Pitch Ayarları")]
    public float triggerRadius = 9.5f;
    public float minAudioDistance = 2.5f;
    public float maxAudioDistance = 13f;
    public float minPitch = 0.94f;
    public float maxPitch = 1.06f;

    private AudioSource spatialSource;
    private SphereCollider triggerCollider;
    private Transform playerTransform;
    private bool playerInsideTrigger = false;
    private float nextCoughTimer = 0f;
    private int lastEvaluatedStage = -1;

    void Awake()
    {
        SetupComponents();
        LoadFallbackClipIfNeeded();
    }

    void OnValidate()
    {
        triggerRadius = Mathf.Max(1.5f, triggerRadius);
        minAudioDistance = Mathf.Max(0.5f, minAudioDistance);
        maxAudioDistance = Mathf.Max(minAudioDistance + 1f, maxAudioDistance);
        stage1MinInterval = Mathf.Max(2f, stage1MinInterval);
        stage1MaxInterval = Mathf.Max(stage1MinInterval, stage1MaxInterval);
        stage2MinInterval = Mathf.Max(2f, stage2MinInterval);
        stage2MaxInterval = Mathf.Max(stage2MinInterval, stage2MaxInterval);

        SphereCollider sc = GetComponent<SphereCollider>();
        if (sc != null)
        {
            sc.isTrigger = true;
            sc.radius = triggerRadius;
        }
    }

    void SetupComponents()
    {
        spatialSource = GetComponent<AudioSource>();
        if (spatialSource == null) spatialSource = gameObject.AddComponent<AudioSource>();
        spatialSource.playOnAwake = false;
        spatialSource.loop = false;
        spatialSource.spatialBlend = 1f;
        spatialSource.rolloffMode = AudioRolloffMode.Logarithmic;
        spatialSource.minDistance = minAudioDistance;
        spatialSource.maxDistance = maxAudioDistance;

        triggerCollider = GetComponent<SphereCollider>();
        if (triggerCollider == null) triggerCollider = gameObject.AddComponent<SphereCollider>();
        triggerCollider.isTrigger = true;
        triggerCollider.radius = triggerRadius;
    }

    void LoadFallbackClipIfNeeded()
    {
        if (coughClip != null) return;

        coughClip = Resources.Load<AudioClip>("Audio/Ambience/amb_cough_girl");
        if (coughClip == null) coughClip = Resources.Load<AudioClip>("Audio/amb_cough_girl");
        if (coughClip == null) coughClip = Resources.Load<AudioClip>("Audio/Ambience/cough");
        if (coughClip == null) coughClip = Resources.Load<AudioClip>("Audio/cough");
    }

    void OnTriggerEnter(Collider other)
    {
        if (IsPlayerCollider(other))
        {
            playerInsideTrigger = true;
            playerTransform = other.transform;
            // Bölgeye girince doğal kısa gecikmeyle ilk ipucu
            if (nextCoughTimer <= 0f || nextCoughTimer > 6f)
            {
                nextCoughTimer = Random.Range(2.5f, 5.5f);
            }
        }
    }

    void OnTriggerExit(Collider other)
    {
        if (IsPlayerCollider(other))
        {
            playerInsideTrigger = false;
        }
    }

    static bool IsPlayerCollider(Collider other)
    {
        if (other == null) return false;
        if (other.CompareTag("Player")) return true;
        if (other.GetComponentInParent<CharacterMovement>() != null) return true;
        return other.gameObject.name == "Mobile_FreeSample_male_1";
    }

    void EnsurePlayerReference()
    {
        if (playerTransform != null && playerTransform.gameObject.activeInHierarchy) return;
        GameObject player = GameObject.FindWithTag("Player");
        if (player == null) player = GameObject.Find("Mobile_FreeSample_male_1");
        if (player != null) playerTransform = player.transform;
    }

    int GetCurrentStoryStage()
    {
        if (GameManager.Instance != null)
            return Mathf.Clamp(GameManager.Instance.currentDay, 1, 4);
        if (WorldProgressionManager.Instance != null)
            return Mathf.Clamp(WorldProgressionManager.Instance.CurrentAppliedDay, 1, 4);
        return 1;
    }

    bool IsBlocked()
    {
        if (Time.timeScale <= 0.0001f) return true;
        if (PauseMenuManager.isPaused) return true;
        if (NPCDialogue.isDialogueActive || CozyDialogueUI.IsOpen) return true;
        if (FlowerBloomCinematic.isCinematicActive) return true;
        if (EndingManager.isEndingActive) return true;
        if (SceneFader.IsFading) return true;
        if (SleepDreamManager.Instance != null && SleepDreamManager.Instance.IsSleeping) return true;
        return false;
    }

    void Update()
    {
        AudioClip clip = PickClip();
        if (clip == null) return;

        int stage = GetCurrentStoryStage();
        // Stage 3–4: Kız iyileştiği için tamamen susar
        if (stage >= 3)
        {
            lastEvaluatedStage = stage;
            return;
        }

        if (lastEvaluatedStage != stage)
        {
            lastEvaluatedStage = stage;
            ResetTimerForStage(stage);
        }

        if (IsBlocked()) return;

        EnsurePlayerReference();
        bool inRange = playerInsideTrigger;
        if (!inRange && playerTransform != null)
        {
            inRange = Vector3.Distance(transform.position, playerTransform.position) <= triggerRadius;
        }

        if (!inRange) return;

        nextCoughTimer -= Time.deltaTime;
        if (nextCoughTimer <= 0f)
        {
            float baseVol = stage == 1 ? stage1Volume : stage2Volume;
            float ambiencePref = Mathf.Clamp01(PlayerPrefs.GetFloat(StoryAmbienceManager.PrefAmbienceVolume, 1f));
            spatialSource.pitch = Random.Range(minPitch, maxPitch);
            spatialSource.PlayOneShot(clip, baseVol * ambiencePref);

            ResetTimerForStage(stage);
        }
    }

    void ResetTimerForStage(int stage)
    {
        if (stage == 1)
            nextCoughTimer = Random.Range(stage1MinInterval, stage1MaxInterval);
        else
            nextCoughTimer = Random.Range(stage2MinInterval, stage2MaxInterval);
    }

    AudioClip PickClip()
    {
        bool hasExtras = extraVariations != null && extraVariations.Length > 0;
        if (!hasExtras) return coughClip;

        int total = (coughClip != null ? 1 : 0) + extraVariations.Length;
        int idx = Random.Range(0, total);
        if (coughClip != null)
        {
            if (idx == 0) return coughClip;
            AudioClip alt = extraVariations[idx - 1];
            return alt != null ? alt : coughClip;
        }

        for (int i = 0; i < extraVariations.Length; i++)
        {
            AudioClip alt = extraVariations[(idx + i) % extraVariations.Length];
            if (alt != null) return alt;
        }
        return null;
    }
}
