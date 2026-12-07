using System;
using UnityEngine;
using UnityEngine.Audio;

namespace AdaptiveMusic
{
    /// <summary>
    /// Bir "kanal": bir MusicCue'yu çalan AudioSource grubu (her katman için bir kaynak).
    /// Kanalın genel ses seviyesi (Gain) ve her katmanın seviyesi ayrı ayrı fade edilebilir.
    /// Zamanlama AudioSettings.dspTime ile yapılır; böylece katmanlar ve ritme bağlı
    /// geçişler ses motoru saatine göre örnek-doğruluğunda başlar.
    /// </summary>
    public class MusicDeck
    {
        public string Name { get; }
        public MusicCue Cue { get; private set; }
        public double StartDsp { get; private set; }
        public bool IsPlaying => Cue != null;

        public float Gain { get; private set; }
        public float GainTarget => gainTarget;
        public double GainFadeStartDsp => gainDelayUntil;

        public int LayerCount => Cue != null ? Mathf.Min(Cue.LayerCount, sources.Length) : 0;
        public float GetLayerGain(int i) => layerGain[i];
        public float GetLayerTarget(int i) => layerTarget[i];

        readonly AudioSource[] sources;
        readonly float[] layerGain;
        readonly float[] layerTarget;
        readonly float[] layerSpeed;

        float gainTarget;
        float gainSpeed;
        double gainDelayUntil;

        public MusicDeck(Transform parent, string name, int maxLayers, AudioMixerGroup output)
        {
            Name = name;
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);

            sources = new AudioSource[maxLayers];
            layerGain = new float[maxLayers];
            layerTarget = new float[maxLayers];
            layerSpeed = new float[maxLayers];

            for (int i = 0; i < maxLayers; i++)
            {
                var s = go.AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.loop = true;
                s.spatialBlend = 0f;      // müzik 2D
                s.dopplerLevel = 0f;
                s.bypassReverbZones = true;
                s.priority = 0;           // müzik kesilmesin
                s.volume = 0f;
                s.outputAudioMixerGroup = output;
                sources[i] = s;
            }
        }

        /// <summary>Cue'yu verilen dsp zamanında başlatır. Katman seviyeleri bölgeye göre ayarlanır.</summary>
        public void Play(MusicCue cue, double startDsp, MusicZone zone, float startGain)
        {
            Stop();
            Cue = cue;
            StartDsp = startDsp;

            for (int i = 0; i < sources.Length; i++)
            {
                var s = sources[i];
                bool has = i < cue.LayerCount && cue.layers[i] != null;
                float g = has && (zone == null || zone.IsLayerActive(i)) ? 1f : 0f;
                layerGain[i] = layerTarget[i] = g;
                layerSpeed[i] = 0f;

                if (!has) { s.clip = null; continue; }

                s.clip = cue.layers[i];
                if (s.clip.loadState != AudioDataLoadState.Loaded) s.clip.LoadAudioData();
                s.loop = true;
                s.volume = 0f;
                s.PlayScheduled(startDsp);
            }

            Gain = gainTarget = startGain;
            gainSpeed = 0f;
            gainDelayUntil = 0;
        }

        public void Stop()
        {
            foreach (var s in sources)
            {
                s.Stop();
                s.clip = null;
                s.volume = 0f;
            }
            Cue = null;
            Gain = gainTarget = 0f;
            gainSpeed = 0f;
            gainDelayUntil = 0;
        }

        /// <summary>Kanalın genel seviyesini fade eder. startAtDsp verilirse fade o anda başlar.</summary>
        public void FadeGain(float target, float duration, double startAtDsp = 0)
        {
            gainTarget = Mathf.Clamp01(target);
            gainSpeed = duration <= 0f ? 0f : Mathf.Max(Mathf.Abs(gainTarget - Gain), 0.0001f) / duration;
            gainDelayUntil = startAtDsp;
        }

        public void FadeLayer(int i, float target, float duration)
        {
            if (i < 0 || i >= sources.Length) return;
            layerTarget[i] = Mathf.Clamp01(target);
            layerSpeed[i] = duration <= 0f ? 0f : Mathf.Max(Mathf.Abs(layerTarget[i] - layerGain[i]), 0.0001f) / duration;
        }

        /// <summary>Katmanları bölgenin istediği duruma getirir (dikey/katmanlı geçiş).</summary>
        public void SetLayersFor(MusicZone zone, float duration)
        {
            for (int i = 0; i < LayerCount; i++)
                FadeLayer(i, zone.IsLayerActive(i) ? 1f : 0f, duration);
        }

        public void Tick(float dt, double dsp, float master)
        {
            if (!IsPlaying) return;

            if (dsp >= gainDelayUntil)
                Gain = gainSpeed <= 0f ? gainTarget : Mathf.MoveTowards(Gain, gainTarget, gainSpeed * dt);

            for (int i = 0; i < sources.Length; i++)
                layerGain[i] = layerSpeed[i] <= 0f ? layerTarget[i] : Mathf.MoveTowards(layerGain[i], layerTarget[i], layerSpeed[i] * dt);

            // Eşit güç (equal-power) eğrisi: iki ilgisiz parça crossfade olurken ortada ses düşmez.
            float deckVol = master * Cue.volume * EqualPower(Gain);
            for (int i = 0; i < sources.Length; i++)
                if (sources[i].clip != null)
                    sources[i].volume = deckVol * EqualPower(layerGain[i]);

            if (gainTarget <= 0f && Gain <= 0f && dsp >= gainDelayUntil)
                Stop();
        }

        static float EqualPower(float x) => Mathf.Sin(Mathf.Clamp01(x) * Mathf.PI * 0.5f);

        /// <summary>Döngü uzunluğu (saniye), ilk katmana göre.</summary>
        public double LoopLength
        {
            get
            {
                if (Cue == null) return 0;
                foreach (var c in Cue.layers)
                    if (c != null && c.frequency > 0) return (double)c.samples / c.frequency;
                return 0;
            }
        }

        /// <summary>fromDsp anından sonraki ilk ölçü/vuruş başlangıcının dsp zamanı.</summary>
        public double NextBoundary(double fromDsp, BeatSyncPoint point)
        {
            double unit = point == BeatSyncPoint.NextBar ? Cue.BarLength : Cue.BeatLength;
            double t = fromDsp - StartDsp;
            if (t <= 0) return StartDsp;
            return StartDsp + Math.Ceiling(t / unit) * unit;
        }

        /// <summary>Şu anki ölçü / vuruş (1'den başlar). Döngü başa sarınca ölçü de başa döner.</summary>
        public bool TryGetMusicalPosition(double dsp, out int bar, out int beat, out float beatPhase)
        {
            bar = beat = 0;
            beatPhase = 0f;
            if (!IsPlaying) return false;

            double t = dsp - StartDsp;
            if (t < 0) return false;

            double loop = LoopLength;
            if (loop > 0) t %= loop;

            double beatLen = Cue.BeatLength;
            long beatIndex = (long)Math.Floor(t / beatLen);
            bar = (int)(beatIndex / Cue.beatsPerBar) + 1;
            beat = (int)(beatIndex % Cue.beatsPerBar) + 1;
            beatPhase = (float)(t / beatLen - beatIndex);
            return true;
        }

        public int TotalBars => Cue == null ? 0 : (int)Math.Round(LoopLength / Cue.BarLength);
    }
}
