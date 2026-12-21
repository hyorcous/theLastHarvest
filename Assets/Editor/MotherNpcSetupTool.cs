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

public static class MotherNpcSetupTool
{
    private const string MotherRawModelPath = "Assets/Art/Models/mother.fbx";
    private const string MotherAnimatedPrefabPath = "Assets/Art/Prefabs/Characters/mother_animated.prefab";
    private const string MotherNpcPrefabPath = "Assets/Art/Prefabs/Characters/MotherNPC.prefab";
    private const string MotherMaterialPath = "Assets/Art/Materials/mother.mat";

    private const string MotherIdleFbxPath = "Assets/Animations/mother/Idle (1).fbx";
    private const string MotherTalkFbxPath = "Assets/Animations/mother/Talking.fbx";
    private const string MotherWalkFbxPath = "Assets/Animations/mother/Walking (1).fbx";
    private const string FallbackIdleFbxPath = "Assets/Animations/Farmer/Farmer@Idle.fbx";

    private const string ControllerFolder = "Assets/Animations/NPCs";
    private const string MotherControllerPath = "Assets/Animations/NPCs/Mother.controller";

    private static readonly string[] TargetScenePaths =
    {
        "Assets/Scenes/IslandScene.unity",
        "Assets/Scenes/HouseInteriorScene.unity"
    };

