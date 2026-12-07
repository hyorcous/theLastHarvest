using UnityEngine;

namespace AdaptiveMusic
{
    /// <summary>
    /// Bir müzik parçası. Tek bir dosya olabilir ya da aynı uzunlukta birden fazla
    /// katmandan (stem) oluşabilir. Katmanlar her zaman birlikte, örnek-doğruluğunda
    /// senkron başlatılır; bölgeler hangi katmanların duyulacağını seçer.
    /// </summary>
    [CreateAssetMenu(menuName = "Adaptif Müzik/Music Cue", fileName = "NewMusicCue")]
    public class MusicCue : ScriptableObject
    {
        [Tooltip("Debug ekranında görünecek ad")]
        public string displayName = "Yeni Parça";

        [Tooltip("Katmanlar (stem). Hepsi AYNI UZUNLUKTA olmalı. Tek parça müzik için tek eleman yeterli.")]
        public AudioClip[] layers = new AudioClip[1];

        [Tooltip("İsteğe bağlı katman adları (Bas, Davul...). Boşsa dosya adı kullanılır.")]
        public string[] layerNames;

        [Header("Ritim bilgisi (ritme bağlı geçişler için)")]
        [Min(1f)] public float bpm = 120f;
        [Min(1)] public int beatsPerBar = 4;

        [Range(0f, 1f)] public float volume = 1f;

        public int LayerCount => layers == null ? 0 : layers.Length;
        public double BeatLength => 60.0 / bpm;
        public double BarLength => BeatLength * beatsPerBar;

        public string DisplayName => string.IsNullOrEmpty(displayName) ? name : displayName;

        public string GetLayerName(int i)
        {
            if (layerNames != null && i < layerNames.Length && !string.IsNullOrEmpty(layerNames[i]))
                return layerNames[i];
            if (layers != null && i < layers.Length && layers[i] != null)
                return layers[i].name;
            return "Katman " + (i + 1);
        }

#if UNITY_EDITOR
        void OnValidate()
        {
            if (layers == null || layers.Length == 0) return;

            AudioClip first = null;
            foreach (var c in layers)
            {
                if (c == null) continue;
                if (first == null) { first = c; continue; }
                if (c.samples != first.samples || c.frequency != first.frequency)
                    Debug.LogWarning($"[{name}] '{c.name}' katmanı '{first.name}' ile aynı uzunlukta değil. Katmanlar döngüde kayar.", this);
            }

            if (first != null && first.frequency > 0)
            {
                double len = (double)first.samples / first.frequency;
                double bars = len / BarLength;
                if (System.Math.Abs(bars - System.Math.Round(bars)) > 0.01)
                    Debug.LogWarning($"[{name}] Döngü uzunluğu ({len:0.000} sn) tam ölçü sayısı değil ({bars:0.00} ölçü). " +
                                     "BPM/ölçü ayarını kontrol et; ritme bağlı geçişler kayabilir.", this);
            }
        }
#endif
    }
}
