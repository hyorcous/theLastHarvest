using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

public static class VillagerSetupTool
{
    private const string FarmerIdlePath = "Assets/Animations/Farmer/Farmer@Idle.fbx";
    private const string NpcWalkPath = "Assets/Animations/npc/Walking.fbx";
    private const string NpcModelPath = "Assets/Art/Models/npc.fbx";
    private const string NpcPrefabPath = "Assets/Art/Prefabs/Characters/Npc_.prefab";
    private const string ControllerFolder = "Assets/Animations/NPCs";
    private const string VillagerControllerPath = "Assets/Animations/NPCs/Villager.controller";

    private static readonly string[] NpcMaterialPaths =
    {
        "Assets/Art/Materials/npc.mat",
        "Assets/Art/Materials/npc_01.mat",
        "Assets/Art/Materials/npc_02.mat",
        "Assets/Art/Materials/npc_03.mat"
    };

    private static readonly string[] ExtraVillagerNames =
    {
        "Kasabalı",
        "Kasabalı",
        "Kasabalı",
        "Kasabalı"
    };

    [MenuItem("Tools/The Last Harvest/Setup Town Villagers (Rig + Controller + Materials)")]
    public static void SetupTownVillagers()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogError("[VillagerSetupTool] Play Mode aktifken çalıştırılamaz.");
            return;
        }

        StringBuilder report = new StringBuilder();
        report.AppendLine("========== [VillagerSetupTool] Kurulum Raporu ==========");

        // 1. Rig (Humanoid) & Loop Time ayarları (rigli Humanoid FBX'ler üzerinde)
        ConfigureModelImporter(FarmerIdlePath, requireHumanoid: true, createAvatar: false, enforceLoop: true, report);
        ConfigureModelImporter(NpcWalkPath, requireHumanoid: true, createAvatar: true, enforceLoop: true, report);
        EnsureStaticModelNoRigError(NpcModelPath, report);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        // 2. Animasyon kliplerini ve geçerli Humanoid model + Avatar'ı belirle
        AnimationClip idleClip = LoadFirstAnimationClip(FarmerIdlePath);
        AnimationClip walkClip = LoadFirstAnimationClip(NpcWalkPath);

        if (idleClip == null)
        {
            Debug.LogError($"[VillagerSetupTool] Idle klibi bulunamadı: {FarmerIdlePath}");
            return;
        }
        if (walkClip == null)
        {
            Debug.LogError($"[VillagerSetupTool] Walk klibi bulunamadı: {NpcWalkPath}");
            return;
        }

        ResolveRiggedNpcSource(out GameObject visualSourcePrefab, out Avatar npcAvatar, out string sourceNote);
        if (visualSourcePrefab == null)
        {
            Debug.LogError("[VillagerSetupTool] Geçerli NPC görsel modeli bulunamadı.");
            return;
        }
        report.AppendLine($"• Seçilen NPC Modeli: {sourceNote}");
        report.AppendLine($"• Avatar: {(npcAvatar != null ? $"{npcAvatar.name} (valid={npcAvatar.isValid}, human={npcAvatar.isHuman})" : "NULL")}");
        report.AppendLine($"• Idle Clip: {idleClip.name} (loop={idleClip.isLooping}) | Walk Clip: {walkClip.name} (loop={walkClip.isLooping})");

        // 3. Ortak Villager.controller oluştur
        AnimatorController villagerController = CreateOrUpdateVillagerController(idleClip, walkClip);
        report.AppendLine($"• Controller: {VillagerControllerPath} (Idle <-> Walk, IsWalking bool, 0.15s, hasExitTime=false)");

        // 4. NPC Materyallerini yükle ve GPU Instancing aç
        List<Material> npcMaterials = new List<Material>();
        for (int i = 0; i < NpcMaterialPaths.Length; i++)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(NpcMaterialPaths[i]);
            if (mat != null)
            {
                if (!mat.enableInstancing)
                {
                    mat.enableInstancing = true;
                    EditorUtility.SetDirty(mat);
                }
                npcMaterials.Add(mat);
            }
        }
        report.AppendLine($"• Bulunan NPC Materyalleri ({npcMaterials.Count} adet, GPU Instancing=ON): {string.Join(", ", npcMaterials.ConvertAll(m => m.name))}");

        // 5. Oyuncu (Azrail) boyunu ölçüp orantılı ölçek hesapla
        Scene activeScene = SceneManager.GetActiveScene();
        float azrailHeight = MeasureAzrailHeight();
        float npcRawHeight = MeasurePrefabRawHeight(visualSourcePrefab);
        float proportionalScale = npcRawHeight > 0.05f
            ? Mathf.Clamp((azrailHeight * 0.96f) / npcRawHeight, 0.25f, 4.0f)
            : 1.0f;

        report.AppendLine($"• Boy Orantısı: Azrail={azrailHeight:0.00}m, NPC ham={npcRawHeight:0.00}m -> Uygulanan Ölçek={proportionalScale:0.00}");

        // 6. Sahnedeki mevcut TownVillagerAI objelerini topla
        TownVillagerAI[] existingArray = UnityEngine.Object.FindObjectsByType<TownVillagerAI>(FindObjectsInactive.Include);
        List<TownVillagerAI> villagers = new List<TownVillagerAI>(existingArray);
        villagers.Sort((a, b) => string.Compare(a.name, b.name, StringComparison.Ordinal));

        Transform villagerParent = villagers.Count > 0 ? villagers[0].transform.parent : null;
        if (villagerParent == null)
        {
            GameObject parentObj = GameObject.Find("--- Player & NPCs ---");
            if (parentObj != null) villagerParent = parentObj.transform;
        }

        // Mevcut villager'ların pozisyonlarını ve Town merkezini belirle
        Vector3 townAnchor = ResolveTownSpawnAnchor(villagers);

        // Toplamda en az materyal sayısı kadar (en az 4) villager olsun
        int desiredVillagerCount = Mathf.Max(4, npcMaterials.Count);
        List<Vector3> occupiedPositions = new List<Vector3>();

        // Önce mevcut villager'ları güncelle (aynı noktada üst üste binmişlerse ayır)
        for (int i = 0; i < villagers.Count; i++)
        {
            TownVillagerAI v = villagers[i];
            Vector3 pos = v.transform.position;

            bool overlapsExisting = IsTooCloseToAny(pos, occupiedPositions, 1.8f);
            if (overlapsExisting)
            {
                pos = FindSafeTownNavMeshSpot(townAnchor, occupiedPositions, i);
                v.transform.position = pos;
            }
            else if (NavMesh.SamplePosition(pos, out NavMeshHit snapHit, 3.0f, NavMesh.AllAreas))
            {
                pos = snapHit.position;
                v.transform.position = pos;
            }

            occupiedPositions.Add(pos);
        }

        // Eksik villager varsa mevcut kurulumu baz alarak kasabada geçerli NavMesh noktalarına ekle
        while (villagers.Count < desiredVillagerCount)
        {
            int nextNum = villagers.Count + 1;
            string newName = $"Villager_{nextNum:00}";
            Vector3 spawnPos = FindSafeTownNavMeshSpot(townAnchor, occupiedPositions, villagers.Count);

            GameObject newVillagerObj;
            if (villagers.Count > 0)
            {
                newVillagerObj = UnityEngine.Object.Instantiate(villagers[0].gameObject, spawnPos, Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f), villagerParent);
                newVillagerObj.name = newName;
            }
            else
            {
                newVillagerObj = new GameObject(newName);
                if (villagerParent != null) newVillagerObj.transform.SetParent(villagerParent, false);
                newVillagerObj.transform.position = spawnPos;
                newVillagerObj.AddComponent<BoxCollider>();
                newVillagerObj.AddComponent<NavMeshAgent>();
                newVillagerObj.AddComponent<TownVillagerAI>();
            }

            TownVillagerAI newAI = newVillagerObj.GetComponent<TownVillagerAI>();
            if (newAI != null)
            {
                newAI.villagerName = ExtraVillagerNames[Mathf.Min(villagers.Count, ExtraVillagerNames.Length - 1)];
                newAI.minDayToAppear = 1;
                newAI.requirePumpkinsDelivered = false;
                newAI.requireFlourResolved = false;
                newAI.requireCarnivalStarted = false;
                newAI.hideUntilConditionMet = false;
                newAI.pickSingleRandomLine = true;
                newAI.wanderRadius = 7f;
            }

            occupiedPositions.Add(spawnPos);
            villagers.Add(newAI);
        }

        // 7. Tüm villager'lara yeni NPC görseli, Villager.controller, Avatar ve FARKLI materyal ata
        for (int i = 0; i < villagers.Count; i++)
        {
            TownVillagerAI v = villagers[i];
            if (v == null) continue;

            Material assignedMat = npcMaterials.Count > 0 ? npcMaterials[i % npcMaterials.Count] : null;
            ApplyNpcVisualToVillager(
                v.gameObject,
                visualSourcePrefab,
                villagerController,
                npcAvatar,
                assignedMat,
                proportionalScale,
                azrailHeight
            );

            EditorUtility.SetDirty(v.gameObject);
            Vector3 p = v.transform.position;
            report.AppendLine($"  • {v.name}: pos=({p.x:0.0}, {p.y:0.0}, {p.z:0.0}), materyal={(assignedMat != null ? assignedMat.name : "Varsayılan")}, ölçek={proportionalScale:0.00}");
        }

        EditorSceneManager.MarkSceneDirty(activeScene);
        AssetDatabase.SaveAssets();
        EditorSceneManager.SaveScene(activeScene);

        report.AppendLine("• IslandScene kaydedildi.");
        report.AppendLine("========================================================");
        Debug.Log(report.ToString());
    }

    [MenuItem("Tools/The Last Harvest/Setup Flour Argument Villagers")]
    public static void SetupFlourArgumentVillagers()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogError("[VillagerSetupTool] Play Mode aktifken çalıştırılamaz.");
            return;
        }

        FlourArgumentNPC flourComp = UnityEngine.Object.FindAnyObjectByType<FlourArgumentNPC>();
        GameObject flourGroup = flourComp != null ? flourComp.gameObject : GameObject.Find("FlourArgumentGroup");
        if (flourGroup == null)
        {
            Debug.LogError("[VillagerSetupTool] Sahnede FlourArgumentGroup bulunamadı!");
            return;
        }

        AnimatorController villagerController = AssetDatabase.LoadAssetAtPath<AnimatorController>(VillagerControllerPath);
        if (villagerController == null)
        {
            AnimationClip idleClip = LoadFirstAnimationClip(FarmerIdlePath);
            AnimationClip walkClip = LoadFirstAnimationClip(NpcWalkPath);
            if (idleClip != null && walkClip != null)
                villagerController = CreateOrUpdateVillagerController(idleClip, walkClip);
        }

        ResolveRiggedNpcSource(out GameObject visualSourcePrefab, out Avatar npcAvatar, out string sourceNote);
        if (visualSourcePrefab == null)
        {
            Debug.LogError("[VillagerSetupTool] Geçerli NPC görsel modeli bulunamadı.");
            return;
        }

        Material matBaker = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Materials/npc_01.mat");
        Material matVillager = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Materials/npc_03.mat");
        if (matBaker == null) matBaker = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Materials/npc.mat");
        if (matVillager == null) matVillager = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Materials/npc_02.mat");

        if (matBaker != null && !matBaker.enableInstancing) { matBaker.enableInstancing = true; EditorUtility.SetDirty(matBaker); }
        if (matVillager != null && !matVillager.enableInstancing) { matVillager.enableInstancing = true; EditorUtility.SetDirty(matVillager); }

        // Oyuncu (Azrail) boyuyla orantılı ölçek
        float azrailHeight = MeasureAzrailHeight();
        float npcRawHeight = MeasurePrefabRawHeight(visualSourcePrefab);
        float targetWorldScale = npcRawHeight > 0.05f
            ? Mathf.Clamp((azrailHeight * 0.96f) / npcRawHeight, 0.25f, 4.0f)
            : 1.24f;

        // Mevcut placeholder pozisyonlarını dünya koordinatında oku
        Transform groupTf = flourGroup.transform;
        List<Transform> oldChildren = new List<Transform>();
        for (int i = 0; i < groupTf.childCount; i++)
        {
            oldChildren.Add(groupTf.GetChild(i));
        }

        Vector3 posA;
        Vector3 posB;
        if (oldChildren.Count >= 2)
        {
            posA = oldChildren[0].position;
            posB = oldChildren[1].position;
            // Ayakları grubun taban yüksekliğine hizala
            float groundY = groupTf.position.y;
            if (Physics.Raycast(groupTf.position + Vector3.up * 2f, Vector3.down, out RaycastHit gh, 6f, ~0, QueryTriggerInteraction.Ignore))
                groundY = gh.point.y;
            posA.y = groundY;
            posB.y = groundY;

            // Aralarındaki mesafe çok darsa doğal konuşma mesafesine (~1.45m) aç
            Vector3 diff = posB - posA;
            diff.y = 0f;
            float dist = diff.magnitude;
            if (dist < 1.3f)
            {
                Vector3 dir = dist > 0.01f ? diff.normalized : groupTf.forward;
                Vector3 mid = (posA + posB) * 0.5f;
                posA = mid - dir * 0.72f;
                posB = mid + dir * 0.72f;
            }
        }
        else
        {
            float groundY = groupTf.position.y;
            if (Physics.Raycast(groupTf.position + Vector3.up * 2f, Vector3.down, out RaycastHit gh, 6f, ~0, QueryTriggerInteraction.Ignore))
                groundY = gh.point.y;
            Vector3 center = new Vector3(groupTf.position.x, groundY, groupTf.position.z);
            posA = center - groupTf.forward * 0.75f;
            posB = center + groupTf.forward * 0.75f;
        }

        // Yalnızca eski placeholder küpleri / eski görsel kopyaları kaldır (FlourArgumentGroup üzerindeki bileşenlere DOKUNMA)
        for (int i = oldChildren.Count - 1; i >= 0; i--)
        {
            if (oldChildren[i] != null)
            {
                UnityEngine.Object.DestroyImmediate(oldChildren[i].gameObject);
            }
        }

        // Ebeveynin non-uniform ölçeğini (örn. Z=1.8143) telafi ederek distorsiyonsuz karşılıklı 2 NPC oluştur
        GameObject npcA = CreateFlourArgumentNpcChild(
            "FlourBaker_NPC",
            groupTf,
            posA,
            lookAtWorldPos: posB,
            visualSourcePrefab,
            villagerController,
            npcAvatar,
            matBaker,
            targetWorldScale
        );

        GameObject npcB = CreateFlourArgumentNpcChild(
            "FlourVillager_NPC",
            groupTf,
            posB,
            lookAtWorldPos: posA,
            visualSourcePrefab,
            villagerController,
            npcAvatar,
            matVillager,
            targetWorldScale
        );

        Scene activeScene = SceneManager.GetActiveScene();
        EditorUtility.SetDirty(flourGroup);
        EditorSceneManager.MarkSceneDirty(activeScene);
        AssetDatabase.SaveAssets();
        EditorSceneManager.SaveScene(activeScene);

        float finalDist = Vector3.Distance(
            new Vector3(npcA.transform.position.x, 0f, npcA.transform.position.z),
            new Vector3(npcB.transform.position.x, 0f, npcB.transform.position.z)
        );

        Debug.Log(
            $"[VillagerSetupTool] FlourArgumentGroup güncellendi!\n" +
            $"• Grup: {flourGroup.name} (FlourArgumentNPC ve tüm mevcut bağlantılar korundu)\n" +
            $"• Model: {sourceNote} | Controller: {VillagerControllerPath} | Ölçek: {targetWorldScale:0.00}\n" +
            $"• {npcA.name}: pos={npcA.transform.position}, materyal={(matBaker != null ? matBaker.name : "Varsayılan")}\n" +
            $"• {npcB.name}: pos={npcB.transform.position}, materyal={(matVillager != null ? matVillager.name : "Varsayılan")}\n" +
            $"• Karşılıklı mesafe: {finalDist:0.00}m | IslandScene kaydedildi."
        );
    }

    static GameObject CreateFlourArgumentNpcChild(
        string name,
        Transform parent,
        Vector3 worldPos,
        Vector3 lookAtWorldPos,
        GameObject visualPrefab,
        AnimatorController controller,
        Avatar avatar,
        Material material,
        float targetWorldScale)
    {
        GameObject obj = (GameObject)PrefabUtility.InstantiatePrefab(visualPrefab, parent);
        if (obj == null)
        {
            obj = UnityEngine.Object.Instantiate(visualPrefab, parent);
        }
        obj.name = name;

        // Karşılıklı bakış açısını hesapla (parent Z eksenine hizalı: 0° veya 180° -> non-uniform parent scale ile sıfır kayma/shear)
        Vector3 dir = lookAtWorldPos - worldPos;
        dir.y = 0f;
        Quaternion worldRot = dir.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(dir.normalized, Vector3.up) : Quaternion.identity;

        obj.transform.position = worldPos;
        obj.transform.rotation = worldRot;

        Vector3 pScale = parent.lossyScale;
        float sx = Mathf.Abs(pScale.x) > 0.001f ? targetWorldScale / pScale.x : targetWorldScale;
        float sy = Mathf.Abs(pScale.y) > 0.001f ? targetWorldScale / pScale.y : targetWorldScale;
        float sz = Mathf.Abs(pScale.z) > 0.001f ? targetWorldScale / pScale.z : targetWorldScale;
        obj.transform.localScale = new Vector3(sx, sy, sz);

        // Materyalleri uygula ve ayak tabanını tam zemine oturt
        Renderer[] rends = obj.GetComponentsInChildren<Renderer>(true);
        Bounds bounds = new Bounds();
        bool hasBounds = false;
        for (int i = 0; i < rends.Length; i++)
        {
            if (rends[i] == null) continue;
            if (!hasBounds) { bounds = rends[i].bounds; hasBounds = true; }
            else bounds.Encapsulate(rends[i].bounds);

            if (material != null)
            {
                Material[] mats = new Material[Mathf.Max(1, rends[i].sharedMaterials.Length)];
                for (int m = 0; m < mats.Length; m++) mats[m] = material;
                rends[i].sharedMaterials = mats;
            }
        }

        if (hasBounds)
        {
            float footDelta = worldPos.y - bounds.min.y;
            if (Mathf.Abs(footDelta) > 0.005f && Mathf.Abs(footDelta) < 3f)
            {
                obj.transform.position += new Vector3(0f, footDelta, 0f);
            }
        }

        Animator anim = obj.GetComponent<Animator>();
        if (anim == null) anim = obj.AddComponent<Animator>();
        anim.runtimeAnimatorController = controller;
        if (avatar != null) anim.avatar = avatar;
        anim.applyRootMotion = false;
        anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;

        return obj;
    }

    [MenuItem("Tools/The Last Harvest/Fix NPC Grounding & Animation Feet")]
    public static void FixNpcGroundingAndAnimationFeet()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogError("[VillagerSetupTool] Play Mode aktifken çalıştırılamaz.");
            return;
        }

        StringBuilder sb = new StringBuilder();
        sb.AppendLine("========== [NPC Grounding & Feet Teşhis / Düzeltme Raporu] ==========");

        // 1. Animasyon Import Ayarları (Bake Into Pose Y + Based Upon: Feet + Offset 0)
        string[] animFbxPaths =
        {
            FarmerIdlePath,
            "Assets/Animations/Farmer/Farmer@Walking.fbx",
            "Assets/Animations/Farmer/Farmer@Talking.fbx",
            NpcWalkPath
        };

        for (int i = 0; i < animFbxPaths.Length; i++)
        {
            ConfigureClipFeetGrounding(animFbxPaths[i], sb);
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        // 2. Sahnedeki tüm NPC'leri topla (oyuncu ve hayvanlar hariç)
        List<GameObject> npcTargets = CollectAllSceneNpcs();
        sb.AppendLine($"• Taranan NPC Sayısı: {npcTargets.Count}");

        for (int i = 0; i < npcTargets.Count; i++)
        {
            GameObject npc = npcTargets[i];
            if (npc == null) continue;
            DiagnoseAndFixSingleNpc(npc, sb);
        }

        Scene activeScene = SceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(activeScene);
        AssetDatabase.SaveAssets();
        EditorSceneManager.SaveScene(activeScene);

        sb.AppendLine("• IslandScene kaydedildi.");
        sb.AppendLine("=====================================================================");
        Debug.Log(sb.ToString());
    }

    static void ConfigureClipFeetGrounding(string assetPath, StringBuilder sb)
    {
        ModelImporter importer = AssetImporter.GetAtPath(assetPath) as ModelImporter;
        if (importer == null) return;

        ModelImporterClipAnimation[] clips = importer.clipAnimations;
        if (clips == null || clips.Length == 0)
            clips = importer.defaultClipAnimations;

        if (clips == null || clips.Length == 0) return;

        bool changed = false;
        for (int i = 0; i < clips.Length; i++)
        {
            bool wasKeepOrig = clips[i].keepOriginalPositionY;
            bool wasFeet = clips[i].heightFromFeet;
            bool wasLockY = clips[i].lockRootHeightY;
            float wasOffset = clips[i].heightOffset;

            if (!clips[i].lockRootHeightY || clips[i].keepOriginalPositionY || !clips[i].heightFromFeet || Mathf.Abs(clips[i].heightOffset) > 0.0001f)
            {
                clips[i].lockRootHeightY = true;
                clips[i].keepOriginalPositionY = false;
                clips[i].heightFromFeet = true;
                clips[i].heightOffset = 0f;
                changed = true;
                sb.AppendLine($"• Animasyon Düzeltildi ({Path.GetFileName(assetPath)} / '{clips[i].name}'): ÖNCE[lockY={wasLockY}, keepOrigY={wasKeepOrig}, feet={wasFeet}, off={wasOffset:0.00}] -> SONRA[lockY=True, keepOrigY=False, feet=True, off=0.00]");
            }
            else
            {
                sb.AppendLine($"• Animasyon Zaten Doğru ({Path.GetFileName(assetPath)} / '{clips[i].name}'): lockY=True, keepOrigY=False, feet=True, off=0.00");
            }
        }

        if (changed)
        {
            importer.clipAnimations = clips;
            importer.SaveAndReimport();
        }
    }

    static List<GameObject> CollectAllSceneNpcs()
    {
        List<GameObject> list = new List<GameObject>();
        HashSet<GameObject> seen = new HashSet<GameObject>();

        void AddIfNew(GameObject go)
        {
            if (go == null || seen.Contains(go)) return;
            if (go.CompareTag("Player") || go.name == "Mobile_FreeSample_male_1") return;
            seen.Add(go);
            list.Add(go);
        }

        foreach (NPCDialogue c in UnityEngine.Object.FindObjectsByType<NPCDialogue>(FindObjectsInactive.Include))
            AddIfNew(c.gameObject);

        foreach (TownVillagerAI c in UnityEngine.Object.FindObjectsByType<TownVillagerAI>(FindObjectsInactive.Include))
            AddIfNew(c.gameObject);

        foreach (DeliveryNPC c in UnityEngine.Object.FindObjectsByType<DeliveryNPC>(FindObjectsInactive.Include))
            AddIfNew(c.gameObject);

        foreach (MotherHouseNPC c in UnityEngine.Object.FindObjectsByType<MotherHouseNPC>(FindObjectsInactive.Include))
            AddIfNew(c.gameObject);

        foreach (FlourArgumentNPC flour in UnityEngine.Object.FindObjectsByType<FlourArgumentNPC>(FindObjectsInactive.Include))
        {
            for (int i = 0; i < flour.transform.childCount; i++)
            {
                Transform child = flour.transform.GetChild(i);
                if (child != null && child.GetComponentInChildren<Renderer>(true) != null)
                {
                    AddIfNew(child.gameObject);
                }
            }
        }

        return list;
    }

    static void DiagnoseAndFixSingleNpc(GameObject npcRoot, StringBuilder sb)
    {
        Vector3 origRootPos = npcRoot.transform.position;
        NavMeshAgent agent = npcRoot.GetComponent<NavMeshAgent>();
        float origBaseOffset = agent != null ? agent.baseOffset : 0f;

        Animator anim = npcRoot.GetComponentInChildren<Animator>(true);
        Transform visualTf = (anim != null && anim.transform != npcRoot.transform) ? anim.transform : npcRoot.transform;
        float origVisualLocalY = visualTf.localPosition.y;

        // 1. Tam altındaki gerçek zemin yüzeyini Raycast ile ölç (kendi collider'larını ve Sea'yi yok say)
        bool foundGround = TryFindGroundBelow(npcRoot, out float groundY, out string groundName);
        if (!foundGround)
        {
            groundY = origRootPos.y;
            groundName = "(Raycast bulunamadı - mevcut Y korundu)";
        }

        // 2. NavMesh yüzeyini ölç (NavMeshAgent varsa)
        bool hasNavSample = false;
        float navY = groundY;
        if (agent != null && NavMesh.SamplePosition(new Vector3(origRootPos.x, groundY, origRootPos.z), out NavMeshHit navHit, 4.0f, NavMesh.AllAreas))
        {
            hasNavSample = true;
            navY = navHit.position.y;
        }

        // 3. Düzeltme öncesi en alt mesh/renderer sınırını ölç (gerçek baked vertex minY + bounds minY)
        MeasureNpcVisualBounds(npcRoot, out float beforeBoundsMinY, out float beforeVertexMinY, out float modelHeight);
        float beforeMinY = beforeVertexMinY;
        float sinkingBefore = groundY - beforeMinY;

        List<string> fixes = new List<string>();

        // 4. NavMeshAgent baseOffset ve kök pozisyon düzeltmesi
        if (agent != null)
        {
            // NavMeshAgent çalışma anında kökü (navY + baseOffset) yüksekliğine çeker.
            // Yerel bir NavMesh eğimi/tümseği (ör. bina/kutu kenarı) yürüyen NPC'nin tüm sahnedeki baseOffset'ini
            // bozmaması için yakın çevredeki en düz NavMesh-zemin farkını [-0.08, +0.08] aralığında güvenli hesapla.
            float desiredBaseOffset = hasNavSample ? ComputeSafeNavMeshBaseOffset(npcRoot, groundY, navY) : 0f;
            if (Mathf.Abs(desiredBaseOffset) < 0.02f) desiredBaseOffset = 0f;

            if (Mathf.Abs(agent.baseOffset - desiredBaseOffset) > 0.005f)
            {
                agent.baseOffset = desiredBaseOffset;
                fixes.Add($"baseOffset {origBaseOffset:0.00}->{desiredBaseOffset:0.00}");
            }

            float targetRootY = groundY;
            if (Mathf.Abs(npcRoot.transform.position.y - targetRootY) > 0.005f)
            {
                Vector3 p = npcRoot.transform.position;
                p.y = targetRootY;
                npcRoot.transform.position = p;
                fixes.Add($"rootY {origRootPos.y:0.00}->{targetRootY:0.00}");
            }

            // Ayakları tam groundY üzerine oturtmak için görsel alt objeyi hizala
            MeasureNpcVisualBounds(npcRoot, out _, out float curVertexMinY, out modelHeight);
            float footDelta = groundY - curVertexMinY;
            if (visualTf != npcRoot.transform && Mathf.Abs(footDelta) > 0.005f && Mathf.Abs(footDelta) < 2.5f)
            {
                float parentScaleY = visualTf.parent != null ? Mathf.Max(0.001f, Mathf.Abs(visualTf.parent.lossyScale.y)) : 1f;
                Vector3 lp = visualTf.localPosition;
                lp.y += footDelta / parentScaleY;
                visualTf.localPosition = lp;
                fixes.Add($"visualLocalY {origVisualLocalY:0.00}->{lp.y:0.00}");
            }
        }
        else
        {
            // Statik NPC (NavMeshAgent yok): doğrudan kök Y pozisyonunu ayak tabanı groundY olacak şekilde hizala
            float footDelta = groundY - beforeMinY;
            if (Mathf.Abs(footDelta) > 0.005f && Mathf.Abs(footDelta) < 2.5f)
            {
                Vector3 p = npcRoot.transform.position;
                p.y += footDelta;
                npcRoot.transform.position = p;
                fixes.Add($"rootY {origRootPos.y:0.00}->{p.y:0.00}");
            }
        }

        // 5. Rigidbody & Collider düzeltmeleri
        Rigidbody rb = npcRoot.GetComponent<Rigidbody>();
        if (rb != null && agent == null)
        {
            if (rb.useGravity || !rb.isKinematic)
            {
                rb.useGravity = false;
                rb.isKinematic = true;
                fixes.Add("Rigidbody(gravity=false, kinematic=true)");
            }
        }

        float safeHeight = Mathf.Clamp(modelHeight, 1.2f, 2.4f);
        CapsuleCollider cap = npcRoot.GetComponent<CapsuleCollider>();
        if (cap != null)
        {
            cap.height = safeHeight;
            cap.center = new Vector3(cap.center.x, safeHeight * 0.5f, cap.center.z);
            fixes.Add($"CapsuleCollider(h={safeHeight:0.00}, cy={safeHeight * 0.5f:0.00})");
        }

        BoxCollider box = npcRoot.GetComponent<BoxCollider>();
        if (box != null)
        {
            box.size = new Vector3(box.size.x, safeHeight, box.size.z);
            box.center = new Vector3(box.center.x, safeHeight * 0.5f, box.center.z);
        }

        if (agent != null)
        {
            agent.height = safeHeight;
        }

        // 6. Animator applyRootMotion = false doğrula
        Animator[] allAnims = npcRoot.GetComponentsInChildren<Animator>(true);
        for (int a = 0; a < allAnims.Length; a++)
        {
            if (allAnims[a] == null) continue;
            if (allAnims[a].applyRootMotion)
            {
                allAnims[a].applyRootMotion = false;
                fixes.Add("applyRootMotion=false");
            }
            allAnims[a].cullingMode = AnimatorCullingMode.CullUpdateTransforms;
        }

        MeasureNpcVisualBounds(npcRoot, out _, out float afterVertexMinY, out _);
        float sinkingAfter = groundY - afterVertexMinY;

        EditorUtility.SetDirty(npcRoot);
        if (visualTf != npcRoot.transform) EditorUtility.SetDirty(visualTf.gameObject);

        string fixSummary = fixes.Count > 0 ? string.Join(", ", fixes) : "Zaten hizalı";
        sb.AppendLine(
            $"  • {npcRoot.name} | zemin='{groundName}' (Y={groundY:0.00}, navY={(hasNavSample ? navY.ToString("0.00") : "yok")}) | " +
            $"ÖNCE minY={beforeMinY:0.00} (bounds={beforeBoundsMinY:0.00}, gömülme={sinkingBefore:+0.00;-0.00;0.00}m) -> " +
            $"SONRA minY={afterVertexMinY:0.00} (gömülme={sinkingAfter:+0.00;-0.00;0.00}m) | Düzeltmeler: {fixSummary}"
        );
    }

    static bool TryFindGroundBelow(GameObject npcRoot, out float groundY, out string groundName)
    {
        groundY = npcRoot.transform.position.y;
        groundName = "";

        Vector3 rayOrigin = new Vector3(npcRoot.transform.position.x, npcRoot.transform.position.y + 3.0f, npcRoot.transform.position.z);
        RaycastHit[] hits = Physics.RaycastAll(rayOrigin, Vector3.down, 12.0f, ~0, QueryTriggerInteraction.Ignore);
        if (hits == null || hits.Length == 0) return false;

        Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        for (int i = 0; i < hits.Length; i++)
        {
            Collider c = hits[i].collider;
            if (c == null) continue;

            Transform ct = c.transform;
            if (ct == npcRoot.transform || ct.IsChildOf(npcRoot.transform) || npcRoot.transform.IsChildOf(ct))
                continue;

            // Diğer NPC/oyuncu collider'larına veya denize çarpmayı yok say
            if (c.GetComponentInParent<TownVillagerAI>() != null ||
                c.GetComponentInParent<NPCDialogue>() != null ||
                c.GetComponentInParent<FlourArgumentNPC>() != null ||
                c.GetComponentInParent<CharacterMovement>() != null ||
                c.gameObject.name.Equals("Sea", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            groundY = hits[i].point.y;
            groundName = c.gameObject.name;
            return true;
        }

        return false;
    }

    static float ComputeSafeNavMeshBaseOffset(GameObject npcRoot, float groundY, float centerNavY)
    {
        // Düz zemin üzerindeki NavMesh yüksekliğiyle zemin arasındaki sistematik farkı ölç.
        // Yakındaki küçük prop/basamak eğimlerinden etkilenmemek için birkaç noktadan en düz (minimum mutlak fark) örneği al.
        float bestOffset = groundY - centerNavY;
        float bestAbs = Mathf.Abs(bestOffset);

        Vector3 origin = npcRoot.transform.position;
        Vector2[] offsets =
        {
            new Vector2(2f, 0f), new Vector2(-2f, 0f),
            new Vector2(0f, 2f), new Vector2(0f, -2f),
            new Vector2(3f, -2f), new Vector2(-3f, -2f)
        };

        for (int i = 0; i < offsets.Length; i++)
        {
            Vector3 probe = new Vector3(origin.x + offsets[i].x, groundY, origin.z + offsets[i].y);
            if (NavMesh.SamplePosition(probe, out NavMeshHit hit, 1.5f, NavMesh.AllAreas))
            {
                float diff = groundY - hit.position.y;
                if (Mathf.Abs(diff) < bestAbs)
                {
                    bestAbs = Mathf.Abs(diff);
                    bestOffset = diff;
                }
            }
        }

        // Yürüyen NPC'lerin düz zemine geçince gömülmesini engellemek için baseOffset'i güvenli aralıkta tut
        return Mathf.Clamp(bestOffset, -0.08f, 0.08f);
    }

    static void MeasureNpcVisualBounds(GameObject npcRoot, out float boundsMinY, out float vertexMinY, out float totalHeight)
    {
        boundsMinY = float.MaxValue;
        float boundsMaxY = float.MinValue;
        vertexMinY = float.MaxValue;
        float vertexMaxY = float.MinValue;

        Renderer[] rends = npcRoot.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < rends.Length; i++)
        {
            Renderer r = rends[i];
            if (r == null) continue;

            if (r.bounds.min.y < boundsMinY) boundsMinY = r.bounds.min.y;
            if (r.bounds.max.y > boundsMaxY) boundsMaxY = r.bounds.max.y;

            SkinnedMeshRenderer smr = r as SkinnedMeshRenderer;
            if (smr != null && smr.sharedMesh != null)
            {
                Mesh baked = new Mesh();
                smr.BakeMesh(baked, false);
                Vector3[] verts = baked.vertices;
                Transform t = smr.transform;
                for (int v = 0; v < verts.Length; v++)
                {
                    float wy = t.TransformPoint(verts[v]).y;
                    if (wy < vertexMinY) vertexMinY = wy;
                    if (wy > vertexMaxY) vertexMaxY = wy;
                }
                UnityEngine.Object.DestroyImmediate(baked);
            }
            else
            {
                MeshFilter mf = r.GetComponent<MeshFilter>();
                if (mf != null && mf.sharedMesh != null)
                {
                    Vector3[] verts = mf.sharedMesh.vertices;
                    Transform t = r.transform;
                    for (int v = 0; v < verts.Length; v++)
                    {
                        float wy = t.TransformPoint(verts[v]).y;
                        if (wy < vertexMinY) vertexMinY = wy;
                        if (wy > vertexMaxY) vertexMaxY = wy;
                    }
                }
            }
        }

        if (boundsMinY == float.MaxValue) boundsMinY = npcRoot.transform.position.y;
        if (vertexMinY == float.MaxValue) vertexMinY = boundsMinY;
        if (vertexMaxY == float.MinValue) vertexMaxY = boundsMaxY == float.MinValue ? npcRoot.transform.position.y + 1.6f : boundsMaxY;

        totalHeight = Mathf.Max(0.5f, vertexMaxY - vertexMinY);
    }

    static void EnsureStaticModelNoRigError(string assetPath, StringBuilder report)
    {
        ModelImporter importer = AssetImporter.GetAtPath(assetPath) as ModelImporter;
        if (importer == null) return;

        // İskeletsiz (unrigged) mesh ise Humanoid zorlayıp 'Hips not found' hatası üretme
        GameObject assetObj = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
        bool hasSkinnedMesh = assetObj != null && assetObj.GetComponentInChildren<SkinnedMeshRenderer>(true) != null;
        if (!hasSkinnedMesh && importer.animationType != ModelImporterAnimationType.None)
        {
            importer.animationType = ModelImporterAnimationType.None;
            importer.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
            importer.SaveAndReimport();
            report.AppendLine($"• İskeletsiz ham mesh temizlendi ({assetPath}): animationType=None (Rig hatası giderildi)");
        }
    }

    static void ConfigureModelImporter(string assetPath, bool requireHumanoid, bool createAvatar, bool enforceLoop, StringBuilder report)
    {
        ModelImporter importer = AssetImporter.GetAtPath(assetPath) as ModelImporter;
        if (importer == null)
        {
            report.AppendLine($"• UYARI: ModelImporter bulunamadı: {assetPath}");
            return;
        }

        bool changed = false;

        if (requireHumanoid && importer.animationType != ModelImporterAnimationType.Human)
        {
            importer.animationType = ModelImporterAnimationType.Human;
            changed = true;
        }

        if (createAvatar && importer.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel)
        {
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            changed = true;
        }

        if (enforceLoop)
        {
            ModelImporterClipAnimation[] clips = importer.clipAnimations;
            if (clips == null || clips.Length == 0)
            {
                clips = importer.defaultClipAnimations;
            }

            if (clips != null && clips.Length > 0)
            {
                bool clipChanged = false;
                for (int i = 0; i < clips.Length; i++)
                {
                    if (!clips[i].loopTime)
                    {
                        clips[i].loopTime = true;
                        clipChanged = true;
                    }
                }
                if (clipChanged)
                {
                    importer.clipAnimations = clips;
                    changed = true;
                }
            }
        }

        if (changed)
        {
            importer.SaveAndReimport();
            report.AppendLine($"• Reimport edildi ({assetPath}): animationType={importer.animationType}, avatarSetup={importer.avatarSetup}");
        }
        else
        {
            report.AppendLine($"• Doğrulandı ({assetPath}): animationType={importer.animationType}, avatarSetup={importer.avatarSetup}");
        }
    }

    static AnimationClip LoadFirstAnimationClip(string fbxPath)
    {
        UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(fbxPath);
        for (int i = 0; i < assets.Length; i++)
        {
            AnimationClip clip = assets[i] as AnimationClip;
            if (clip != null && !clip.name.StartsWith("__preview__", StringComparison.OrdinalIgnoreCase))
            {
                return clip;
            }
        }
        return null;
    }

    static Avatar LoadAvatarFromAsset(string fbxPath)
    {
        UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(fbxPath);
        for (int i = 0; i < assets.Length; i++)
        {
            Avatar av = assets[i] as Avatar;
            if (av != null && av.isValid && av.isHuman)
            {
                return av;
            }
        }
        return null;
    }

    static void ResolveRiggedNpcSource(out GameObject sourcePrefab, out Avatar validAvatar, out string note)
    {
        sourcePrefab = null;
        validAvatar = null;
        note = "";

        // 1. Önce Walking.fbx veya npc.fbx üzerinde SkinnedMeshRenderer + geçerli Humanoid Avatar kontrol et
        GameObject npcFbx = AssetDatabase.LoadAssetAtPath<GameObject>(NpcModelPath);
        Avatar npcFbxAvatar = LoadAvatarFromAsset(NpcModelPath);
        bool npcFbxSkinned = npcFbx != null && npcFbx.GetComponentInChildren<SkinnedMeshRenderer>(true) != null;

        if (npcFbxSkinned && npcFbxAvatar != null)
        {
            sourcePrefab = npcFbx;
            validAvatar = npcFbxAvatar;
            note = $"{NpcModelPath} (SkinnedMeshRenderer + Humanoid Avatar)";
            return;
        }

        GameObject walkFbx = AssetDatabase.LoadAssetAtPath<GameObject>(NpcWalkPath);
        Avatar walkFbxAvatar = LoadAvatarFromAsset(NpcWalkPath);
        bool walkFbxSkinned = walkFbx != null && walkFbx.GetComponentInChildren<SkinnedMeshRenderer>(true) != null;

        if (walkFbxSkinned && walkFbxAvatar != null)
        {
            sourcePrefab = walkFbx;
            validAvatar = walkFbxAvatar;
            note = $"{NpcWalkPath} (SkinnedMeshRenderer + Humanoid Avatar)";
            return;
        }

        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(NpcPrefabPath);
        if (prefab != null)
        {
            sourcePrefab = prefab;
            validAvatar = walkFbxAvatar != null ? walkFbxAvatar : npcFbxAvatar;
            note = $"{NpcPrefabPath} (Prefab + {(validAvatar != null ? validAvatar.name : "NoAvatar")})";
            return;
        }

        sourcePrefab = npcFbx != null ? npcFbx : walkFbx;
        validAvatar = npcFbxAvatar != null ? npcFbxAvatar : walkFbxAvatar;
        note = sourcePrefab != null ? AssetDatabase.GetAssetPath(sourcePrefab) : "Bulunamadı";
    }

    static AnimatorController CreateOrUpdateVillagerController(AnimationClip idleClip, AnimationClip walkClip)
    {
        EnsureFolder(ControllerFolder);

        if (File.Exists(VillagerControllerPath))
        {
            AssetDatabase.DeleteAsset(VillagerControllerPath);
        }

        AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(VillagerControllerPath);
        controller.AddParameter("IsWalking", AnimatorControllerParameterType.Bool);
        controller.AddParameter("Speed", AnimatorControllerParameterType.Float);

        AnimatorStateMachine sm = controller.layers[0].stateMachine;

        AnimatorState idleState = sm.AddState("Idle", new Vector3(260f, 60f, 0f));
        idleState.motion = idleClip;
        sm.defaultState = idleState;

        AnimatorState walkState = sm.AddState("Walk", new Vector3(260f, 170f, 0f));
        walkState.motion = walkClip;

        AnimatorStateTransition idleToWalk = idleState.AddTransition(walkState);
        idleToWalk.hasExitTime = false;
        idleToWalk.duration = 0.15f;
        idleToWalk.AddCondition(AnimatorConditionMode.If, 0f, "IsWalking");

        AnimatorStateTransition walkToIdle = walkState.AddTransition(idleState);
        walkToIdle.hasExitTime = false;
        walkToIdle.duration = 0.15f;
        walkToIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsWalking");

        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        return controller;
    }

    static float MeasureAzrailHeight()
    {
        GameObject azrailVis = GameObject.Find("AzrailVisual");
        if (azrailVis == null)
        {
            GameObject player = GameObject.FindWithTag("Player");
            if (player == null) player = GameObject.Find("Mobile_FreeSample_male_1");
            if (player != null) azrailVis = player;
        }

        if (azrailVis != null)
        {
            Renderer[] rends = azrailVis.GetComponentsInChildren<Renderer>(false);
            Bounds combined = new Bounds();
            bool hasBounds = false;
            for (int i = 0; i < rends.Length; i++)
            {
                if (rends[i] == null || !rends[i].enabled) continue;
                if (!hasBounds) { combined = rends[i].bounds; hasBounds = true; }
                else combined.Encapsulate(rends[i].bounds);
            }
            if (hasBounds && combined.size.y > 0.5f && combined.size.y < 5f)
            {
                return combined.size.y;
            }
        }

        return 1.85f;
    }

    static float MeasurePrefabRawHeight(GameObject prefab)
    {
        GameObject temp = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        if (temp == null) temp = UnityEngine.Object.Instantiate(prefab);
        temp.transform.position = Vector3.zero;
        temp.transform.rotation = Quaternion.identity;
        temp.transform.localScale = Vector3.one;

        float height = 1.8f;
        Renderer[] rends = temp.GetComponentsInChildren<Renderer>(true);
        Bounds combined = new Bounds();
        bool hasBounds = false;
        for (int i = 0; i < rends.Length; i++)
        {
            if (rends[i] == null) continue;
            if (!hasBounds) { combined = rends[i].bounds; hasBounds = true; }
            else combined.Encapsulate(rends[i].bounds);
        }
        if (hasBounds && combined.size.y > 0.05f)
        {
            height = combined.size.y;
        }

        UnityEngine.Object.DestroyImmediate(temp);
        return height;
    }

    static void ApplyNpcVisualToVillager(
        GameObject villagerRoot,
        GameObject visualPrefab,
        AnimatorController controller,
        Avatar avatar,
        Material material,
        float scale,
        float referenceHeight)
    {
        // Kök üzerindeki eski placeholder küp MeshRenderer / MeshFilter bileşenlerini temizle
        MeshRenderer rootMR = villagerRoot.GetComponent<MeshRenderer>();
        if (rootMR != null) UnityEngine.Object.DestroyImmediate(rootMR);
        MeshFilter rootMF = villagerRoot.GetComponent<MeshFilter>();
        if (rootMF != null) UnityEngine.Object.DestroyImmediate(rootMF);

        // Eski görsel alt objesi varsa temizle
        for (int c = villagerRoot.transform.childCount - 1; c >= 0; c--)
        {
            Transform child = villagerRoot.transform.GetChild(c);
            if (child != null && (child.name == "NpcVisual" || child.name.StartsWith("npc", StringComparison.OrdinalIgnoreCase) || child.name.StartsWith("Walking", StringComparison.OrdinalIgnoreCase)))
            {
                UnityEngine.Object.DestroyImmediate(child.gameObject);
            }
        }

        // Yeni NPC görselini alt obje olarak ekle
        GameObject visualObj = (GameObject)PrefabUtility.InstantiatePrefab(visualPrefab, villagerRoot.transform);
        if (visualObj == null)
        {
            visualObj = UnityEngine.Object.Instantiate(visualPrefab, villagerRoot.transform);
        }
        visualObj.name = "NpcVisual";
        visualObj.transform.localPosition = Vector3.zero;
        visualObj.transform.localRotation = Quaternion.identity;
        visualObj.transform.localScale = Vector3.one * scale;

        // Ayak tabanını kökün Y=0 hizasına oturt
        Renderer[] visRenderers = visualObj.GetComponentsInChildren<Renderer>(true);
        Bounds visBounds = new Bounds();
        bool hasBounds = false;
        for (int i = 0; i < visRenderers.Length; i++)
        {
            if (visRenderers[i] == null) continue;
            if (!hasBounds) { visBounds = visRenderers[i].bounds; hasBounds = true; }
            else visBounds.Encapsulate(visRenderers[i].bounds);

            if (material != null)
            {
                Material[] mats = new Material[Mathf.Max(1, visRenderers[i].sharedMaterials.Length)];
                for (int m = 0; m < mats.Length; m++) mats[m] = material;
                visRenderers[i].sharedMaterials = mats;
            }
        }

        if (hasBounds)
        {
            float footOffset = villagerRoot.transform.position.y - visBounds.min.y;
            if (Mathf.Abs(footOffset) > 0.005f && Mathf.Abs(footOffset) < 3f)
            {
                visualObj.transform.localPosition = new Vector3(0f, footOffset, 0f);
            }
        }

        // Animator ayarları
        Animator anim = visualObj.GetComponent<Animator>();
        if (anim == null) anim = visualObj.AddComponent<Animator>();
        anim.runtimeAnimatorController = controller;
        if (avatar != null) anim.avatar = avatar;
        anim.applyRootMotion = false;
        anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;

        // Kök üzerindeki gereksiz çift Animator varsa kaldır (Animator çocuk görsel üzerinde çalışsın)
        Animator rootAnim = villagerRoot.GetComponent<Animator>();
        if (rootAnim != null) UnityEngine.Object.DestroyImmediate(rootAnim);

        // Collider ve NavMeshAgent yüksekliğini karakter boyuna hizala
        float charH = Mathf.Clamp(referenceHeight * 0.96f, 1.4f, 2.3f);
        BoxCollider box = villagerRoot.GetComponent<BoxCollider>();
        if (box != null)
        {
            box.center = new Vector3(0f, charH * 0.5f, 0f);
            box.size = new Vector3(0.65f, charH, 0.65f);
        }

        NavMeshAgent agent = villagerRoot.GetComponent<NavMeshAgent>();
        if (agent != null)
        {
            agent.baseOffset = 0f;
            agent.height = charH;
            agent.radius = 0.35f;
        }
    }

    static Vector3 ResolveTownSpawnAnchor(List<TownVillagerAI> existing)
    {
        GameObject carnival = GameObject.Find("CarnivalGroup");
        if (carnival != null) return carnival.transform.position;

        GameObject flour = GameObject.Find("FlourArgumentGroup");
        if (flour != null) return flour.transform.position;

        if (existing != null && existing.Count > 0 && existing[0] != null)
            return existing[0].transform.position;

        return new Vector3(48f, 0f, -12f);
    }

    static Vector3 FindSafeTownNavMeshSpot(Vector3 anchor, List<Vector3> occupied, int indexSeed)
    {
        // Kasaba meydanı ve sokakları etrafında önceden belirlenmiş güvenli ofset adayları
        Vector3[] offsets =
        {
            new Vector3(0f, 0f, 0f),
            new Vector3(4.2f, 0f, -2.5f),
            new Vector3(-4.5f, 0f, 2.8f),
            new Vector3(5.8f, 0f, 3.6f),
            new Vector3(-3.8f, 0f, -4.4f),
            new Vector3(8.0f, 0f, -1.2f),
            new Vector3(-6.5f, 0f, -1.5f),
            new Vector3(2.5f, 0f, 6.2f)
        };

        for (int attempt = 0; attempt < offsets.Length + 12; attempt++)
        {
            Vector3 candidate;
            if (attempt < offsets.Length)
            {
                candidate = anchor + offsets[(attempt + indexSeed) % offsets.Length];
            }
            else
            {
                float angle = (attempt * 47f + indexSeed * 73f) * Mathf.Deg2Rad;
                float r = 3.5f + (attempt - offsets.Length) * 1.1f;
                candidate = anchor + new Vector3(Mathf.Cos(angle) * r, 0f, Mathf.Sin(angle) * r);
            }

            if (NavMesh.SamplePosition(candidate, out NavMeshHit hit, 4.0f, NavMesh.AllAreas))
            {
                if (IsTooCloseToAny(hit.position, occupied, 2.4f))
                    continue;

                if (IsInsideBuildingObstacle(hit.position))
                    continue;

                return hit.position;
            }
        }

        // NavMesh henüz yoksa güvenli açık ofset dön
        Vector3 fallback = anchor + offsets[indexSeed % offsets.Length];
        return fallback;
    }

    static bool IsTooCloseToAny(Vector3 pos, List<Vector3> others, float minDistance)
    {
        float minSq = minDistance * minDistance;
        for (int i = 0; i < others.Count; i++)
        {
            Vector3 diff = pos - others[i];
            diff.y = 0f;
            if (diff.sqrMagnitude < minSq) return true;
        }
        return false;
    }

    static bool IsInsideBuildingObstacle(Vector3 groundPos)
    {
        Collider[] overlaps = Physics.OverlapCapsule(
            groundPos + Vector3.up * 0.45f,
            groundPos + Vector3.up * 1.65f,
            0.42f,
            ~0,
            QueryTriggerInteraction.Ignore
        );

        for (int i = 0; i < overlaps.Length; i++)
        {
            Collider c = overlaps[i];
            if (c == null) continue;
            string n = c.gameObject.name;
            if (n.IndexOf("Ground", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Terrain", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Cube", StringComparison.OrdinalIgnoreCase) >= 0 && c.bounds.size.x > 20f)
            {
                continue;
            }
            return true;
        }
        return false;
    }

    static void EnsureFolder(string assetFolderPath)
    {
        if (string.IsNullOrEmpty(assetFolderPath) || AssetDatabase.IsValidFolder(assetFolderPath))
            return;

        string parent = Path.GetDirectoryName(assetFolderPath)?.Replace('\\', '/');
        string folderName = Path.GetFileName(assetFolderPath);
        if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
        {
            EnsureFolder(parent);
        }
        AssetDatabase.CreateFolder(parent, folderName);
    }
}
