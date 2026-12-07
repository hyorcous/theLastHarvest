using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

namespace AdaptiveMusic
{
    /// <summary>
    /// Adaptif müzik sisteminin beyni.
    ///
    /// 1) MusicZone'lar oyuncunun hangi bölgeye girip çıktığını bildirir.
    /// 2) Yönetici, oyuncunun içinde bulunduğu bölgeler arasından geçerli olanı seçer
    ///    (önce öncelik, eşitse en son girilen).
    /// 3) Geçerli bölge değişince "nereden -> nereye" çiftine uyan geçiş kuralını bulur
    ///    ve üç teknikten birini uygular:
    ///      - Crossfade  : yeni parça açılırken eski kısılır.
    ///      - BeatSynced : yeni parça bir sonraki ölçü/vuruş başında başlar (iMUSE tarzı).
    ///      - Layered    : aynı parçanın katmanları açılır/kapanır.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    [DisallowMultipleComponent]
    public class AdaptiveMusicManager : MonoBehaviour
    {
        public static AdaptiveMusicManager Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Instance = null;

        [Header("Geçiş kuralları (bölge çiftine göre)")]
        public List<MusicTransitionRule> transitions = new List<MusicTransitionRule>();

        [Header("Kural bulunamazsa kullanılacak geçiş")]
        public MusicTransitionType defaultType = MusicTransitionType.Crossfade;
        [Min(0f)] public float defaultDuration = 2f;
        public BeatSyncPoint defaultSyncPoint = BeatSyncPoint.NextBar;

        [Header("Genel")]
        [Range(0f, 1f)] public float masterVolume = 0.8f;
        [Min(0f)] public float initialFadeIn = 1.5f;

        [Tooltip("Zamanlanmış başlatmalarda ses motoruna bırakılan pay (sn). Çok küçük olursa ses geç kalabilir.")]
        [Min(0.02f)] public float scheduleLookahead = 0.1f;

        [Tooltip("Bir cue'nun en fazla kaç katmanı olabilir (kanal başına AudioSource sayısı).")]
        [Range(1, 8)] public int maxLayers = 4;

        public AudioMixerGroup output;
        public string playerTag = "Player";
        public bool logToConsole = true;

        // ------------------------------------------------------------------ durum
        public MusicZone CurrentZone { get; private set; }
        public MusicZone PreviousZone { get; private set; }
        public MusicDeck ActiveDeck { get; private set; }
        public IReadOnlyList<MusicDeck> Decks => decks;
        public IReadOnlyList<MusicZone> OccupiedZones => occupied;

        /// <summary>Ritme bağlı geçiş planlandı ama henüz gerçekleşmedi mi?</summary>
        public bool HasPendingSwitch => pendingFrom != null;
        public double PendingSwitchDsp { get; private set; }
        public MusicDeck PendingFromDeck => pendingFrom;

        /// <summary>Şu anda gerçekten duyulan ana kanal (bekleyen geçiş varsa hâlâ eskisi).</summary>
        public MusicDeck AudibleDeck =>
            HasPendingSwitch && AudioSettings.dspTime < PendingSwitchDsp ? pendingFrom : ActiveDeck;

        public IReadOnlyList<TransitionRecord> History => history;
        public TransitionRecord LastTransition => history.Count > 0 ? history[history.Count - 1] : null;
        public event Action<TransitionRecord> TransitionStarted;

        const int DeckCount = 3;    // aktif + sönen + planlanan
        const int MaxHistory = 8;

        readonly List<MusicDeck> decks = new List<MusicDeck>();
        readonly List<MusicZone> occupied = new List<MusicZone>();
        readonly List<TransitionRecord> history = new List<TransitionRecord>();
        MusicDeck pendingFrom;

        // ------------------------------------------------------------------ yaşam döngüsü
        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning("Sahnede birden fazla AdaptiveMusicManager var, fazlası siliniyor.", this);
                Destroy(gameObject);
                return;
            }
            Instance = this;

