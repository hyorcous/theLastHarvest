using UnityEngine;

public class PlayerToolVisuals : MonoBehaviour
{
    [System.Serializable]
    public class ToolTransformOffset
    {
        public Vector3 position = Vector3.zero;
        public Vector3 rotation = Vector3.zero;
        public Vector3 scale = Vector3.one;
    }

    [Header("Alet 3D Modelleri (Prefab veya Sahne Objesi)")]
    [Tooltip("1. Slot — Çapa (atanmamışsa güvenle boş geçilir).")]
    public GameObject hoeVisual;
    [Tooltip("2. Slot — Tohum kesesi/eli (atanmamışsa güvenle boş geçilir).")]
    public GameObject seedVisual;
    [Tooltip("3. Slot — Sulama kabı (atanmamışsa güvenle boş geçilir).")]
    public GameObject wateringCanVisual;
    [Tooltip("4. Slot — Tırpan (ör. Assets/Art/Prefabs/tırpan.fbx).")]
    public GameObject scytheVisual;

    [Header("Tırpan Sırt Taşıma Ayarı")]
    [Tooltip("Açıkken 4. slot (Tırpan) dışında bir alet seçiliyse tırpan sırt soketinde durur; 4. slot seçilince sağ ele geçer.")]
    public bool holsterScytheOnBackWhenUnequipped = true;

    [Header("Sağ El Tutuş Offsetleri (Play Mode'da Anlık Güncellenir)")]
    public ToolTransformOffset hoeHandOffset = new ToolTransformOffset
    {
        position = new Vector3(-0.1147f, 0.1301f, 0.0020f),
        rotation = new Vector3(302.5f, 321.4f, 142.0f),
        scale = new Vector3(0.55f, 0.55f, 0.55f)
    };
    public ToolTransformOffset seedHandOffset = new ToolTransformOffset
    {
        position = new Vector3(0.0887f, 0.1723f, 0.0305f),
        rotation = new Vector3(4.0f, 235.0f, 180.0f),
        scale = new Vector3(0.31f, 0.31f, 0.31f)
    };
    public ToolTransformOffset wateringCanHandOffset = new ToolTransformOffset
    {
        position = new Vector3(0.0807f, 0.3530f, 0.0145f),
        rotation = new Vector3(348.5f, 296.0f, 162.4f),
        scale = new Vector3(0.55f, 0.55f, 0.55f)
    };
    public ToolTransformOffset scytheHandOffset = new ToolTransformOffset
    {
        position = new Vector3(-0.1309f, 0.0549f, -0.0053f),
        rotation = new Vector3(337.2f, 199.8f, 214.8f),
        scale = new Vector3(1.35f, 1.35f, 1.35f)
    };

    [Header("Tırpan Sırt Offseti (Play Mode'da Anlık Güncellenir)")]
    public ToolTransformOffset scytheBackOffset = new ToolTransformOffset
    {
        position = new Vector3(0.032f, 0.030f, -0.130f),
        rotation = new Vector3(2.8f, 180.0f, 26.0f),
        scale = new Vector3(1.35f, 1.35f, 1.35f)
    };

    [Header("Opsiyonel Ayarlar")]
    [Tooltip("Boş bırakılırsa oyuncu altındaki aktif Humanoid Animator otomatik bulunur.")]
    public Animator targetAnimator;
    [Tooltip("Opsiyonel: Atanırsa tırpan görseline bu materyal uygulanır (ör. azrail.mat).")]
    public Material scytheMaterialOverride;
    [Tooltip("Tutulan/sırttaki alet görsellerindeki collider'ları devre dışı bırakır (raycast ve fiziği engellememesi için).")]
    public bool disableToolColliders = true;

    private Transform rightHandBone;
    private Transform backBone;
    private Transform rightHandSocket;
    private Transform backSocket;

    private GameObject hoeInstance;
    private GameObject seedInstance;
    private GameObject wateringCanInstance;
    private GameObject scytheInstance;

    private Vector3 hoeBaseScale = Vector3.one;
    private Vector3 seedBaseScale = Vector3.one;
    private Vector3 wateringCanBaseScale = Vector3.one;
    private Vector3 scytheBaseScale = Vector3.one;

