using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// Ana menü ve intro sahnelerinin arka plan sesi (StoryAmbienceManager bu iki sahneyi bilerek susturuyor).
//  - MainMenu: deniz dalgaları + hafif sabah esintisi
//  - IntroScene: gece ambiyansı + kısık deniz
// Sahneye girince yavaşça açılır, başka sahneye geçince yumuşakça söner.
// Ana menü sahnesinde AudioListener olmadığı için, sahnede hiç yoksa geçici bir tane ekler.
public class MenuIntroAmbience : MonoBehaviour
{
    private struct Layer
    {
        public string clip;
        public float volume;
        public Layer(string clip, float volume) { this.clip = clip; this.volume = volume; }
    }

    private static readonly Dictionary<string, Layer[]> SceneLayers = new Dictionary<string, Layer[]>
    {
        { "MainMenu", new[] {
            new Layer("Audio/Ambience/wave", 0.35f),
            new Layer("Audio/Ambience/freesound_community-morning-breeze-and-birds-35105", 0.22f) } },
        { "IntroScene", new[] {
            new Layer("Audio/Ambience/freesound_community-night-ambience-17064", 0.45f),
            new Layer("Audio/Ambience/wave", 0.15f) } },
    };

    public float fadeInSeconds = 2.5f;
    public float fadeOutSeconds = 1.8f;

    private static MenuIntroAmbience instance;

    private class Channel
    {
        public AudioSource source;
        public float target;
    }

    private readonly Dictionary<string, Channel> channels = new Dictionary<string, Channel>();
    private AudioListener fallbackListener;
    private float listenerCheckTimer;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => instance = null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoInitialize()
    {
        if (instance != null) return;
        GameObject host = new GameObject("MenuIntroAmbience");
        instance = host.AddComponent<MenuIntroAmbience>();
        DontDestroyOnLoad(host);
    }

    void Awake()
    {
        // Ana ses ayarı oyun sahnelerinde uygulanıyor; menüde de geçerli olsun
        AudioListener.volume = Mathf.Clamp01(PlayerPrefs.GetFloat(PauseMenuManager.PrefMasterVolume, PauseMenuManager.DefaultMasterVolume));
        SceneManager.activeSceneChanged += OnActiveSceneChanged;
        ApplyScene(SceneManager.GetActiveScene().name);
    }

    void OnDestroy()
    {
        SceneManager.activeSceneChanged -= OnActiveSceneChanged;
    }

    void OnActiveSceneChanged(Scene from, Scene to)
    {
        ApplyScene(to.name);
        listenerCheckTimer = 0f;
    }

    void ApplyScene(string sceneName)
    {
        // Önce hepsini söndürmeye ayarla, sonra bu sahnenin katmanlarını aç
        foreach (Channel ch in channels.Values) ch.target = 0f;

        if (!SceneLayers.TryGetValue(sceneName, out Layer[] layers)) return;
        foreach (Layer layer in layers)
        {
            if (!channels.TryGetValue(layer.clip, out Channel ch))
            {
                AudioClip clip = Resources.Load<AudioClip>(layer.clip);
                if (clip == null) continue;
                AudioSource src = gameObject.AddComponent<AudioSource>();
                src.clip = clip;
                src.loop = true;
                src.playOnAwake = false;
                src.spatialBlend = 0f;
                src.volume = 0f;
                ch = new Channel { source = src };
                channels[layer.clip] = ch;
            }
            ch.target = layer.volume;
            if (!ch.source.isPlaying) ch.source.Play();
        }
    }

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        foreach (Channel ch in channels.Values)
        {
            if (ch.source == null) continue;
            float seconds = ch.target > ch.source.volume ? fadeInSeconds : fadeOutSeconds;
            float rate = Mathf.Max(ch.target, ch.source.volume, 0.05f) / Mathf.Max(0.01f, seconds);
            ch.source.volume = Mathf.MoveTowards(ch.source.volume, ch.target, rate * dt);
            if (ch.target <= 0f && ch.source.volume <= 0.0001f && ch.source.isPlaying) ch.source.Stop();
        }

        listenerCheckTimer -= dt;
        if (listenerCheckTimer <= 0f)
        {
            listenerCheckTimer = 0.5f;
            EnsureListener();
        }
    }

    // Sahnede başka AudioListener yoksa ses duyulmaz; o durumda geçici bir tane aç, varsa kendini kapat
    void EnsureListener()
    {
        bool otherListener = false;
        foreach (AudioListener l in FindObjectsByType<AudioListener>(FindObjectsSortMode.None))
        {
            if (l != fallbackListener && l.isActiveAndEnabled) { otherListener = true; break; }
        }

        if (otherListener)
        {
            if (fallbackListener != null) fallbackListener.enabled = false;
        }
        else
        {
            if (fallbackListener == null) fallbackListener = gameObject.AddComponent<AudioListener>();
            fallbackListener.enabled = true;
        }
    }
}