            for (int i = 0; i < DeckCount; i++)
                decks.Add(new MusicDeck(transform, "Deck " + (i + 1), maxLayers, output));
        }

        IEnumerator Start()
        {
            // Oyuncu bir trigger'ın içinde doğarsa bazı durumlarda OnTriggerEnter gelmeyebilir.
            // İki fizik adımı bekleyip hâlâ bölge yoksa elle kontrol ediyoruz.
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            if (CurrentZone != null) yield break;

            var player = GameObject.FindWithTag(playerTag);
            if (player == null) yield break;
            Vector3 p = player.transform.position + Vector3.up * 0.5f;
            foreach (var z in MusicZone.All)
                if (z != null && z.ContainsPoint(p))
                    EnterZone(z);
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Update()
        {
            double dsp = AudioSettings.dspTime;
            float dt = Time.unscaledDeltaTime;

            if (pendingFrom != null && dsp >= PendingSwitchDsp)
                pendingFrom = null; // planlanan geçiş gerçekleşti

            foreach (var d in decks)
                d.Tick(dt, dsp, masterVolume);
        }

        // ------------------------------------------------------------------ bölge takibi
        public void EnterZone(MusicZone zone)
        {
            if (zone == null) return;
            occupied.Remove(zone);
            occupied.Add(zone);
            Reevaluate();
        }

        public void ExitZone(MusicZone zone)
        {
            if (occupied.Remove(zone))
                Reevaluate();
        }

        void Reevaluate()
        {
            MusicZone best = null;
            // Sondan başa: eşit öncelikte en son girilen kazanır.
            for (int i = occupied.Count - 1; i >= 0; i--)
            {
                var z = occupied[i];
                if (z == null) { occupied.RemoveAt(i); continue; }
                if (best == null || z.priority > best.priority) best = z;
            }

            // Hiçbir bölgede değilsek son müzik çalmaya devam eder.
            if (best == null || best == CurrentZone) return;
            ChangeZone(best);
        }

        // ------------------------------------------------------------------ geçişler
        void ChangeZone(MusicZone to)
        {
            var from = CurrentZone;
            PreviousZone = from;
            CurrentZone = to;

            bool cancelled = CancelPendingSwitch();

            if (to.cue == null || to.cue.LayerCount == 0)
            {
                foreach (var d in decks) if (d.IsPlaying) d.FadeGain(0f, defaultDuration);
                Record(from, to, MusicTransitionType.Crossfade, defaultDuration, defaultSyncPoint, "bölgenin müziği yok, sessizlik");
                return;
            }

            if (to.cue.LayerCount > maxLayers)
                Debug.LogWarning($"'{to.cue.name}' {to.cue.LayerCount} katmanlı ama maxLayers = {maxLayers}. Fazla katmanlar çalınmayacak.", to.cue);

            if (ActiveDeck == null || !ActiveDeck.IsPlaying)
            {
                StartFresh(to, initialFadeIn);
                Record(from, to, MusicTransitionType.Crossfade, initialFadeIn, defaultSyncPoint, "ilk müzik");
                return;
            }

            ResolveRule(from, to, out var type, out var duration, out var sync);

            string note = null;
            bool sameCue = ActiveDeck.Cue == to.cue;
            if (type == MusicTransitionType.Layered && !sameCue)
            {
                type = MusicTransitionType.Crossfade;
                note = "farklı parça: katmanlı yerine crossfade";
            }
            else if (type != MusicTransitionType.Layered && sameCue)
            {
                type = MusicTransitionType.Layered;
                note = cancelled
                    ? "bekleyen ritme bağlı geçiş iptal edildi, parça değişmedi"
                    : "aynı parça: yeniden başlatmak yerine katman değişimi";
            }

            switch (type)
            {
                case MusicTransitionType.Crossfade: DoCrossfade(to, duration); break;
                case MusicTransitionType.BeatSynced: DoBeatSynced(to, duration, sync); break;
                case MusicTransitionType.Layered: DoLayered(to, duration); break;
            }

            Record(from, to, type, duration, sync, note);
        }

        void ResolveRule(MusicZone from, MusicZone to, out MusicTransitionType type, out float duration, out BeatSyncPoint sync)
        {
            foreach (var r in transitions)
            {
                if (r != null && r.Matches(from, to))
                {
                    type = r.type;
                    duration = r.duration;
                    sync = r.syncPoint;
                    return;
                }
            }
            type = defaultType;
            duration = defaultDuration;
            sync = defaultSyncPoint;
        }

        void StartFresh(MusicZone to, float fadeIn)
        {
            var deck = AcquireDeck();
            deck.Play(to.cue, AudioSettings.dspTime + scheduleLookahead, to, 0f);
            deck.FadeGain(1f, fadeIn);
            foreach (var d in decks)
                if (d != deck && d.IsPlaying) d.FadeGain(0f, fadeIn);
            ActiveDeck = deck;
        }

        /// <summary>(a) Yatay geçiş: eski parça kısılırken yeni parça açılır.</summary>
        void DoCrossfade(MusicZone to, float duration)
        {
            // Oyuncu hızlıca geri döndüyse eski parça hâlâ sönüyor olabilir: onu yeniden aç.
            MusicDeck incoming = null;
            foreach (var d in decks)
                if (d != ActiveDeck && d.IsPlaying && d.Cue == to.cue) { incoming = d; break; }

            if (incoming != null)
                incoming.SetLayersFor(to, duration);
            else
            {
                incoming = AcquireDeck();
                incoming.Play(to.cue, AudioSettings.dspTime + scheduleLookahead, to, 0f);
            }

            incoming.FadeGain(1f, duration);
            foreach (var d in decks)
                if (d != incoming && d.IsPlaying) d.FadeGain(0f, duration);

            ActiveDeck = incoming;
        }

        /// <summary>
        /// (b) Ritme bağlı geçiş: yeni parça, çalan parçanın bir sonraki ölçü (veya vuruş)
        /// başında başlar; eski parça tam o anda kısa bir fade ile kesilir.
        /// Monkey Island 2'deki iMUSE sisteminin temel fikri budur.
        /// </summary>
        void DoBeatSynced(MusicZone to, float fadeOut, BeatSyncPoint sync)
        {
            var current = ActiveDeck;
            double boundary = current.NextBoundary(AudioSettings.dspTime + scheduleLookahead, sync);

            var incoming = AcquireDeck();
            incoming.Play(to.cue, boundary, to, 1f);

            current.FadeGain(0f, Mathf.Max(0.02f, fadeOut), boundary);
            foreach (var d in decks)
                if (d != current && d != incoming && d.IsPlaying) d.FadeGain(0f, 0.5f);

            pendingFrom = current;
            PendingSwitchDsp = boundary;
            ActiveDeck = incoming;
        }

        /// <summary>(c) Dikey / katmanlı geçiş: aynı parça devam eder, katmanlar açılır/kapanır.</summary>
        void DoLayered(MusicZone to, float duration)
        {
            ActiveDeck.SetLayersFor(to, duration);
            ActiveDeck.FadeGain(1f, duration);
        }

        /// <summary>Ritme bağlı geçiş henüz gerçekleşmeden bölge yine değişirse planı iptal eder.</summary>
        bool CancelPendingSwitch()
        {
            if (pendingFrom == null) return false;
            bool cancelled = false;

            if (AudioSettings.dspTime < PendingSwitchDsp)
            {
                ActiveDeck.Stop();               // planlanan (henüz başlamamış) parça
                ActiveDeck = pendingFrom;        // eski parça çalmaya devam etsin
                ActiveDeck.FadeGain(1f, 0.1f);   // gecikmeli fade-out'u iptal et
                cancelled = true;
            }
            pendingFrom = null;
            return cancelled;
        }

        MusicDeck AcquireDeck()
        {
            foreach (var d in decks)
                if (!d.IsPlaying) return d;

            // Boş kanal yoksa aktif/bekleyen olmayan en sessiz kanalı kullan.
            MusicDeck best = null;
            foreach (var d in decks)
                if (d != ActiveDeck && d != pendingFrom && (best == null || d.Gain < best.Gain))
                    best = d;
            if (best == null)
                foreach (var d in decks)
                    if (d != ActiveDeck) { best = d; break; }

            best.Stop();
            return best;
        }

        void Record(MusicZone from, MusicZone to, MusicTransitionType type, float duration, BeatSyncPoint sync, string note)
        {
            var rec = new TransitionRecord
            {
                fromName = from != null ? from.zoneName : "(başlangıç)",
                toName = to != null ? to.zoneName : "-",
                type = type,
                duration = duration,
                syncPoint = sync,
                note = note,
                time = Time.time
            };
            history.Add(rec);
            if (history.Count > MaxHistory) history.RemoveAt(0);

            if (logToConsole) Debug.Log("[AdaptifMüzik] " + rec.Describe());
            TransitionStarted?.Invoke(rec);
        }
    }
}
