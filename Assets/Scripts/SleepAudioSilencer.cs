using System.Collections.Generic;
using UnityEngine;

// Uyurken arka plan seslerini (deniz, hayvanlar, kedi mırlaması, müzik vb.) yumuşakça susturur,
// uyanınca geri açar. Rüya sesi (SleepDreamManager'ın kendi kaynağı) ve arayüz sesleri hariç.
// Ortam katmanları StoryAmbienceManager'da ayrıca sıfırlanır.
public class SleepAudioSilencer : MonoBehaviour
{
    public float fadeOutSeconds = 1.2f;
    public float fadeInSeconds = 1.8f;

    private static SleepAudioSilencer instance;

    private class Entry
    {
        public AudioSource source;
        public float originalVolume;
        public bool wasMuted;
    }

    private readonly Dictionary<AudioSource, Entry> silenced = new Dictionary<AudioSource, Entry>();
    private bool sleeping;
    private float fade = 1f;   // 1 = tam ses, 0 = sessiz
    private float rescanTimer;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => instance = null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoInitialize()
    {
        if (instance != null) return;
        GameObject host = new GameObject("SleepAudioSilencer");
        instance = host.AddComponent<SleepAudioSilencer>();
        DontDestroyOnLoad(host);
    }

    void Update()
    {
        bool isSleeping = SleepDreamManager.Instance != null && SleepDreamManager.Instance.IsSleeping;
        float dt = Time.unscaledDeltaTime;

        if (isSleeping)
        {
            if (!sleeping) { sleeping = true; rescanTimer = 0f; }
            rescanTimer -= dt;
            if (rescanTimer <= 0f)
            {
                rescanTimer = 0.5f;   // uyku sırasında sahne değişirse yeni kaynakları da yakala
                CollectSources();
            }
            fade = Mathf.MoveTowards(fade, 0f, dt / Mathf.Max(0.01f, fadeOutSeconds));
        }
        else if (sleeping || silenced.Count > 0)
        {
            sleeping = false;
            fade = Mathf.MoveTowards(fade, 1f, dt / Mathf.Max(0.01f, fadeInSeconds));
        }
        else
        {
            return;
        }

        Apply();

        if (!sleeping && fade >= 1f) Restore();
    }

    void CollectSources()
    {
        foreach (AudioSource src in FindObjectsByType<AudioSource>(FindObjectsSortMode.None))
        {
            if (src == null || silenced.ContainsKey(src) || IsExempt(src)) continue;
            silenced[src] = new Entry { source = src, originalVolume = src.volume, wasMuted = src.mute };
        }
    }

    static bool IsExempt(AudioSource src)
    {
        if (src.GetComponent<UIFeedback>() != null) return true;
        if (src.GetComponentInParent<StoryAmbienceManager>() != null) return true;   // kendi kazancıyla susuyor
        SleepDreamManager sleep = SleepDreamManager.Instance;
        if (sleep != null && (src == sleep.audioSource || src.transform.IsChildOf(sleep.transform))) return true;
        return false;
    }

    void Apply()
    {
        foreach (Entry e in silenced.Values)
        {
            if (e.source == null) continue;
            e.source.volume = e.originalVolume * fade;
            // Sesini her kare kendisi ayarlayan kaynaklar için: tamamen kısılınca sustur
            e.source.mute = e.wasMuted || fade <= 0.001f;
        }
    }

    void Restore()
    {
        foreach (Entry e in silenced.Values)
        {
            if (e.source == null) continue;
            e.source.volume = e.originalVolume;
            e.source.mute = e.wasMuted;
        }
        silenced.Clear();
    }
}