    private PlayerToolController toolController;
    private PlayerToolController.Tool lastAppliedTool = (PlayerToolController.Tool)(-1);
    private bool lastHolsterSetting;
    private bool lastHidingHandTools = false;
    private bool isInitialized = false;

    void Start()
    {
        InitializeVisuals();
    }

    public void InitializeVisuals()
    {
        ResolveAnimator();
        EnsureSockets();
        EnsureToolInstances();

        toolController = PlayerToolController.Instance != null
            ? PlayerToolController.Instance
            : FindAnyObjectByType<PlayerToolController>();

        isInitialized = true;
        lastHolsterSetting = holsterScytheOnBackWhenUnequipped;
        ApplyActiveToolState(force: true);
    }

    void LateUpdate()
    {
        if (!isInitialized)
        {
            InitializeVisuals();
        }

        if (rightHandSocket == null && backSocket == null)
        {
            ResolveAnimator();
            EnsureSockets();
        }

        UpdateSocketScaleCompensation();

        if (toolController == null)
        {
            toolController = PlayerToolController.Instance != null
                ? PlayerToolController.Instance
                : FindAnyObjectByType<PlayerToolController>();
        }

        bool isHidingHandTools = IsHidingHandToolsNow();
        bool toolOrHolsterChanged = lastHolsterSetting != holsterScytheOnBackWhenUnequipped ||
                                    lastHidingHandTools != isHidingHandTools;
        if (toolController != null && toolController.currentTool != lastAppliedTool)
        {
            toolOrHolsterChanged = true;
        }

        if (toolOrHolsterChanged)
        {
            lastHolsterSetting = holsterScytheOnBackWhenUnequipped;
            // force: gizleme durumu az önce kaydedildiği için false olursa değişiklik atlanır, alet elde kalır
            lastHidingHandTools = isHidingHandTools;
            ApplyActiveToolState(force: true);
        }

        // Play Mode'da Inspector'dan değiştirilen offsetleri her karede anlık yansıt
        ApplyLiveOffsets();
    }

    void ResolveAnimator()
    {
        if (targetAnimator != null && targetAnimator.enabled && targetAnimator.gameObject.activeInHierarchy)
            return;

        Animator[] animators = GetComponentsInChildren<Animator>(false);
        Animator fallback = null;

        for (int i = 0; i < animators.Length; i++)
        {
            Animator a = animators[i];
            if (a == null || !a.enabled) continue;

            if (a.isHuman && a.avatar != null && a.avatar.isValid)
            {
                targetAnimator = a;
                return;
            }

            if (fallback == null)
                fallback = a;
        }

        if (fallback != null)
            targetAnimator = fallback;
    }

    void EnsureSockets()
    {
        if (rightHandBone == null)
        {
            if (targetAnimator != null && targetAnimator.isHuman)
            {
                rightHandBone = targetAnimator.GetBoneTransform(HumanBodyBones.RightHand);
            }
            if (rightHandBone == null)
            {
                rightHandBone = FindBoneByNames(transform, "mixamorig:RightHand", "RightHand", "hand_r", "Right_Hand");
            }
        }

        if (backBone == null)
        {
            if (targetAnimator != null && targetAnimator.isHuman)
            {
                backBone = targetAnimator.GetBoneTransform(HumanBodyBones.UpperChest);
            }
            if (backBone == null)
            {
                backBone = FindBoneByNames(transform, "mixamorig:Spine2", "Spine2", "UpperChest");
            }
            if (backBone == null && targetAnimator != null && targetAnimator.isHuman)
            {
                backBone = targetAnimator.GetBoneTransform(HumanBodyBones.Chest);
            }
            if (backBone == null)
            {
                backBone = FindBoneByNames(transform, "mixamorig:Spine1", "Spine1", "Chest", "mixamorig:Spine", "Spine");
            }
        }

        if (rightHandBone != null && rightHandSocket == null)
        {
            rightHandSocket = GetOrCreateSocket(rightHandBone, "RightHandToolSocket");
        }

        if (backBone != null && backSocket == null)
        {
            backSocket = GetOrCreateSocket(backBone, "BackToolSocket");
        }

        UpdateSocketScaleCompensation();
    }

