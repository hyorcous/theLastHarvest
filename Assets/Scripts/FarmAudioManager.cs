using System.Collections.Generic;
using UnityEngine;

public class FarmAudioManager : MonoBehaviour
{
    public static FarmAudioManager Instance { get; private set; }

    [Header("Tarım Ses Efektleri (Birden Fazla Varyasyon Destekler)")]
    public AudioClip[] hoeClips;
    public AudioClip[] seedClips;
    public AudioClip[] waterClips;
    public AudioClip[] harvestClips;
    [Tooltip("Çapa sesi diğer efektlere göre yüksek kaldığı için ayrı çarpan.")]
    [Range(0f, 1f)] public float hoeVolume = 0.4f;

    [Header("Temizlik ve Tamir Sesleri")]
    public AudioClip[] weedClearClips;
    public AudioClip[] repairClips;

    [Header("Sinematik Ses Efektleri")]
    public AudioClip flowerBloomClip;
    public AudioClip questCompleteClip;

    [Header("Adım Sesleri (Yüzeye Göre Varyasyon Destekler)")]
    public AudioClip[] grassFootstepClips;
    public AudioClip[] dirtFootstepClips;
    public AudioClip[] stoneFootstepClips;
    public AudioClip[] woodFootstepClips;
    [Range(0f, 1f)] public float footstepVolume = 0.65f;

    [Header("Ses Ayarları")]
    [Range(0f, 1f)] public float sfxVolume = 1f;
    public float minPitch = 0.92f;
    public float maxPitch = 1.08f;