    [MenuItem("Tools/The Last Harvest/Setup Mother NPC (Rig, URP, Prefab & Scenes)")]
    public static void SetupMotherNpc()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogError("[MotherNpcSetupTool] Play Mode aktifken çalıştırılamaz.");
            return;
        }

        string originalScenePath = SceneManager.GetActiveScene().path;
        StringBuilder sb = new StringBuilder();
        sb.AppendLine("========== [MotherNpcSetupTool] Kurulum & Doğrulama Raporu ==========");

        // 1. Model & Animasyon Rig (Humanoid, CreateFromThisModel) + Feet + Loop Ayarları
        ConfigureRawMotherModelSafe(MotherRawModelPath, sb);
        ConfigureMotherAnimFbx(MotherIdleFbxPath, sb);
        ConfigureMotherAnimFbx(MotherTalkFbxPath, sb);
        ConfigureMotherAnimFbx(MotherWalkFbxPath, sb);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        // 2. URP Materyal Kontrolü / Dönüşümü
        Material motherMat = VerifyAndUpgradeMaterialToURP(MotherMaterialPath, sb);

        // 3. Anne'nin KENDİ Humanoid Avatar'ı ve Animasyon Klipleri
        AnimationClip idleClip = LoadFirstAnimationClip(MotherIdleFbxPath);
        string idleSource = MotherIdleFbxPath;
        if (idleClip == null)
        {
            idleClip = LoadFirstAnimationClip(FallbackIdleFbxPath);
            idleSource = FallbackIdleFbxPath;
        }

        AnimationClip walkClip = LoadFirstAnimationClip(MotherWalkFbxPath);
        AnimationClip talkClip = LoadFirstAnimationClip(MotherTalkFbxPath);

        Avatar motherAvatar = LoadValidHumanoidAvatar(MotherWalkFbxPath);
        if (motherAvatar == null) motherAvatar = LoadValidHumanoidAvatar(MotherIdleFbxPath);
        if (motherAvatar == null) motherAvatar = LoadValidHumanoidAvatar(MotherTalkFbxPath);
        if (motherAvatar == null) motherAvatar = LoadValidHumanoidAvatar(MotherRawModelPath);

        sb.AppendLine($"• Kullanılan Idle Klibi: {(idleClip != null ? $"{idleClip.name} ({idleSource}, loop={idleClip.isLooping})" : "BULUNAMADI")}");
        sb.AppendLine($"• Walk Klibi: {(walkClip != null ? walkClip.name : "Yok")} | Talk Klibi: {(talkClip != null ? talkClip.name : "Yok")}");
        sb.AppendLine($"• Anne Avatar: {(motherAvatar != null ? $"{motherAvatar.name} (valid={motherAvatar.isValid}, human={motherAvatar.isHuman})" : "NULL")}");

        // 4. Assets/Animations/NPCs/Mother.controller oluştur / güncelle
        AnimatorController motherController = CreateOrUpdateMotherController(idleClip, walkClip, talkClip);
        sb.AppendLine($"• Controller: {MotherControllerPath} (Idle [Varsayılan], Walk [IsWalking], Talk [IsTalking])");

        // 5. mother_animated.prefab Animator/Material temizliği
        UpdateMotherAnimatedPrefab(motherController, motherAvatar, motherMat, sb);

        // 6. Azrail referans boyunu ölçüp orantılı hedef boy hesapla
        float azrailHeight = MeasureReferenceAzrailHeight();
        GameObject visualPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(MotherAnimatedPrefabPath);
        if (visualPrefab == null) visualPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(MotherWalkFbxPath);
        if (visualPrefab == null) visualPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(MotherIdleFbxPath);

        if (visualPrefab == null)
        {
            Debug.LogError("[MotherNpcSetupTool] Geçerli rigli Anne görsel prefab/modeli bulunamadı!");
            return;
        }

        float rawHeight = MeasurePrefabBakedHeight(visualPrefab);
        float targetHeight = Mathf.Clamp(azrailHeight * 0.92f, 1.50f, 1.85f);
        float targetScale = rawHeight > 0.05f ? Mathf.Clamp(targetHeight / rawHeight, 0.25f, 4.0f) : 1.20f;
        sb.AppendLine($"• Seçilen Anne Modeli: {AssetDatabase.GetAssetPath(visualPrefab)} | Ham Boy={rawHeight:0.00}m | Azrail={azrailHeight:0.00}m -> Hedef Boy={targetHeight:0.00}m (Ölçek={targetScale:0.00})");

        // 7. MotherNPC.prefab güncelle (root & DeliveryNPC / diyalog bağlantıları korunur)
        UpdateMotherNpcPrefab(visualPrefab, motherController, motherAvatar, motherMat, targetScale, targetHeight, sb);

        // 8. IslandScene ve HouseInteriorScene içinde Anne (DeliveryNPC / MotherHouseNPC) objelerini güncelle & zemine oturt
        List<string> updatedScenes = new List<string>();
        for (int i = 0; i < TargetScenePaths.Length; i++)
        {
            string scenePath = TargetScenePaths[i];
            if (!File.Exists(scenePath)) continue;

            if (ProcessSceneMotherNpcs(scenePath, visualPrefab, motherController, motherAvatar, motherMat, targetScale, targetHeight, sb))
            {
                updatedScenes.Add(Path.GetFileNameWithoutExtension(scenePath));
            }
        }

        // Orijinal sahneye dön
        if (!string.IsNullOrEmpty(originalScenePath) && File.Exists(originalScenePath))
        {
            EditorSceneManager.OpenScene(originalScenePath, OpenSceneMode.Single);
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        sb.AppendLine($"• Güncellenen Sahne(ler): {(updatedScenes.Count > 0 ? string.Join(", ", updatedScenes) : "Yalnızca MotherNPC.prefab (sahnelerde ek kopya bulunmadı)")}");
        sb.AppendLine("=====================================================================");
        Debug.Log(sb.ToString());
    }

    static void ConfigureRawMotherModelSafe(string assetPath, StringBuilder sb)
    {
        if (!File.Exists(assetPath)) return;

        ModelImporter importer = AssetImporter.GetAtPath(assetPath) as ModelImporter;
        if (importer == null) return;

        GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
        bool hasSkinnedMesh = asset != null && asset.GetComponentInChildren<SkinnedMeshRenderer>(true) != null;

        if (hasSkinnedMesh)
        {
            bool changed = false;
            if (importer.animationType != ModelImporterAnimationType.Human)
            {
                importer.animationType = ModelImporterAnimationType.Human;
                changed = true;
            }
            if (importer.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel)
            {
                importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                changed = true;
            }
            if (changed)
            {
                importer.SaveAndReimport();
                sb.AppendLine($"• Ham model Humanoid + CreateFromThisModel yapıldı: {assetPath}");
            }
        }
        else
        {
            if (importer.animationType != ModelImporterAnimationType.None)
            {
                importer.animationType = ModelImporterAnimationType.None;
                importer.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
                importer.SaveAndReimport();
            }
            sb.AppendLine($"• Ham model ({assetPath}) iskeletsiz (static mesh) olduğu için animationType=None korundu (rig hatası önlendi).");
        }
    }

    static void ConfigureMotherAnimFbx(string assetPath, StringBuilder sb)
    {
        if (!File.Exists(assetPath)) return;

        ModelImporter importer = AssetImporter.GetAtPath(assetPath) as ModelImporter;
        if (importer == null) return;

        bool changed = false;

        if (importer.animationType != ModelImporterAnimationType.Human)
        {
            importer.animationType = ModelImporterAnimationType.Human;
            changed = true;
        }

        if (importer.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel)
        {
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            changed = true;
        }

        ModelImporterClipAnimation[] clips = importer.clipAnimations;
        if (clips == null || clips.Length == 0)
            clips = importer.defaultClipAnimations;

        if (clips != null && clips.Length > 0)
        {
            bool clipChanged = false;
            for (int i = 0; i < clips.Length; i++)
            {
                if (!clips[i].loopTime ||
                    !clips[i].lockRootHeightY ||
                    clips[i].keepOriginalPositionY ||
                    !clips[i].heightFromFeet ||
                    Mathf.Abs(clips[i].heightOffset) > 0.0001f)
                {
                    clips[i].loopTime = true;
                    clips[i].lockRootHeightY = true;
                    clips[i].keepOriginalPositionY = false;
                    clips[i].heightFromFeet = true;
                    clips[i].heightOffset = 0f;
                    clipChanged = true;
                }
            }

            if (clipChanged)
            {
                importer.clipAnimations = clips;
                changed = true;
            }
        }

        if (changed)
        {
            importer.SaveAndReimport();
            sb.AppendLine($"• Rig & Feet Reimport edildi ({Path.GetFileName(assetPath)}): Humanoid + CreateFromThisModel + loopTime=True + lockY=True + keepOrigY=False + feet=True + off=0");
        }
        else
        {
            sb.AppendLine($"• Rig & Feet zaten güncel ({Path.GetFileName(assetPath)})");
        }
    }

    static Material VerifyAndUpgradeMaterialToURP(string matPath, StringBuilder sb)
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat == null)
        {
            sb.AppendLine($"• UYARI: Materyal bulunamadı: {matPath}");
            return null;
        }

        string shaderName = mat.shader != null ? mat.shader.name : "NULL";
        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");

        bool needsUpgrade = urpLit != null &&
            (string.IsNullOrEmpty(shaderName) ||
             shaderName == "Standard" ||
             shaderName.StartsWith("Legacy Shaders/", StringComparison.OrdinalIgnoreCase) ||
             shaderName.Contains("InternalErrorShader"));

        if (needsUpgrade)
        {
            Texture mainTex = mat.HasProperty("_MainTex") ? mat.GetTexture("_MainTex") : null;
            Color mainCol = mat.HasProperty("_Color") ? mat.GetColor("_Color") : Color.white;
            Texture bumpMap = mat.HasProperty("_BumpMap") ? mat.GetTexture("_BumpMap") : null;
            Texture metallicMap = mat.HasProperty("_MetallicGlossMap") ? mat.GetTexture("_MetallicGlossMap") : null;
            Texture emissionMap = mat.HasProperty("_EmissionMap") ? mat.GetTexture("_EmissionMap") : null;
            Color emissionCol = mat.HasProperty("_EmissionColor") ? mat.GetColor("_EmissionColor") : Color.black;

            mat.shader = urpLit;
            if (mainTex != null && mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", mainTex);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", mainCol);
            if (bumpMap != null && mat.HasProperty("_BumpMap")) mat.SetTexture("_BumpMap", bumpMap);
            if (metallicMap != null && mat.HasProperty("_MetallicGlossMap")) mat.SetTexture("_MetallicGlossMap", metallicMap);
            if (emissionMap != null && mat.HasProperty("_EmissionMap"))
            {
                mat.SetTexture("_EmissionMap", emissionMap);
                mat.SetColor("_EmissionColor", emissionCol);
                mat.EnableKeyword("_EMISSION");
            }
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            sb.AppendLine($"• Materyal URP'ye dönüştürüldü ({matPath}): '{shaderName}' -> 'Universal Render Pipeline/Lit' (dokular korundu)");
        }
        else
        {
            if (!mat.enableInstancing)
            {
                mat.enableInstancing = true;
                EditorUtility.SetDirty(mat);
            }
            Texture baseMap = mat.HasProperty("_BaseMap") ? mat.GetTexture("_BaseMap") : null;
            sb.AppendLine($"• Materyal zaten URP uyumlu ({matPath}): Shader='{shaderName}', BaseMap='{(baseMap != null ? baseMap.name : "Yok")}', URP dönüşümü gerekmedi.");
        }

        return mat;
    }

    static AnimatorController CreateOrUpdateMotherController(AnimationClip idleClip, AnimationClip walkClip, AnimationClip talkClip)
    {
        EnsureFolder(ControllerFolder);

        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(MotherControllerPath);
        if (controller == null)
        {
            controller = AnimatorController.CreateAnimatorControllerAtPath(MotherControllerPath);
        }

        // Parametreleri garanti et (Villager.controller uyumlu)
        EnsureParam(controller, "IsWalking", AnimatorControllerParameterType.Bool);
        EnsureParam(controller, "Speed", AnimatorControllerParameterType.Float);
        EnsureParam(controller, "IsTalking", AnimatorControllerParameterType.Bool);

        AnimatorStateMachine sm = controller.layers[0].stateMachine;

        // Mevcut state'leri temizle (GUID korunur)
        ChildAnimatorState[] existingStates = sm.states;
        for (int i = existingStates.Length - 1; i >= 0; i--)
        {
            sm.RemoveState(existingStates[i].state);
        }

        AnimatorState idleState = sm.AddState("Idle", new Vector3(260f, 60f, 0f));
        idleState.motion = idleClip;
        sm.defaultState = idleState;

        if (walkClip != null)
        {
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
        }

        if (talkClip != null)
        {
            AnimatorState talkState = sm.AddState("Talk", new Vector3(520f, 60f, 0f));
            talkState.motion = talkClip;

            AnimatorStateTransition idleToTalk = idleState.AddTransition(talkState);
            idleToTalk.hasExitTime = false;
            idleToTalk.duration = 0.15f;
            idleToTalk.AddCondition(AnimatorConditionMode.If, 0f, "IsTalking");

            AnimatorStateTransition talkToIdle = talkState.AddTransition(idleState);
            talkToIdle.hasExitTime = false;
            talkToIdle.duration = 0.15f;
            talkToIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsTalking");
        }

        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        return controller;
    }

    static void EnsureParam(AnimatorController controller, string name, AnimatorControllerParameterType type)
    {
        for (int i = 0; i < controller.parameters.Length; i++)
        {
            if (controller.parameters[i].name == name && controller.parameters[i].type == type)
                return;
        }
        controller.AddParameter(name, type);
    }

    static void UpdateMotherAnimatedPrefab(AnimatorController controller, Avatar avatar, Material mat, StringBuilder sb)
    {
        if (!File.Exists(MotherAnimatedPrefabPath)) return;

        GameObject root = PrefabUtility.LoadPrefabContents(MotherAnimatedPrefabPath);
        try
        {
            root.transform.localPosition = Vector3.zero;
            root.transform.localRotation = Quaternion.identity;
            root.transform.localScale = Vector3.one;

            Animator anim = root.GetComponent<Animator>();
            if (anim == null) anim = root.AddComponent<Animator>();
            anim.runtimeAnimatorController = controller;
            if (avatar != null) anim.avatar = avatar;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;

            if (mat != null)
            {
                Renderer[] rends = root.GetComponentsInChildren<Renderer>(true);
                for (int i = 0; i < rends.Length; i++)
                {
                    if (rends[i] == null) continue;
                    Material[] mats = new Material[Mathf.Max(1, rends[i].sharedMaterials.Length)];
                    for (int m = 0; m < mats.Length; m++) mats[m] = mat;
                    rends[i].sharedMaterials = mats;
                }
            }

            PrefabUtility.SaveAsPrefabAsset(root, MotherAnimatedPrefabPath);
            sb.AppendLine($"• {MotherAnimatedPrefabPath} güncellendi (Controller=Mother, applyRootMotion=False, localPosition=0).");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    static void UpdateMotherNpcPrefab(
        GameObject visualPrefab,
        AnimatorController controller,
        Avatar avatar,
        Material mat,
        float targetScale,
        float targetHeight,
        StringBuilder sb)
    {
        if (!File.Exists(MotherNpcPrefabPath)) return;

        GameObject root = PrefabUtility.LoadPrefabContents(MotherNpcPrefabPath);
        try
        {
            // Eski placeholder küre görselini kaldır (DeliveryNPC vb. scriptlere DOKUNMA)
            MeshRenderer rootMR = root.GetComponent<MeshRenderer>();
            if (rootMR != null) UnityEngine.Object.DestroyImmediate(rootMR);
            MeshFilter rootMF = root.GetComponent<MeshFilter>();
            if (rootMF != null) UnityEngine.Object.DestroyImmediate(rootMF);

            // Eski esnetilmiş küre ölçeğini (0.64, 1.40, 0.60) temiz (1,1,1) yap
            root.transform.localScale = Vector3.one;

            // Eski görsel alt objeleri temizle
            for (int c = root.transform.childCount - 1; c >= 0; c--)
            {
                Transform child = root.transform.GetChild(c);
                if (child != null && (child.name == "MotherVisual" || child.name.IndexOf("mother", StringComparison.OrdinalIgnoreCase) >= 0))
                {
                    UnityEngine.Object.DestroyImmediate(child.gameObject);
                }
            }

            // Yeni rigli Anne modelini alt obje olarak ekle
            GameObject visual = InstantiateMotherVisual(root.transform, visualPrefab, controller, avatar, mat, targetScale);
            AlignChildFeetToParentOrigin(root, visual);

            // Collider güncelle (eski SphereCollider yerine model boyuna uygun CapsuleCollider)
            SphereCollider oldSphere = root.GetComponent<SphereCollider>();
            if (oldSphere != null) UnityEngine.Object.DestroyImmediate(oldSphere);

            CapsuleCollider cap = root.GetComponent<CapsuleCollider>();
            if (cap == null) cap = root.AddComponent<CapsuleCollider>();
            cap.height = targetHeight;
            cap.radius = 0.32f;
            cap.center = new Vector3(0f, targetHeight * 0.5f, 0f);
            cap.direction = 1;

            Rigidbody rb = root.GetComponent<Rigidbody>();
            if (rb != null && root.GetComponent<NavMeshAgent>() == null)
            {
                rb.useGravity = false;
                rb.isKinematic = true;
            }

            PrefabUtility.SaveAsPrefabAsset(root, MotherNpcPrefabPath);
            DeliveryNPC delivery = root.GetComponent<DeliveryNPC>();
            sb.AppendLine($"• {MotherNpcPrefabPath} güncellendi: MotherVisual eklendi (scale={targetScale:0.00}), CapsuleCollider(h={targetHeight:0.00}, cy={targetHeight * 0.5f:0.00}), DeliveryNPC korundu={(delivery != null)}.");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    static bool ProcessSceneMotherNpcs(
        string scenePath,
        GameObject visualPrefab,
        AnimatorController controller,
        Avatar avatar,
        Material mat,
        float targetScale,
        float targetHeight,
        StringBuilder sb)
    {
        Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
        List<GameObject> motherRoots = new List<GameObject>();
        HashSet<GameObject> seen = new HashSet<GameObject>();

        foreach (DeliveryNPC d in UnityEngine.Object.FindObjectsByType<DeliveryNPC>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (d != null && seen.Add(d.gameObject)) motherRoots.Add(d.gameObject);
        }

        foreach (MotherHouseNPC m in UnityEngine.Object.FindObjectsByType<MotherHouseNPC>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (m != null && seen.Add(m.gameObject)) motherRoots.Add(m.gameObject);
        }

        if (motherRoots.Count == 0)
        {
            sb.AppendLine($"• [{scene.name}] Sahnede DeliveryNPC / MotherHouseNPC objesi bulunamadı (atlandı).");
            return false;
        }

        for (int i = 0; i < motherRoots.Count; i++)
        {
            GameObject root = motherRoots[i];
            bool isPrefabInstance = PrefabUtility.IsPartOfPrefabInstance(root);

            // Prefab değilse görselini doğrudan güncelle
            if (!isPrefabInstance)
            {
                MeshRenderer rootMR = root.GetComponent<MeshRenderer>();
                if (rootMR != null) rootMR.enabled = false;

                for (int c = root.transform.childCount - 1; c >= 0; c--)
                {
                    Transform ch = root.transform.GetChild(c);
                    if (ch != null && ch.name == "MotherVisual")
                        UnityEngine.Object.DestroyImmediate(ch.gameObject);
                }

                root.transform.localScale = Vector3.one;
                GameObject vis = InstantiateMotherVisual(root.transform, visualPrefab, controller, avatar, mat, targetScale);
                AlignChildFeetToParentOrigin(root, vis);
            }
            else
            {
                // Prefab override'ında eski non-uniform scale kalmışsa temizle
                if ((root.transform.localScale - Vector3.one).sqrMagnitude > 0.0001f)
                {
                    root.transform.localScale = Vector3.one;
                }
            }

            // Yön: Eğer eski placeholder varsayılan rotasyondaysa (0,0,0), oda çıkış kapısına / oyuncu geliş yönüne bakacak şekilde döndür
            OrientMotherTowardPlayerEntry(root);

            // Zemin (groundY) ölçümü ve tam ayak hizası
            bool foundGround = TryFindGroundBelow(root, out float groundY, out string groundName);
            if (!foundGround)
            {
                groundY = root.transform.position.y;
                groundName = "(Raycast bulunamadı)";
            }

            MeasureBakedAndBounds(root, out float beforeBoundsMinY, out float beforeFootMinY, out float measuredH);

            NavMeshAgent agent = root.GetComponent<NavMeshAgent>();
            if (agent != null)
            {
                if (NavMesh.SamplePosition(new Vector3(root.transform.position.x, groundY, root.transform.position.z), out NavMeshHit nh, 3f, NavMesh.AllAreas))
                {
                    agent.baseOffset = Mathf.Clamp(groundY - nh.position.y, -0.08f, 0.08f);
                }
                Vector3 rp = root.transform.position;
                rp.y = groundY;
                root.transform.position = rp;

                Transform visTf = root.transform.Find("MotherVisual");
                if (visTf != null)
                {
                    MeasureBakedAndBounds(root, out _, out float curFootMinY, out _);
                    float delta = groundY - curFootMinY;
                    if (Mathf.Abs(delta) > 0.002f && Mathf.Abs(delta) < 3f)
                    {
                        Vector3 lp = visTf.localPosition;
                        lp.y += delta;
                        visTf.localPosition = lp;
                    }
                }
            }
            else
            {
                float delta = groundY - beforeFootMinY;
                if (Mathf.Abs(delta) > 0.002f && Mathf.Abs(delta) < 4f)
                {
                    Vector3 rp = root.transform.position;
                    rp.y += delta;
                    root.transform.position = rp;
                }
            }

            // Collider & Rigidbody & Animator doğrulaması
            float safeH = Mathf.Clamp(measuredH > 0.5f ? measuredH : targetHeight, 1.3f, 2.2f);
            CapsuleCollider cap = root.GetComponent<CapsuleCollider>();
            if (cap == null) cap = root.AddComponent<CapsuleCollider>();
            cap.height = safeH;
            cap.radius = 0.32f;
            cap.center = new Vector3(0f, safeH * 0.5f, 0f);

            Rigidbody rb = root.GetComponent<Rigidbody>();
            if (rb != null && agent == null)
            {
                rb.useGravity = false;
                rb.isKinematic = true;
            }

            Animator anim = root.GetComponentInChildren<Animator>(true);
            string avatarName = "NULL";
            if (anim != null)
            {
                anim.runtimeAnimatorController = controller;
                if (avatar != null) anim.avatar = avatar;
                anim.applyRootMotion = false;
                anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
                avatarName = anim.avatar != null ? anim.avatar.name : "NULL";
            }

            MeasureBakedAndBounds(root, out float afterBoundsMinY, out float afterFootMinY, out _);
            Transform visualTf = root.transform.Find("MotherVisual");
            Vector3 finalVisualScale = visualTf != null ? visualTf.localScale : root.transform.localScale;

            DeliveryNPC del = root.GetComponent<DeliveryNPC>();
            MotherHouseNPC mh = root.GetComponent<MotherHouseNPC>();
            NPCDialogue diag = root.GetComponent<NPCDialogue>();

            EditorUtility.SetDirty(root);
            sb.AppendLine(
                $"• [{scene.name}] {root.name} güncellendi:\n" +
                $"    zemin='{groundName}' groundY={groundY:0.000} | bounds.min.y={afterBoundsMinY:0.000} | footVertexMinY={afterFootMinY:0.000} (sapma={(afterFootMinY - groundY):+0.000;-0.000;0.000}m)\n" +
                $"    rootScale={root.transform.localScale} | visualLocalScale={finalVisualScale} | rotY={root.transform.eulerAngles.y:0.#}° | Animator.avatar='{avatarName}'\n" +
                $"    Script bağları sağlam: DeliveryNPC={(del != null)} (required={del?.requiredCrops ?? 0}, dialogueLines={del?.deliveryDialogue?.Length ?? 0}), MotherHouseNPC={(mh != null)}, NPCDialogue={(diag != null)}"
            );
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        return true;
    }

    static GameObject InstantiateMotherVisual(
        Transform parent,
        GameObject visualPrefab,
        AnimatorController controller,
        Avatar avatar,
        Material mat,
        float scale)
    {
        GameObject vis = (GameObject)PrefabUtility.InstantiatePrefab(visualPrefab, parent);
        if (vis == null) vis = UnityEngine.Object.Instantiate(visualPrefab, parent);
        vis.name = "MotherVisual";
        vis.transform.localPosition = Vector3.zero;
        vis.transform.localRotation = Quaternion.identity;
        vis.transform.localScale = Vector3.one * scale;

        if (mat != null)
        {
            Renderer[] rends = vis.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < rends.Length; i++)
            {
                if (rends[i] == null) continue;
                Material[] mats = new Material[Mathf.Max(1, rends[i].sharedMaterials.Length)];
                for (int m = 0; m < mats.Length; m++) mats[m] = mat;
                rends[i].sharedMaterials = mats;
            }
        }

        Animator anim = vis.GetComponent<Animator>();
        if (anim == null) anim = vis.AddComponent<Animator>();
        anim.runtimeAnimatorController = controller;
        if (avatar != null) anim.avatar = avatar;
        anim.applyRootMotion = false;
        anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;

        return vis;
    }

    static void AlignChildFeetToParentOrigin(GameObject root, GameObject visualChild)
    {
        MeasureBakedAndBounds(visualChild, out _, out float footMinY, out _);
        float delta = root.transform.position.y - footMinY;
        if (Mathf.Abs(delta) > 0.002f && Mathf.Abs(delta) < 3f)
        {
            Vector3 lp = visualChild.transform.localPosition;
            lp.y += delta;
            visualChild.transform.localPosition = lp;
        }
    }

    static void OrientMotherTowardPlayerEntry(GameObject root)
    {
        // Zaten anlamlı bir açıya döndürülmüşse koru
        if (Quaternion.Angle(root.transform.rotation, Quaternion.identity) > 5f)
            return;

        // Oyuncu veya oda kapısına (ExitDoor / SceneDoor) doğru Y ekseninde çevir
        Vector3? lookTarget = null;
        SceneDoor door = UnityEngine.Object.FindFirstObjectByType<SceneDoor>();
        if (door != null) lookTarget = door.transform.position;
        else
        {
            GameObject player = GameObject.FindWithTag("Player");
            if (player == null) player = GameObject.Find("Mobile_FreeSample_male_1");
            if (player != null) lookTarget = player.transform.position;
        }

        if (lookTarget.HasValue)
        {
            Vector3 dir = lookTarget.Value - root.transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.01f)
            {
                root.transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
            }
        }
    }

    static bool TryFindGroundBelow(GameObject npcRoot, out float groundY, out string groundName)
    {
        groundY = npcRoot.transform.position.y;
        groundName = "";

        Vector3 origin = new Vector3(npcRoot.transform.position.x, npcRoot.transform.position.y + 2.5f, npcRoot.transform.position.z);
        RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, 10f, ~0, QueryTriggerInteraction.Ignore);
        if (hits == null || hits.Length == 0) return false;

        Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        for (int i = 0; i < hits.Length; i++)
        {
            Collider c = hits[i].collider;
            if (c == null) continue;
            Transform ct = c.transform;
            if (ct == npcRoot.transform || ct.IsChildOf(npcRoot.transform) || npcRoot.transform.IsChildOf(ct))
                continue;
            if (c.gameObject.name.Equals("Sea", StringComparison.OrdinalIgnoreCase))
                continue;
            if (c.GetComponentInParent<CharacterMovement>() != null)
                continue;

            groundY = hits[i].point.y;
            groundName = c.gameObject.name;
            return true;
        }

        return false;
    }

    static float MeasureReferenceAzrailHeight()
    {
        GameObject azrail = GameObject.Find("AzrailVisual");
        if (azrail != null)
        {
            MeasureBakedAndBounds(azrail, out _, out _, out float h);
            if (h > 0.8f && h < 3.5f) return h;
        }
        return 1.80f;
    }

    static float MeasurePrefabBakedHeight(GameObject prefab)
    {
        GameObject temp = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        if (temp == null) temp = UnityEngine.Object.Instantiate(prefab);
        temp.transform.position = Vector3.zero;
        temp.transform.rotation = Quaternion.identity;
        temp.transform.localScale = Vector3.one;

        MeasureBakedAndBounds(temp, out _, out _, out float h);
        UnityEngine.Object.DestroyImmediate(temp);
        return h > 0.1f ? h : 1.45f;
    }

    static void MeasureBakedAndBounds(GameObject root, out float boundsMinY, out float vertexMinY, out float height)
    {
        boundsMinY = float.MaxValue;
        float boundsMaxY = float.MinValue;
        vertexMinY = float.MaxValue;
        float vertexMaxY = float.MinValue;

        Renderer[] rends = root.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < rends.Length; i++)
        {
            Renderer r = rends[i];
            if (r == null || !r.enabled) continue;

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

        if (boundsMinY == float.MaxValue) boundsMinY = root.transform.position.y;
        if (vertexMinY == float.MaxValue) vertexMinY = boundsMinY;
        if (vertexMaxY == float.MinValue) vertexMaxY = boundsMaxY == float.MinValue ? root.transform.position.y + 1.6f : boundsMaxY;

        height = Mathf.Max(0.5f, vertexMaxY - vertexMinY);
    }

    static AnimationClip LoadFirstAnimationClip(string fbxPath)
    {
        if (!File.Exists(fbxPath)) return null;
        UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(fbxPath);
        for (int i = 0; i < assets.Length; i++)
        {
            AnimationClip clip = assets[i] as AnimationClip;
            if (clip != null && !clip.name.StartsWith("__preview__", StringComparison.OrdinalIgnoreCase))
                return clip;
        }
        return null;
    }

    static Avatar LoadValidHumanoidAvatar(string fbxPath)
    {
        if (!File.Exists(fbxPath)) return null;
        UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(fbxPath);
        for (int i = 0; i < assets.Length; i++)
        {
            Avatar av = assets[i] as Avatar;
            if (av != null && av.isValid && av.isHuman)
                return av;
        }
        return null;
    }

    static void EnsureFolder(string assetFolderPath)
    {
        if (string.IsNullOrEmpty(assetFolderPath) || AssetDatabase.IsValidFolder(assetFolderPath))
            return;

        string parent = Path.GetDirectoryName(assetFolderPath)?.Replace('\\', '/');
        string folderName = Path.GetFileName(assetFolderPath);
        if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
            EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, folderName);
    }
}
