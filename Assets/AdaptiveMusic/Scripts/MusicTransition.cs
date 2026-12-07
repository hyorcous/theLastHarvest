using System;
using UnityEngine;

namespace AdaptiveMusic
{
    public enum MusicTransitionType
    {
        [Tooltip("Eski parça kısılırken yeni parça açılır (yatay geçiş).")]
        Crossfade,

        [Tooltip("Yeni parça bir sonraki ölçü/vuruş başında başlar, eski parça o anda kesilir (iMUSE tarzı).")]
        BeatSynced,

        [Tooltip("Aynı parçanın katmanları (stem) açılır/kapanır (dikey geçiş).")]
        Layered
    }

    public enum BeatSyncPoint
    {
        NextBeat,
        NextBar
    }

    /// <summary>İki bölge arasında hangi geçiş tipinin kullanılacağını belirler.</summary>
    [Serializable]
    public class MusicTransitionRule
    {
        public MusicZone from;
        public MusicZone to;

        [Tooltip("İşaretliyse kural ters yönde de (to -> from) geçerli olur.")]
        public bool bothDirections = true;

        public MusicTransitionType type = MusicTransitionType.Crossfade;

        [Tooltip("Crossfade: geçiş süresi.\nBeatSynced: eski parçanın geçiş anındaki sönme süresi.\nLayered: katmanların açılma/kapanma süresi.")]
        [Min(0f)] public float duration = 2f;

        [Tooltip("Sadece BeatSynced için: geçiş hangi noktada olsun?")]
        public BeatSyncPoint syncPoint = BeatSyncPoint.NextBar;

        public bool Matches(MusicZone a, MusicZone b)
        {
            if (from == a && to == b) return true;
            return bothDirections && from == b && to == a;
        }
    }

    /// <summary>Debug ekranı ve log için geçiş kaydı.</summary>
    public class TransitionRecord
    {
        public string fromName;
        public string toName;
        public MusicTransitionType type;
        public float duration;
        public BeatSyncPoint syncPoint;
        public string note;
        public float time;

        public static string TypeName(MusicTransitionType t, BeatSyncPoint p)
        {
            switch (t)
            {
                case MusicTransitionType.Crossfade: return "Crossfade";
                case MusicTransitionType.BeatSynced: return p == BeatSyncPoint.NextBar ? "Ritme bağlı (sonraki ölçü)" : "Ritme bağlı (sonraki vuruş)";
                case MusicTransitionType.Layered: return "Katmanlı";
                default: return t.ToString();
            }
        }

        public string Describe()
        {
            string s = $"{fromName} -> {toName} : {TypeName(type, syncPoint)} ({duration:0.##} sn)";
            if (!string.IsNullOrEmpty(note)) s += "  [" + note + "]";
            return s;
        }
    }
}
