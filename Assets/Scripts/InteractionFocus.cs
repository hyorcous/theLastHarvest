using UnityEngine;

// Yakında birden fazla [E] objesi varken (kapı, yatak, NPC, kedi, çit...) yalnızca biri cevap versin:
// en yakın olan, eşit yakınlıkta oyuncunun baktığı. Menzildeki her obje her karede Offer çağırır;
// kazanan bir önceki karenin adaylarından seçilir, böylece Update sırası sonucu değiştirmez.
public static class InteractionFocus
{
    private const float FacingWeight = 0.7f;   // arkada kalan obje bu kadar (x2) metre daha uzak sayılır
    private const float KeepFocusBonus = 0.2f; // iki obje arasında istem gidip gelmesin

    private static int frame = -1;
    private static MonoBehaviour winner;
    private static MonoBehaviour best;
    private static float bestScore = float.MaxValue;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        frame = -1;
        winner = null;
        best = null;
        bestScore = float.MaxValue;
    }

    public static bool Offer(MonoBehaviour owner, Vector3 worldPoint, Transform player)
    {
        if (owner == null || player == null) return false;

        int now = Time.frameCount;
        if (now != frame)
        {
            winner = frame == now - 1 ? best : null;
            frame = now;
            best = null;
            bestScore = float.MaxValue;
        }

        Vector3 to = worldPoint - player.position;
        to.y = 0f;
        float score = to.magnitude;
        if (score > 0.05f)
            score += (1f - Vector3.Dot(player.forward, to / score)) * FacingWeight;
        if (owner == winner) score -= KeepFocusBonus;

        if (score < bestScore)
        {
            bestScore = score;
            best = owner;
        }
        return owner == winner;
    }
}
