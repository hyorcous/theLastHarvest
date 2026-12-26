using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Tüm konuşulabilir NPC'ler (kasabalılar, hikâye NPC'leri, gelecek festival NPC'leri) için
/// ölçekten bağımsız gerçek dünya XZ mesafesi ve kalabalıkta "en yakın tek NPC" hakemi.
/// </summary>
public static class NPCInteractionProximity
{
    public const float DefaultTalkDistance = 2.5f;
    public const float DefaultVerticalTolerance = 2.2f;

    private struct CandidateEntry
    {
        public MonoBehaviour owner;
        public Func<bool> canInteract;
        public Func<Vector3> getWorldAnchor;
        public Func<float> getMaxRange;
    }

    private static readonly List<CandidateEntry> entries = new List<CandidateEntry>();
    private static int cachedFrame = -1;
    private static Transform cachedPlayer;
    private static MonoBehaviour cachedWinner;
    private static float cachedWinnerDistXZ = float.MaxValue;
    private static Vector3 cachedWinnerAnchor;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        entries.Clear();
        cachedFrame = -1;
        cachedPlayer = null;
        cachedWinner = null;
        cachedWinnerDistXZ = float.MaxValue;
    }

    public static void Register(
        MonoBehaviour owner,
        Func<bool> canInteract,
        Func<Vector3> getWorldAnchor,
        Func<float> getMaxRange)
    {
        if (owner == null) return;

        for (int i = 0; i < entries.Count; i++)
        {
            if (entries[i].owner == owner)
            {
                entries[i] = new CandidateEntry
                {
                    owner = owner,
                    canInteract = canInteract,
                    getWorldAnchor = getWorldAnchor,
                    getMaxRange = getMaxRange
                };
                return;
            }
        }

        entries.Add(new CandidateEntry
        {
            owner = owner,
            canInteract = canInteract,
            getWorldAnchor = getWorldAnchor,
            getMaxRange = getMaxRange
        });
    }

    public static void Unregister(MonoBehaviour owner)
    {
        if (owner == null) return;
        for (int i = entries.Count - 1; i >= 0; i--)
        {
            if (entries[i].owner == owner || entries[i].owner == null)
                entries.RemoveAt(i);
        }
        if (cachedWinner == owner)
        {
            cachedWinner = null;
            cachedFrame = -1;
        }
    }

    /// <summary>
    /// Ölçekten bağımsız yatay dünya mesafesi (XZ) + dikey tolerans kontrolü.
    /// </summary>
    public static bool IsWithinWorldRange(
        Vector3 npcWorldAnchor,
        Vector3 playerWorldPos,
        float maxRangeMeters,
        out float horizontalDistance,
        float verticalTolerance = DefaultVerticalTolerance)
    {
        float dx = npcWorldAnchor.x - playerWorldPos.x;
        float dz = npcWorldAnchor.z - playerWorldPos.z;
        horizontalDistance = Mathf.Sqrt(dx * dx + dz * dz);

        if (Mathf.Abs(npcWorldAnchor.y - playerWorldPos.y) > verticalTolerance)
            return false;

        return horizontalDistance <= Mathf.Max(0.1f, maxRangeMeters);
    }

    /// <summary>
    /// NPC'nin görünür 3D gövde merkezini (aktif Renderer bounds merkezi) döndürür.
    /// Kök obje ile görsel alt obje arasında ofset olsa bile gerçek görünür karakterden ölçüm yapar.
    /// </summary>
    public static Vector3 GetVisualWorldAnchor(Transform root, Renderer[] cachedRenderers = null)
    {
        if (root == null) return Vector3.zero;

        Renderer[] rends = cachedRenderers;
        if (rends == null || rends.Length == 0)
            rends = root.GetComponentsInChildren<Renderer>(false);

        bool hasBounds = false;
        Bounds combined = default;

        if (rends != null)
        {
            for (int i = 0; i < rends.Length; i++)
            {
                Renderer r = rends[i];
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                if (r is ParticleSystemRenderer) continue;

                if (!hasBounds)
                {
                    combined = r.bounds;
                    hasBounds = true;
                }
                else
                {
                    combined.Encapsulate(r.bounds);
                }
            }
        }

        if (hasBounds)
        {
            // Y eksenini karakterin tabanına yakın tut (dikey tolerans ölçümü oyuncu ayağıyla uyumlu olsun)
            return new Vector3(combined.center.x, combined.min.y, combined.center.z);
        }

        return root.position;
    }

    public static bool HasActiveVisualRenderer(Transform root, Renderer[] cachedRenderers = null)
    {
        if (root == null) return false;
        Renderer[] rends = cachedRenderers;
        if (rends == null || rends.Length == 0)
            rends = root.GetComponentsInChildren<Renderer>(false);

        if (rends == null) return false;
        for (int i = 0; i < rends.Length; i++)
        {
            Renderer r = rends[i];
            if (r != null && r.enabled && r.gameObject.activeInHierarchy && !(r is ParticleSystemRenderer))
                return true;
        }
        return false;
    }

    /// <summary>
    /// Sahnede ölçekli (lossyScale != 1) NPC'lerde isTrigger Sphere/Capsule collider varsa
    /// lokal yarıçapı (worldRange / maxLossyScale) olacak şekilde normalize eder.
    /// Katı (isTrigger == false) fizik collider'larına asla dokunmaz.
    /// </summary>
    public static void NormalizeTriggerColliders(Transform root, float desiredWorldRange)
    {
        if (root == null) return;
        float safeRange = Mathf.Clamp(desiredWorldRange, 0.5f, 6.0f);

        Collider[] cols = root.GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < cols.Length; i++)
        {
            Collider col = cols[i];
            if (col == null || !col.isTrigger) continue;

            Vector3 ls = col.transform.lossyScale;
            float maxScale = Mathf.Max(0.001f, Mathf.Max(Mathf.Abs(ls.x), Mathf.Max(Mathf.Abs(ls.y), Mathf.Abs(ls.z))));
            float targetLocalRadius = safeRange / maxScale;

            if (col is SphereCollider sphere)
            {
                sphere.radius = targetLocalRadius;
            }
            else if (col is CapsuleCollider capsule)
            {
                capsule.radius = targetLocalRadius;
            }
        }
    }

    /// <summary>
    /// Bu frame içinde menzildeki tüm konuşulabilir NPC'ler arasından oyuncuya dünya XZ mesafesi
    /// EN YAKIN tek NPC'yi seçer. Festival kalabalığında prompt titremesini ve yanlış NPC'yi engeller.
    /// </summary>
    public static bool IsClosestInteractiveNPC(MonoBehaviour candidate, Transform player)
    {
        if (candidate == null || player == null) return false;

        int frame = Time.frameCount;
        if (cachedFrame != frame || cachedPlayer != player)
        {
            EvaluateClosestForFrame(frame, player);
        }

        // En yakın NPC, kapı/yatak/çit gibi diğer [E] objeleriyle de yarışır
        return cachedWinner == candidate && InteractionFocus.Offer(candidate, cachedWinnerAnchor, player);
    }

    /// <summary>Konuşurken karakteri yumuşakça dinleyenine döndürür (yalnızca yatay).</summary>
    public static void TurnToward(Transform npc, Transform target, float speed = 6f)
    {
        if (npc == null || target == null) return;
        Vector3 dir = target.position - npc.position;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.01f) return;
        npc.rotation = Quaternion.Slerp(npc.rotation, Quaternion.LookRotation(dir), 1f - Mathf.Exp(-speed * Time.deltaTime));
    }

    static void EvaluateClosestForFrame(int frame, Transform player)
    {
        cachedFrame = frame;
        cachedPlayer = player;
        cachedWinner = null;
        cachedWinnerDistXZ = float.MaxValue;

        Vector3 playerPos = player.position;

        for (int i = entries.Count - 1; i >= 0; i--)
        {
            CandidateEntry entry = entries[i];
            if (entry.owner == null)
            {
                entries.RemoveAt(i);
                continue;
            }

            if (!entry.owner.isActiveAndEnabled || !entry.owner.gameObject.activeInHierarchy)
                continue;

            if (entry.canInteract != null && !entry.canInteract())
                continue;

            Vector3 anchor = entry.getWorldAnchor != null ? entry.getWorldAnchor() : entry.owner.transform.position;
            float maxRange = entry.getMaxRange != null ? entry.getMaxRange() : DefaultTalkDistance;

            if (!IsWithinWorldRange(anchor, playerPos, maxRange, out float distXZ))
                continue;

            if (distXZ < cachedWinnerDistXZ)
            {
                cachedWinnerDistXZ = distXZ;
                cachedWinner = entry.owner;
                cachedWinnerAnchor = anchor;
            }
        }
    }
}
