using System;
using UnityEngine;
using UnityEngine.SceneManagement;

public class FootstepDetector : MonoBehaviour
{
    [Header("Adım Ayarları")]
    [Tooltip("Yürüme animasyonu bulunamazsa kullanılır: bir adım sesi için kat edilen yatay mesafe (metre)")]
    public float stepDistance = 1.6f;
    public float rayOriginHeight = 0.35f;
    public float rayDistance = 1.2f;

    [Header("Animasyonla Eşleme (yürüme döngüsünün 0..1 anı)")]
    public string walkStateName = "Walking";
    [Range(0f, 1f)] public float leftFootPhase = 0.25f;
    [Range(0f, 1f)] public float rightFootPhase = 0.75f;

    [Header("Test / Hata Ayıklama")]
    public bool debugLogSurface = false;

    private Vector3 lastPosition;
    private float distanceAccumulated = 0f;
    private CharacterController characterController;
    private Rigidbody rb;
    private int playerLayer = -1;
    private Animator animator;
    private float lastWalkTime = -1f;
    private float lastMovedAt = -1f;

    private static readonly string[] DirtKeywords = { "dirt", "soil", "mud", "farm", "sand", "toprak", "tarla" };
    private static readonly string[] StoneKeywords = { "stone", "rock", "cobble", "brick", "pave", "road", "path", "tas", "taş", "yol", "kaldirim", "kaldırım" };
    private static readonly string[] WoodKeywords = { "wood", "plank", "floor", "house", "room", "tahta", "ahsap", "ahşap" };
    private static readonly string[] GrassKeywords = { "grass", "lawn", "meadow", "cimen", "çimen", "ot" };

    void Awake()
    {
        characterController = GetComponent<CharacterController>();
        rb = GetComponent<Rigidbody>();
        playerLayer = LayerMask.NameToLayer("Player");
        ResetTracking();
    }

    void OnEnable()
    {
        ResetTracking();
    }

    public void ResetTracking()
    {
        lastPosition = transform.position;
        distanceAccumulated = 0f;
        lastWalkTime = -1f;
    }

    // Ses, ayağın yere bastığı anda çalsın. Animator yürüme durumunda değilse false döner.
    bool TryAnimatedStep(out bool stepNow)
    {
        stepNow = false;
        if (animator == null || !animator.isActiveAndEnabled) animator = GetComponentInChildren<Animator>();
        if (animator == null || animator.runtimeAnimatorController == null) return false;

        AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(0);
        if (!state.IsName(walkStateName))
        {
            // Yürümeye geçiş sürerken gelen durumu izle
            if (!animator.IsInTransition(0)) { lastWalkTime = -1f; return false; }
            state = animator.GetNextAnimatorStateInfo(0);
            if (!state.IsName(walkStateName)) { lastWalkTime = -1f; return false; }
        }

        float now = state.normalizedTime;
        if (lastWalkTime >= 0f && now > lastWalkTime)
            stepNow = PassedPhase(lastWalkTime, now, leftFootPhase) || PassedPhase(lastWalkTime, now, rightFootPhase);
        lastWalkTime = now;
        return true;
    }

    static bool PassedPhase(float from, float to, float phase)
    {
        return Mathf.Floor(to - phase) > Mathf.Floor(from - phase);
    }

    void Update()
    {
        bool isSleeping = SleepDreamManager.Instance != null && SleepDreamManager.Instance.IsSleeping;
        if (PauseMenuManager.isPaused ||
            NPCDialogue.isDialogueActive ||
            PlayerToolController.isInventoryOpen ||
            isSleeping ||
            Time.timeScale <= 0f)
        {
            lastPosition = transform.position;
            return;
        }

        Vector3 currentPosition = transform.position;
        Vector3 delta = currentPosition - lastPosition;
        lastPosition = currentPosition;

        // Sahne geçişi / ışınlanma sıçramalarında sahte adım çalmayı önle
        if (delta.magnitude > 2f)
        {
            distanceAccumulated = 0f;
            return;
        }

        if (!IsGrounded(delta))
        {
            return;
        }

        float horizontalDistance = new Vector2(delta.x, delta.z).magnitude;
        if (horizontalDistance >= 0.0005f) lastMovedAt = Time.time;

        if (TryAnimatedStep(out bool stepNow))
        {
            distanceAccumulated = 0f;
            // Duvara dayanıp yerinde yürürken ses çıkmasın
            if (stepNow && Time.time - lastMovedAt < 0.1f) TriggerFootstep();
            return;
        }

        if (horizontalDistance < 0.0005f) return;

        distanceAccumulated += horizontalDistance;

        float threshold = Mathf.Max(0.25f, stepDistance);
        if (distanceAccumulated >= threshold)
        {
            distanceAccumulated = 0f;
            TriggerFootstep();
        }
    }

