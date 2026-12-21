using UnityEngine;

[RequireComponent(typeof(AudioSource))]
public class FarmAnimalAudio : MonoBehaviour
{
    [Header("Hayvan Ses Klipleri")]
    public AudioClip[] vocalClips;

    [Header("Zamanlama & 3D Mesafe Ayarları")]
    [Range(0f, 1f)] public float volume = 0.65f;
    public float minInterval = 16f;
    public float maxInterval = 32f;
    public float minDistance = 2.5f;
    public float maxDistance = 18f;
    public float minPitch = 0.93f;
    public float maxPitch = 1.07f;
    [Tooltip("Açıkken oyuncu duyma mesafesi dışındaysa ses kaynağı boşa tetiklenmez.")]
    public bool onlyPlayWithinHearingRange = true;

    private AudioSource spatialSource;
    private Transform playerTransform;
    private float nextVocalTimer = 0f;
    private int lastClipIndex = -1;

    void Awake()
    {
        EnsureAudioSource();
    }

    void Start()
    {
        EnsurePlayerReference();
        // Sahne açılışında tüm hayvanlar aynı saniyede bağırmasın diye rastgele başlangıç ofseti
        nextVocalTimer = Random.Range(3.5f, Mathf.Max(5f, minInterval));
    }

    void OnValidate()
    {
        minInterval = Mathf.Max(2f, minInterval);
        maxInterval = Mathf.Max(minInterval, maxInterval);
        minDistance = Mathf.Max(0.5f, minDistance);
        maxDistance = Mathf.Max(minDistance + 1f, maxDistance);
    }

    public void EnsureAudioSource()
    {
        spatialSource = GetComponent<AudioSource>();
        if (spatialSource == null) spatialSource = gameObject.AddComponent<AudioSource>();
        spatialSource.playOnAwake = false;
        spatialSource.loop = false;
        spatialSource.spatialBlend = 1f;
        spatialSource.rolloffMode = AudioRolloffMode.Logarithmic;
        spatialSource.minDistance = minDistance;
        spatialSource.maxDistance = maxDistance;
    }

    void EnsurePlayerReference()
    {
        if (playerTransform != null && playerTransform.gameObject.activeInHierarchy) return;
        GameObject player = GameObject.FindWithTag("Player");
        if (player == null) player = GameObject.Find("Mobile_FreeSample_male_1");
        if (player != null) playerTransform = player.transform;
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
        if (!HasAnyClip(vocalClips)) return;
        if (IsBlocked()) return;

        nextVocalTimer -= Time.deltaTime;
        if (nextVocalTimer > 0f) return;

        nextVocalTimer = Random.Range(minInterval, maxInterval);

        EnsurePlayerReference();
        if (onlyPlayWithinHearingRange && playerTransform != null)
        {
            float dist = Vector3.Distance(transform.position, playerTransform.position);
            if (dist > maxDistance + 4f) return;
        }

        PlayVocalNow();
    }

    public void PlayVocalNow()
    {
        if (spatialSource == null) EnsureAudioSource();
        AudioClip clip = PickClip();
        if (clip == null || spatialSource == null) return;

        spatialSource.pitch = Random.Range(minPitch, maxPitch);
        spatialSource.PlayOneShot(clip, Mathf.Clamp01(volume));
    }

    AudioClip PickClip()
    {
        if (!HasAnyClip(vocalClips)) return null;
        if (vocalClips.Length == 1) return vocalClips[0];

        int idx = Random.Range(0, vocalClips.Length);
        if (idx == lastClipIndex) idx = (idx + 1) % vocalClips.Length;
        lastClipIndex = idx;
        return vocalClips[idx];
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
