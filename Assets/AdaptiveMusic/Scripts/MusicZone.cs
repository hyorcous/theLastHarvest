using System.Collections.Generic;
using UnityEngine;

namespace AdaptiveMusic
{
    /// <summary>
    /// Oyuncu bu trigger'a girdiğinde AdaptiveMusicManager'a haber verir.
    /// Bölgenin müziğini (cue) ve o parçanın hangi katmanlarının çalacağını belirler.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class MusicZone : MonoBehaviour
    {
        static readonly List<MusicZone> all = new List<MusicZone>();
        public static IReadOnlyList<MusicZone> All => all;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => all.Clear();

        public string zoneName = "Bölge";
        public MusicCue cue;

        [Tooltip("Cue'nun hangi katmanları bu bölgede duyulsun. Boş bırakılırsa tüm katmanlar çalar.")]
        public bool[] activeLayers;

        [Tooltip("Oyuncu aynı anda birden fazla bölgedeyse yüksek öncelikli olan kazanır. Eşitse en son girilen kazanır.")]
        public int priority;

        public string playerTag = "Player";
        public Color gizmoColor = new Color(0.2f, 0.8f, 1f, 0.2f);

        public bool IsLayerActive(int i)
        {
            if (activeLayers == null || activeLayers.Length == 0) return true;
            return i < activeLayers.Length && activeLayers[i];
        }

        public bool ContainsPoint(Vector3 p)
        {
            var c = GetComponent<Collider>();
            if (c == null || !c.enabled) return false;
            return (c.ClosestPoint(p) - p).sqrMagnitude < 0.0001f;
        }

        void Reset()
        {
            var c = GetComponent<Collider>();
            if (c != null) c.isTrigger = true;
        }

        void OnEnable() { if (!all.Contains(this)) all.Add(this); }

        void OnDisable()
        {
            all.Remove(this);
            var m = AdaptiveMusicManager.Instance;
            if (m != null) m.ExitZone(this);
        }

        void OnTriggerEnter(Collider other)
        {
            if (!other.CompareTag(playerTag)) return;
            var m = AdaptiveMusicManager.Instance;
            if (m != null) m.EnterZone(this);
        }

        void OnTriggerExit(Collider other)
        {
            if (!other.CompareTag(playerTag)) return;
            var m = AdaptiveMusicManager.Instance;
            if (m != null) m.ExitZone(this);
        }

        void OnDrawGizmos()
        {
            var box = GetComponent<BoxCollider>();
            if (box == null) return;
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = gizmoColor;
            Gizmos.DrawCube(box.center, box.size);
            Gizmos.color = new Color(gizmoColor.r, gizmoColor.g, gizmoColor.b, 1f);
            Gizmos.DrawWireCube(box.center, box.size);
            Gizmos.matrix = Matrix4x4.identity;
#if UNITY_EDITOR
            UnityEditor.Handles.Label(transform.position + Vector3.up * (box.center.y + box.size.y * 0.5f + 0.5f),
                zoneName + (cue != null ? "\n♪ " + cue.DisplayName : "\n(müzik yok)"));
#endif
        }
    }
}