    Transform GetOrCreateSocket(Transform parentBone, string socketName)
    {
        Transform existing = parentBone.Find(socketName);
        if (existing != null)
            return existing;

        GameObject socketObj = new GameObject(socketName);
        Transform socketTr = socketObj.transform;
        socketTr.SetParent(parentBone, false);
        socketTr.localPosition = Vector3.zero;
        socketTr.localRotation = Quaternion.identity;
        socketTr.localScale = Vector3.one;
        return socketTr;
    }

    void UpdateSocketScaleCompensation()
    {
        CompensateSocketScale(rightHandSocket, rightHandBone);
        CompensateSocketScale(backSocket, backBone);
    }

    static void CompensateSocketScale(Transform socket, Transform parentBone)
    {
        if (socket == null || parentBone == null) return;

        // Blender/Mixamo rig'lerindeki 100x Armature ölçeğini normalize ederek offsetleri temiz metre birimine çeker
        Vector3 parentLossy = parentBone.lossyScale;
        float invX = Mathf.Abs(parentLossy.x) > 0.0001f ? 1f / parentLossy.x : 1f;
        float invY = Mathf.Abs(parentLossy.y) > 0.0001f ? 1f / parentLossy.y : 1f;
        float invZ = Mathf.Abs(parentLossy.z) > 0.0001f ? 1f / parentLossy.z : 1f;
        socket.localScale = new Vector3(invX, invY, invZ);
    }

    void EnsureToolInstances()
    {
        hoeInstance = PrepareToolInstance(hoeVisual, hoeInstance, "ToolVisual_Hoe", rightHandSocket, out hoeBaseScale, null);
        seedInstance = PrepareToolInstance(seedVisual, seedInstance, "ToolVisual_Seeds", rightHandSocket, out seedBaseScale, null);
        wateringCanInstance = PrepareToolInstance(wateringCanVisual, wateringCanInstance, "ToolVisual_WateringCan", rightHandSocket, out wateringCanBaseScale, null);
        WateringPour.Attach(wateringCanInstance);
        scytheInstance = PrepareToolInstance(scytheVisual, scytheInstance, "ToolVisual_Scythe", rightHandSocket != null ? rightHandSocket : backSocket, out scytheBaseScale, scytheMaterialOverride);
    }

    GameObject PrepareToolInstance(
        GameObject source,
        GameObject existingInstance,
        string instanceName,
        Transform defaultParent,
        out Vector3 baseScale,
        Material materialOverride)
    {
        baseScale = Vector3.one;

        if (source == null)
            return existingInstance;

        if (existingInstance != null)
        {
            baseScale = source.transform.localScale;
            return existingInstance;
        }

        baseScale = source.transform.localScale;
        if (baseScale == Vector3.zero)
            baseScale = Vector3.one;

        GameObject instance;
        if (source.scene.IsValid())
        {
            instance = source;
        }
        else
        {
            instance = Instantiate(source);
            instance.name = instanceName;
        }

        if (defaultParent != null)
        {
            instance.transform.SetParent(defaultParent, false);
        }

        if (disableToolColliders)
        {
            Collider[] cols = instance.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++)
            {
                if (cols[i] != null)
                    cols[i].enabled = false;
            }
        }