    private AudioSource sfxSource;
    private readonly Dictionary<FootstepSurface, AudioClip> lastPlayedFootstep = new Dictionary<FootstepSurface, AudioClip>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        Instance = null;
    }

    public static FarmAudioManager EnsureInstance()
    {
        if (Instance != null) return Instance;

        FarmAudioManager existing = FindAnyObjectByType<FarmAudioManager>();
        if (existing != null)
        {
            Instance = existing;
            if (existing.transform.parent != null) existing.transform.SetParent(null);
            DontDestroyOnLoad(existing.gameObject);
            return Instance;
        }

        GameObject host = new GameObject("FarmAudioManager");
        Instance = host.AddComponent<FarmAudioManager>();
        DontDestroyOnLoad(host);
        return Instance;
    }

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            if (GetComponent<GameManager>() != null)
                Destroy(this);
            else
                Destroy(gameObject);
            return;
        }

        Instance = this;
        if (transform.parent != null) transform.SetParent(null);
        DontDestroyOnLoad(gameObject);

        SetupAudioSource();
        LoadFallbackClipsFromResources();
    }

    void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    void SetupAudioSource()
    {
        sfxSource = GetComponent<AudioSource>();
        if (sfxSource == null)
        {
            sfxSource = gameObject.AddComponent<AudioSource>();
        }

        sfxSource.playOnAwake = false;
        sfxSource.loop = false;
        sfxSource.spatialBlend = 0f;
    }

    void LoadFallbackClipsFromResources()
    {
        LoadFallbackClipIfEmpty(ref hoeClips, "Audio/hoe");
        LoadFallbackClipIfEmpty(ref seedClips, "Audio/seed");
        LoadFallbackClipIfEmpty(ref waterClips, "Audio/water");
        LoadFallbackClipIfEmpty(ref harvestClips, "Audio/harvest");

        LoadFallbackClipIfEmpty(ref weedClearClips, "Audio/weed_clear");
        LoadFallbackClipIfEmpty(ref repairClips, "Audio/repair");

        if (flowerBloomClip == null)
        {
            flowerBloomClip = Resources.Load<AudioClip>("Audio/flower_bloom");
        }

        if (questCompleteClip == null)
        {
            questCompleteClip = Resources.Load<AudioClip>("Audio/quest_complete");
        }

        LoadFallbackClipIfEmpty(ref grassFootstepClips, "Audio/step_grass");
        LoadFallbackClipIfEmpty(ref dirtFootstepClips, "Audio/step_dirt");
        LoadFallbackClipIfEmpty(ref stoneFootstepClips, "Audio/step_stone");
        LoadFallbackClipIfEmpty(ref woodFootstepClips, "Audio/step_wood");
    }

    static void LoadFallbackClipIfEmpty(ref AudioClip[] clips, string resourcePath)
    {
        if (HasAnyValidClip(clips)) return;

        AudioClip loaded = Resources.Load<AudioClip>(resourcePath);
        if (loaded != null)
        {
            clips = new AudioClip[] { loaded };
        }
    }

    static bool HasAnyValidClip(AudioClip[] clips)
    {
        if (clips == null || clips.Length == 0) return false;
        for (int i = 0; i < clips.Length; i++)
        {
            if (clips[i] != null) return true;
        }
        return false;
    }

    public void PlayHoe() => PlayRandomClip(hoeClips, hoeVolume);
    public void PlaySeed() => PlayRandomClip(seedClips);
    public void PlayWater() => PlayRandomClip(waterClips);
    public void PlayHarvest() => PlayRandomClip(harvestClips);

    public void PlayWeedClear()
    {
        if (HasAnyValidClip(weedClearClips))
            PlayRandomClip(weedClearClips);
        else
            PlayHarvest();
    }

    public void PlayRepair() => PlayRandomClip(repairClips);

    public void PlayFlowerBloom()
    {
        if (sfxSource == null || flowerBloomClip == null) return;
        sfxSource.pitch = 1f;
        sfxSource.PlayOneShot(flowerBloomClip, sfxVolume);
    }

    public void PlayQuestComplete()
    {
        if (sfxSource == null || questCompleteClip == null) return;
        sfxSource.pitch = 1f;
        sfxSource.PlayOneShot(questCompleteClip, sfxVolume);
    }

    public void PlayFootstep(FootstepSurface surface)
    {
        if (sfxSource == null) return;

        AudioClip[] clips = GetFootstepClipsForSurface(surface);
        if (clips == null || clips.Length == 0) return;

        List<AudioClip> validClips = new List<AudioClip>();
        for (int i = 0; i < clips.Length; i++)
        {
            if (clips[i] != null) validClips.Add(clips[i]);
        }

        if (validClips.Count == 0) return;

        AudioClip chosen;
        if (validClips.Count == 1)
        {
            chosen = validClips[0];
        }
        else
        {
            lastPlayedFootstep.TryGetValue(surface, out AudioClip previous);
            int idx = Random.Range(0, validClips.Count);
            if (validClips[idx] == previous)
            {
                idx = (idx + 1 + Random.Range(0, validClips.Count - 1)) % validClips.Count;
            }
            chosen = validClips[idx];
        }

        lastPlayedFootstep[surface] = chosen;

        sfxSource.pitch = Random.Range(0.90f, 1.10f);
        float variedVolume = footstepVolume * Random.Range(0.85f, 1.0f);
        sfxSource.PlayOneShot(chosen, variedVolume);
    }

    AudioClip[] GetFootstepClipsForSurface(FootstepSurface surface)
    {
        switch (surface)
        {
            case FootstepSurface.Dirt: return dirtFootstepClips;
            case FootstepSurface.Stone: return stoneFootstepClips;
            case FootstepSurface.Wood: return woodFootstepClips;
            default: return grassFootstepClips;
        }
    }

    void PlayRandomClip(AudioClip[] clips, float volumeScale = 1f)
    {
        if (sfxSource == null || clips == null || clips.Length == 0) return;

        List<AudioClip> validClips = null;
        AudioClip singleClip = null;

        for (int i = 0; i < clips.Length; i++)
        {
            if (clips[i] == null) continue;

            if (singleClip == null && validClips == null)
            {
                singleClip = clips[i];
            }
            else
            {
                if (validClips == null)
                {
                    validClips = new List<AudioClip> { singleClip };
                }
                validClips.Add(clips[i]);
            }
        }

        AudioClip chosen = validClips != null
            ? validClips[Random.Range(0, validClips.Count)]
            : singleClip;

        if (chosen == null) return;

        sfxSource.pitch = Random.Range(minPitch, maxPitch);
        sfxSource.PlayOneShot(chosen, sfxVolume * volumeScale);
    }
}