    bool IsGrounded(Vector3 frameDelta)
    {
        if (characterController != null && characterController.enabled)
        {
            return characterController.isGrounded;
        }

        if (rb != null && !rb.isKinematic)
        {
            if (Mathf.Abs(rb.linearVelocity.y) > 0.25f && !TryFindGroundHit(out _))
            {
                return false;
            }
        }
        else if (Mathf.Abs(frameDelta.y) > 0.15f && !TryFindGroundHit(out _))
        {
            return false;
        }

        return true;
    }

    void TriggerFootstep()
    {
        FootstepSurface surface = DetectSurface(out string sourceInfo);

        if (FarmAudioManager.Instance != null)
        {
            FarmAudioManager.Instance.PlayFootstep(surface);
        }
        else
        {
            FarmAudioManager.EnsureInstance().PlayFootstep(surface);
        }

        if (debugLogSurface)
        {
            Debug.Log($"[FootstepDetector] Yüzey: {surface} | Kaynak: {sourceInfo}");
        }
    }

    bool TryFindGroundHit(out RaycastHit closestHit)
    {
        closestHit = default;
        Vector3 origin = transform.position + Vector3.up * rayOriginHeight;
        RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, rayDistance, ~0, QueryTriggerInteraction.Ignore);

        if (hits == null || hits.Length == 0) return false;

        float bestDist = float.MaxValue;
        bool found = false;

        for (int i = 0; i < hits.Length; i++)
        {
            Collider col = hits[i].collider;
            if (col == null) continue;

            // Oyuncunun kendi collider'larını ve Player katmanını yok say
            if (col.transform == transform || col.transform.IsChildOf(transform)) continue;
            if (playerLayer >= 0 && col.gameObject.layer == playerLayer) continue;

            if (hits[i].distance < bestDist)
            {
                bestDist = hits[i].distance;
                closestHit = hits[i];
                found = true;
            }
        }

