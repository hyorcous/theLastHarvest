using UnityEngine;

// Karnaval kutlamasının müziği (Resources/Audio/Music/carnival_party).
//  - Parça 128 BPM; ilk 8 ölçüsü (15 sn) enerjik, sonrası sönüyor. Bu yüzden 15. saniyede
//    ikinci kaynak baştan girer, eskisi kısa sürede söner: kesintisiz ve ritimde döngü.
//  - Alandan uzaklaştıkça kısılır; diyalog ve duraklatmada geri çekilir; uyku ve finalde susar.
// Ana ses ayarı AudioListener üzerinden zaten uygulanır.
public class CarnivalMusic : MonoBehaviour
{
    public const float PhraseSeconds = 7.5f; // 4 ölçü; konfeti patlamaları buna oturur
    private const double LoopSeconds = 15.0;
    private const float TailFadeSeconds = 0.5f;

    private const float Volume = 0.45f;
    private const float FullDistance = 14f;
    private const float SilentDistance = 42f;

    private readonly AudioSource[] sources = new AudioSource[2];
    private readonly double[] startTimes = new double[2];
    private int current;
    private bool playing;
    private float gain;
    private Vector3 center;
    private Transform player;

    // Çalan döngünün içindeki konum (sn); çalmıyorsa -1
    public float LoopTime => playing ? Mathf.Max(0f, (float)(AudioSettings.dspTime - startTimes[current])) : -1f;

    public void Begin(Vector3 areaCenter)
    {
        center = areaCenter;
        if (playing) return;

        if (sources[0] == null)
        {
            AudioClip clip = Resources.Load<AudioClip>("Audio/Music/carnival_party");
            if (clip == null)
            {
                Debug.LogWarning("[CarnivalMusic] Resources/Audio/Music/carnival_party bulunamadı.");
                return;
            }
            for (int i = 0; i < sources.Length; i++)
            {
                sources[i] = gameObject.AddComponent<AudioSource>();
                sources[i].clip = clip;
                sources[i].playOnAwake = false;
                sources[i].loop = false;
                sources[i].spatialBlend = 0f;
                sources[i].volume = 0f;
            }
        }

        playing = true;
        current = 0;
        gain = TargetGain();
        Schedule(0, AudioSettings.dspTime + 0.1);
        Schedule(1, startTimes[0] + LoopSeconds);
        ApplyVolumes();
    }

    public void End()
    {
        playing = false;
        foreach (AudioSource s in sources) if (s != null) s.Stop();
    }

    void Schedule(int index, double when)
    {
        startTimes[index] = when;
        sources[index].Stop();
        sources[index].PlayScheduled(when);
    }

    void Update()
    {
        if (!playing) return;

        double now = AudioSettings.dspTime;
        int other = 1 - current;
        if (now >= System.Math.Max(startTimes[0], startTimes[1]) + LoopSeconds)
        {
            // Uzun bir takılmadan sonra iki kaynak da geride kaldı: baştan kur
            current = 0;
            Schedule(0, now + 0.05);
            Schedule(1, startTimes[0] + LoopSeconds);
        }
        else if (now >= startTimes[other] && startTimes[other] > startTimes[current])
        {
            current = other;
        }
        else if (startTimes[other] < startTimes[current] && now >= startTimes[current] + TailFadeSeconds)
        {
            // Eski kaynak söndü, bir sonraki tur için sıraya koy
            Schedule(other, startTimes[current] + LoopSeconds);
        }

        gain = Mathf.MoveTowards(gain, TargetGain(), Time.unscaledDeltaTime * 0.6f);
        ApplyVolumes();
    }

    void ApplyVolumes()
    {
        double now = AudioSettings.dspTime;
        for (int i = 0; i < sources.Length; i++)
        {
            float past = (float)(now - (startTimes[i] + LoopSeconds));
            sources[i].volume = gain * Mathf.Clamp01(1f - past / TailFadeSeconds);
        }
    }

    float TargetGain()
    {
        if (EndingManager.isEndingActive || SceneFader.IsFading) return 0f;
        if (SleepDreamManager.Instance != null && SleepDreamManager.Instance.IsSleeping) return 0f;

        if (player == null || !player.gameObject.activeInHierarchy)
        {
            GameObject go = GameObject.FindWithTag("Player");
            player = go != null ? go.transform : null;
        }

        float target = Volume;
        if (player != null)
        {
            Vector3 d = player.position - center;
            d.y = 0f;
            float near = Mathf.InverseLerp(SilentDistance, FullDistance, d.magnitude);
            target *= near * near;
        }
        if (CozyDialogueUI.IsOpen) target *= 0.5f;
        if (PauseMenuManager.isPaused) target *= 0.4f;
        return target;
    }
}