        if (materialOverride != null)
        {
            Renderer[] renderers = instance.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] != null)
                    renderers[i].sharedMaterial = materialOverride;
            }
        }

        return instance;
    }

    bool IsHidingHandToolsNow()
    {
        return RepairHammer.IsActive || (toolController != null && toolController.IsPullingHarvest);
    }

    public void RefreshVisualsNow()
    {
        if (!isInitialized)
        {
            InitializeVisuals();
            return;
        }

        ApplyActiveToolState(force: true);
    }

    void ApplyActiveToolState(bool force)
    {
        PlayerToolController.Tool activeTool = toolController != null
            ? toolController.currentTool
            : PlayerToolController.Tool.None;

        bool hideAllHandTools = IsHidingHandToolsNow();

        if (!force &&
            activeTool == lastAppliedTool &&
            lastHolsterSetting == holsterScytheOnBackWhenUnequipped &&
            lastHidingHandTools == hideAllHandTools)
            return;

        lastAppliedTool = activeTool;
        lastHidingHandTools = hideAllHandTools;

        // Hasat çekme sırasında ellerdeki tüm alet görsellerini geçici olarak gizle
        if (hideAllHandTools)
        {
            SetToolEquipped(hoeInstance, rightHandSocket, false);
            SetToolEquipped(seedInstance, rightHandSocket, false);
            SetToolEquipped(wateringCanInstance, rightHandSocket, false);

            if (scytheInstance != null)
            {
                if (scytheInstance.activeSelf)
                    scytheInstance.SetActive(false);
            }

            ApplyLiveOffsets();
            return;
        }

        SetToolEquipped(hoeInstance, rightHandSocket, activeTool == PlayerToolController.Tool.Hoe);
        SetToolEquipped(seedInstance, rightHandSocket, activeTool == PlayerToolController.Tool.Seeds);
        SetToolEquipped(wateringCanInstance, rightHandSocket, activeTool == PlayerToolController.Tool.WateringCan);

        if (scytheInstance != null)
        {
            bool isScytheSelected = activeTool == PlayerToolController.Tool.Scythe;
            if (isScytheSelected)
            {
                if (rightHandSocket != null && scytheInstance.transform.parent != rightHandSocket)
                {
                    scytheInstance.transform.SetParent(rightHandSocket, false);
                }
                if (!scytheInstance.activeSelf)
                    scytheInstance.SetActive(true);
            }
            else if (holsterScytheOnBackWhenUnequipped && backSocket != null)
            {
                if (scytheInstance.transform.parent != backSocket)
                {
                    scytheInstance.transform.SetParent(backSocket, false);
                }
                if (!scytheInstance.activeSelf)
                    scytheInstance.SetActive(true);
            }
            else
            {
                if (scytheInstance.activeSelf)
                    scytheInstance.SetActive(false);
            }
        }

        ApplyLiveOffsets();
    }

    static void SetToolEquipped(GameObject instance, Transform handSocket, bool visible)
    {
        if (instance == null) return;

        if (visible && handSocket != null && instance.transform.parent != handSocket)
        {
            instance.transform.SetParent(handSocket, false);
        }

        if (instance.activeSelf != visible)
        {
            instance.SetActive(visible);
        }
    }

    void ApplyLiveOffsets()
    {
        if (hoeInstance != null && hoeInstance.activeSelf)
        {
            ApplyOffset(hoeInstance.transform, hoeBaseScale, hoeHandOffset);
        }

        if (seedInstance != null && seedInstance.activeSelf)
        {
            ApplyOffset(seedInstance.transform, seedBaseScale, seedHandOffset);
        }

        if (wateringCanInstance != null && wateringCanInstance.activeSelf)
        {
            ApplyOffset(wateringCanInstance.transform, wateringCanBaseScale, wateringCanHandOffset);
        }

        if (scytheInstance != null && scytheInstance.activeSelf)
        {
            bool isInHand = lastAppliedTool == PlayerToolController.Tool.Scythe;
            ToolTransformOffset offset = isInHand ? scytheHandOffset : scytheBackOffset;
            ApplyOffset(scytheInstance.transform, scytheBaseScale, offset);
        }
    }

    static void ApplyOffset(Transform target, Vector3 baseScale, ToolTransformOffset offset)
    {
        if (target == null || offset == null) return;

        target.localPosition = offset.position;
        target.localEulerAngles = offset.rotation;
        target.localScale = Vector3.Scale(baseScale, offset.scale);
    }

    static Transform FindBoneByNames(Transform root, params string[] names)
    {
        if (root == null || names == null || names.Length == 0)
            return null;

        Transform[] all = root.GetComponentsInChildren<Transform>(true);
        for (int n = 0; n < names.Length; n++)
        {
            string targetName = names[n];
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && all[i].name == targetName)
                    return all[i];
            }
        }

        // İkinci geçiş: son ek eşleşmesi (ör. farklı prefix varsa)
        for (int n = 0; n < names.Length; n++)
        {
            string targetName = names[n];
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && all[i].name.EndsWith(targetName))
                    return all[i];
            }
        }

        return null;
    }
}