        return found;
    }

    FootstepSurface DetectSurface(out string sourceInfo)
    {
        if (TryFindGroundHit(out RaycastHit hit) && hit.collider != null)
        {
            GameObject hitObj = hit.collider.gameObject;

            // 1. Öncelik: FootstepSurfaceMarker bileşeni
            FootstepSurfaceMarker marker = hit.collider.GetComponentInParent<FootstepSurfaceMarker>();
            if (marker != null)
            {
                sourceInfo = $"FootstepSurfaceMarker ({marker.gameObject.name})";
                return marker.surfaceType;
            }

            // 2. Öncelik: SoilTile bileşeni -> Dirt
            SoilTile soilTile = hit.collider.GetComponentInParent<SoilTile>();
            if (soilTile != null)
            {
                sourceInfo = $"SoilTile ({soilTile.gameObject.name})";
                return FootstepSurface.Dirt;
            }

            // Hikâyeyle yeşeren zemin: patika ve kuru yerler toprak, yeşermiş yerler çimen, üstündeki parke taş
            FarmGroundStoryProgression storyGround = hit.collider.GetComponent<FarmGroundStoryProgression>();
            if (storyGround != null)
            {
                if (StoryGroundSurface.IsPaved(hit.point))
                {
                    sourceInfo = $"Parke taşı ({hitObj.name})";
                    return FootstepSurface.Stone;
                }
                if (StoryGroundSurface.TryGet(storyGround, hit.point, out FootstepSurface groundSurface))
                {
                    sourceInfo = $"Hikâye zemini ({hitObj.name})";
                    return groundSurface;
                }
            }

            // 3. Öncelik: Unity Terrain -> baskın TerrainLayer adına göre
            Terrain terrain = hit.collider.GetComponent<Terrain>();
            if (terrain == null) terrain = hit.collider.GetComponentInParent<Terrain>();
            if (terrain != null && TryDetectTerrainSurface(terrain, hit.point, out FootstepSurface terrainSurface, out string layerName))
            {
                sourceInfo = $"Terrain ({terrain.name}, Layer: {layerName})";
                return terrainSurface;
            }

            // 4. Öncelik: Tag, GameObject adı veya Renderer materyal adı
            string tag = hitObj.tag;
            if (!string.IsNullOrEmpty(tag) && tag != "Untagged" && TryMatchSurfaceKeywords(tag, out FootstepSurface tagSurface))
            {
                sourceInfo = $"Tag '{tag}' ({hitObj.name})";
                return tagSurface;
            }

            if (TryMatchSurfaceKeywords(hitObj.name, out FootstepSurface nameSurface))
            {
                sourceInfo = $"GameObject '{hitObj.name}'";
                return nameSurface;
            }

            Renderer rend = hit.collider.GetComponent<Renderer>();
            if (rend == null) rend = hit.collider.GetComponentInParent<Renderer>();
            if (rend != null && rend.sharedMaterial != null)
            {
                string matName = rend.sharedMaterial.name;
                if (TryMatchSurfaceKeywords(matName, out FootstepSurface matSurface))
                {
                    sourceInfo = $"Material '{matName}' ({hitObj.name})";
                    return matSurface;
                }
            }

            // Çarpan obje var ama hiçbiri eşleşmedi -> sahne varsayılanı
            FootstepSurface fallback = GetSceneDefaultSurface();
            sourceInfo = $"Varsayılan ({SceneManager.GetActiveScene().name}, çarpan: {hitObj.name})";
            return fallback;
        }

        // 5. Öncelik: Sahne varsayılanı
        FootstepSurface sceneDefault = GetSceneDefaultSurface();
        sourceInfo = $"Varsayılan ({SceneManager.GetActiveScene().name}, raycast isabeti yok)";
        return sceneDefault;
    }

    bool TryDetectTerrainSurface(Terrain terrain, Vector3 worldPos, out FootstepSurface surface, out string dominantLayerName)
    {
        surface = FootstepSurface.Grass;
        dominantLayerName = "";

        TerrainData data = terrain.terrainData;
        if (data == null || data.alphamapLayers <= 0 || data.terrainLayers == null || data.terrainLayers.Length == 0)
            return false;

        Vector3 terrainPos = worldPos - terrain.transform.position;
        if (data.size.x <= 0.001f || data.size.z <= 0.001f)
            return false;

        int mapX = Mathf.Clamp(Mathf.FloorToInt((terrainPos.x / data.size.x) * data.alphamapWidth), 0, data.alphamapWidth - 1);
        int mapZ = Mathf.Clamp(Mathf.FloorToInt((terrainPos.z / data.size.z) * data.alphamapHeight), 0, data.alphamapHeight - 1);

        float[,,] splatMap = data.GetAlphamaps(mapX, mapZ, 1, 1);
        int layerCount = Mathf.Min(splatMap.GetLength(2), data.terrainLayers.Length);

        int bestIdx = 0;
        float bestWeight = -1f;
        for (int i = 0; i < layerCount; i++)
        {
            if (splatMap[0, 0, i] > bestWeight)
            {
                bestWeight = splatMap[0, 0, i];
                bestIdx = i;
            }
        }

        TerrainLayer layer = data.terrainLayers[bestIdx];
        dominantLayerName = layer != null ? layer.name : "";

        if (TryMatchSurfaceKeywords(dominantLayerName, out FootstepSurface matched))
        {
            surface = matched;
        }
        else
        {
            surface = FootstepSurface.Grass;
        }

        return true;
    }

    static bool TryMatchSurfaceKeywords(string rawText, out FootstepSurface surface)
    {
        surface = FootstepSurface.Grass;
        if (string.IsNullOrEmpty(rawText)) return false;

        string lower = rawText.ToLowerInvariant();

        if (ContainsAny(lower, DirtKeywords))
        {
            surface = FootstepSurface.Dirt;
            return true;
        }
        if (ContainsAny(lower, StoneKeywords))
        {
            surface = FootstepSurface.Stone;
            return true;
        }
        if (ContainsAny(lower, WoodKeywords))
        {
            surface = FootstepSurface.Wood;
            return true;
        }
        if (ContainsAny(lower, GrassKeywords))
        {
            surface = FootstepSurface.Grass;
            return true;
        }

        return false;
    }

    static bool ContainsAny(string text, string[] keywords)
    {
        for (int i = 0; i < keywords.Length; i++)
        {
            if (text.Contains(keywords[i])) return true;
        }
        return false;
    }

    static FootstepSurface GetSceneDefaultSurface()
    {
        string sceneName = SceneManager.GetActiveScene().name;
        if (string.Equals(sceneName, "PlayerRoomScene", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(sceneName, "HouseInteriorScene", StringComparison.OrdinalIgnoreCase))
        {
            return FootstepSurface.Wood;
        }

        return FootstepSurface.Grass;
    }
}
