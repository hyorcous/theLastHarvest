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

public static class BlackCatSetupTool
{
    private const string IslandScenePath = "Assets/Scenes/IslandScene.unity";
    private const string CatAnimatedFbxPath = "Assets/Animations/cat/Cat_Animated.fbx";
    private const string CatAnimatedPrefabPath = "Assets/Art/Prefabs/Animals/Cat_Animated.prefab";
    private const string CatMainMaterialPath = "Assets/Art/Materials/cat.mat";
    private const string CatTongueUrpMatPath = "Assets/Art/Materials/Cat_Tongue_URP.mat";
    private const string BlackCatControllerPath = "Assets/Animations/NPCs/BlackCat.controller";

    private const float TargetCatTotalHeight = 0.40f; // Omuz ~0.30-0.35m, kulak ucu ~0.40m

    [MenuItem("Tools/The Last Harvest/Setup Black Cat Visual & Controller (IslandScene)")]
    public static void SetupBlackCatInIslandScene()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogError("[BlackCatSetupTool] Play Mode aktifken çalıştırılamaz.");
            return;
        }

        StringBuilder sb = new StringBuilder();
        sb.AppendLine("========== [BlackCatSetupTool] Kedi Entegrasyon & Doğrulama Raporu ==========");

        // 1. Generic Rig, kendi Avatar'ı ve Loop / Y kilidi ayarları (KESİNLİKLE Generic, Humanoid değil)
        List<string> foundClipNames = ConfigureCatFbxGeneric(CatAnimatedFbxPath, sb);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Avatar catAvatar = LoadGenericAvatar(CatAnimatedFbxPath);
        if (catAvatar == null)
        {
            Debug.LogError($"[BlackCatSetupTool] Generic Avatar bulunamadı: {CatAnimatedFbxPath}");
            return;
        }
        sb.AppendLine($"• Generic Avatar: '{catAvatar.name}' (valid={catAvatar.isValid}, isHuman={catAvatar.isHuman})");

        // 2. URP Materyal kontrolü (ana kürk materyali + gömülü Tongue materyali)
        Material catMat = VerifyOrUpgradeMaterialToURP(CatMainMaterialPath, sb);
        Material tongueUrpMat = EnsureEmbeddedUrpMaterialsOnPrefab(CatAnimatedPrefabPath, catMat, sb);

        // 3. Assets/Animations/NPCs/BlackCat.controller oluştur / güncelle
        AnimatorController catController = CreateOrUpdateBlackCatController(CatAnimatedFbxPath, foundClipNames, sb);

        // 4. Cat_Animated.prefab kaynak ayarlarını güncelle (applyRootMotion=False, AlwaysAnimate, Controller, Avatar, URP mats)
        UpdateCatSourcePrefab(CatAnimatedPrefabPath, catController, catAvatar, catMat, tongueUrpMat, sb);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        // 5. IslandScene aç ve mevcut kedi objesini entegre et
        if (!File.Exists(IslandScenePath))
        {
            Debug.LogError($"[BlackCatSetupTool] Sahne bulunamadı: {IslandScenePath}");
            return;
        }

        string originalScenePath = SceneManager.GetActiveScene().path;
        Scene scene = EditorSceneManager.OpenScene(IslandScenePath, OpenSceneMode.Single);

        GameObject catRoot = FindOrCreateCatRoot(scene, sb);
        IntegrateCatVisualOnRoot(catRoot, catController, catAvatar, catMat, tongueUrpMat, sb);
        ConfigureCatNavMeshAndCollider(catRoot, sb);
        VerifyCatScriptsAndAudio(catRoot, sb);

        EditorUtility.SetDirty(catRoot);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);

        if (!string.IsNullOrEmpty(originalScenePath) &&
            !string.Equals(originalScenePath, IslandScenePath, StringComparison.OrdinalIgnoreCase) &&
            File.Exists(originalScenePath))
        {
            EditorSceneManager.OpenScene(originalScenePath, OpenSceneMode.Single);
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        sb.AppendLine("• IslandScene kaydedildi.");
        sb.AppendLine("============================================================================");
        Debug.Log(sb.ToString());
    }

    static List<string> ConfigureCatFbxGeneric(string fbxPath, StringBuilder sb)
    {
        List<string> clipNames = new List<string>();
        if (!File.Exists(fbxPath))
        {
            sb.AppendLine($"• HATA: FBX bulunamadı: {fbxPath}");
            return clipNames;
        }

        ModelImporter imp = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
        if (imp == null) return clipNames;

        bool changed = false;

        // Kedi için KESİNLİKLE Generic rig
        if (imp.animationType != ModelImporterAnimationType.Generic)
        {
            imp.animationType = ModelImporterAnimationType.Generic;
            changed = true;
        }
        if (imp.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel)
        {
            imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            changed = true;
        }

        ModelImporterClipAnimation[] clips = imp.clipAnimations;
        if (clips == null || clips.Length == 0) clips = imp.defaultClipAnimations;

        if (clips != null && clips.Length > 0)
        {
            bool clipsChanged = false;
            for (int i = 0; i < clips.Length; i++)
            {
                string cname = clips[i].name;
                clipNames.Add(cname);

                bool shouldLoop = IsLoopingCatClip(cname);
                if (clips[i].loopTime != shouldLoop ||
                    !clips[i].lockRootHeightY ||
                    !clips[i].keepOriginalPositionY)
                {
                    clips[i].loopTime = shouldLoop;
                    clips[i].lockRootHeightY = true;
                    clips[i].keepOriginalPositionY = true;
                    clipsChanged = true;
                }
            }

            if (clipsChanged)
            {
                imp.clipAnimations = clips;
                changed = true;
            }
        }

        if (changed)
        {
            imp.SaveAndReimport();
            sb.AppendLine($"• FBX Generic + CreateFromThisModel + Clip Loop/LockY güncellendi: {fbxPath}");
        }
        else
        {
            sb.AppendLine($"• FBX zaten Generic + CreateFromThisModel + Loop/LockY uyumlu: {fbxPath}");
        }

        sb.AppendLine($"• Bulunan Animasyon Klipleri ({clipNames.Count}): {(clipNames.Count > 0 ? string.Join(", ", clipNames) : "Yok")}");
        return clipNames;
    }

    static bool IsLoopingCatClip(string clipName)
    {
        if (string.IsNullOrEmpty(clipName)) return true;
        string lower = clipName.ToLowerInvariant();
        if (lower.Contains("idle") || lower.Contains("walk") || lower.Contains("run") ||
            lower.Contains("sit") || lower.Contains("sleep") || lower.Contains("headtilt") ||
            lower.Contains("pawlick") || lower.Contains("groom"))
            return true;
        return false;
    }

    static Avatar LoadGenericAvatar(string fbxPath)
    {
        UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(fbxPath);
        for (int i = 0; i < assets.Length; i++)
        {
            Avatar av = assets[i] as Avatar;
            if (av != null && av.isValid && !av.isHuman)
                return av;
        }
        return null;
    }

    static Material VerifyOrUpgradeMaterialToURP(string matPath, StringBuilder sb)
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat == null)
        {
            sb.AppendLine($"• UYARI: Materyal bulunamadı: {matPath}");
            return null;
        }

        string shName = mat.shader != null ? mat.shader.name : "NULL";
        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");

        bool needsUpgrade = urpLit != null &&
            (string.IsNullOrEmpty(shName) ||
             shName == "Standard" ||
             shName.StartsWith("Legacy Shaders/", StringComparison.OrdinalIgnoreCase) ||
             shName.Contains("InternalErrorShader"));

        if (needsUpgrade)
        {
            CopyMaterialToUrpLit(mat, mat, urpLit);
            EditorUtility.SetDirty(mat);
            sb.AppendLine($"• Materyal URP Lit'e çevrildi: {matPath} ('{shName}' -> 'Universal Render Pipeline/Lit')");
        }
        else
        {
            sb.AppendLine($"• Ana kedi materyali zaten URP uyumlu: {matPath} (Shader='{shName}')");
        }

        return mat;
    }

    static Material EnsureEmbeddedUrpMaterialsOnPrefab(string prefabPath, Material fallbackCatMat, StringBuilder sb)
    {
        if (!File.Exists(prefabPath)) return null;

        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
        if (urpLit == null) return null;

        GameObject prefabAsset = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        if (prefabAsset == null) return null;

        Material createdOrExistingTongue = AssetDatabase.LoadAssetAtPath<Material>(CatTongueUrpMatPath);
        Renderer[] rends = prefabAsset.GetComponentsInChildren<Renderer>(true);

        for (int i = 0; i < rends.Length; i++)
        {
            Renderer r = rends[i];
            if (r == null) continue;

            Material[] mats = r.sharedMaterials;
            for (int m = 0; m < mats.Length; m++)
            {
                Material srcMat = mats[m];
                if (srcMat == null) continue;

                string shName = srcMat.shader != null ? srcMat.shader.name : "NULL";
                bool isNonUrp = string.IsNullOrEmpty(shName) ||
                                shName == "Standard" ||
                                shName.StartsWith("Legacy Shaders/", StringComparison.OrdinalIgnoreCase) ||
                                shName.Contains("InternalErrorShader");

                if (isNonUrp)
                {
                    if (AssetDatabase.IsSubAsset(srcMat))
                    {
                        if (createdOrExistingTongue == null)
                        {
                            createdOrExistingTongue = new Material(urpLit);
                            CopyMaterialToUrpLit(srcMat, createdOrExistingTongue, urpLit);
                            AssetDatabase.CreateAsset(createdOrExistingTongue, CatTongueUrpMatPath);
                            sb.AppendLine($"• Gömülü non-URP materyal ('{srcMat.name}', Shader='{shName}') için URP materyal üretildi: {CatTongueUrpMatPath}");
                        }
                    }
                    else
                    {
                        CopyMaterialToUrpLit(srcMat, srcMat, urpLit);
                        EditorUtility.SetDirty(srcMat);
                        sb.AppendLine($"• Ek materyal URP Lit'e çevrildi: {AssetDatabase.GetAssetPath(srcMat)}");
                    }
                }
                else
                {
                    sb.AppendLine($"• Renderer '{r.name}' materyali '{srcMat.name}' URP uyumlu (Shader='{shName}').");
                }
            }
        }

        return createdOrExistingTongue;
    }

    static void CopyMaterialToUrpLit(Material src, Material dst, Shader urpLit)
    {
        Texture mainTex = src.HasProperty("_BaseMap") ? src.GetTexture("_BaseMap") : null;
        if (mainTex == null && src.HasProperty("_MainTex")) mainTex = src.GetTexture("_MainTex");

        Color col = src.HasProperty("_BaseColor") ? src.GetColor("_BaseColor")
                  : (src.HasProperty("_Color") ? src.GetColor("_Color") : Color.white);
        Texture bump = src.HasProperty("_BumpMap") ? src.GetTexture("_BumpMap") : null;
        Texture metal = src.HasProperty("_MetallicGlossMap") ? src.GetTexture("_MetallicGlossMap") : null;
        float smooth = src.HasProperty("_Smoothness") ? src.GetFloat("_Smoothness")
                     : (src.HasProperty("_Glossiness") ? src.GetFloat("_Glossiness") : 0.25f);
        float metallic = src.HasProperty("_Metallic") ? src.GetFloat("_Metallic") : 0f;

        dst.shader = urpLit;
        if (mainTex != null && dst.HasProperty("_BaseMap")) dst.SetTexture("_BaseMap", mainTex);
        if (dst.HasProperty("_BaseColor")) dst.SetColor("_BaseColor", col);
        if (bump != null && dst.HasProperty("_BumpMap")) dst.SetTexture("_BumpMap", bump);
        if (metal != null && dst.HasProperty("_MetallicGlossMap")) dst.SetTexture("_MetallicGlossMap", metal);
        if (dst.HasProperty("_Smoothness")) dst.SetFloat("_Smoothness", smooth);
        if (dst.HasProperty("_Metallic")) dst.SetFloat("_Metallic", metallic);
        dst.enableInstancing = true;
    }

    static AnimatorController CreateOrUpdateBlackCatController(string fbxPath, List<string> clipNames, StringBuilder sb)
    {
        string dir = Path.GetDirectoryName(BlackCatControllerPath);
        if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            Directory.CreateDirectory(dir);

        // FBX içindeki gerçek klipleri yükle (uydurma klip KESİNLİKLE oluşturulmaz)
        Dictionary<string, AnimationClip> realClips = new Dictionary<string, AnimationClip>(StringComparer.OrdinalIgnoreCase);
        UnityEngine.Object[] all = AssetDatabase.LoadAllAssetsAtPath(fbxPath);
        for (int i = 0; i < all.Length; i++)
        {
            AnimationClip c = all[i] as AnimationClip;
            if (c != null && !c.name.StartsWith("__preview__", StringComparison.OrdinalIgnoreCase))
            {
                realClips[c.name] = c;
            }
        }

        AnimationClip idleClip = FindClipByKeywords(realClips, "idle");
        AnimationClip walkClip = FindClipByKeywords(realClips, "walk", "trot");
        AnimationClip runClip = FindClipByKeywords(realClips, "run", "gallop");
        AnimationClip sitClip = FindClipByKeywords(realClips, "sit");
        AnimationClip headTiltClip = FindClipByKeywords(realClips, "headtilt", "tilt");
        AnimationClip pawLickClip = FindClipByKeywords(realClips, "pawlick", "lick", "groom");

        if (File.Exists(BlackCatControllerPath))
        {
            AssetDatabase.DeleteAsset(BlackCatControllerPath);
        }

        AnimatorController ctrl = AnimatorController.CreateAnimatorControllerAtPath(BlackCatControllerPath);
        ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
        ctrl.AddParameter("IsWalking", AnimatorControllerParameterType.Bool);
        ctrl.AddParameter("IsSitting", AnimatorControllerParameterType.Bool);

        AnimatorStateMachine sm = ctrl.layers[0].stateMachine;

        AnimatorState idleState = sm.AddState("Idle", new Vector3(260, 80, 0));
        idleState.motion = idleClip;
        sm.defaultState = idleState;

        // Walk klibi varsa bağla; yoksa uydurma klip koyma, sadece parametreler hazır kalsın
        if (walkClip != null)
        {
            AnimatorState walkState = sm.AddState("Walk", new Vector3(540, 80, 0));
            walkState.motion = walkClip;

            var toWalk = idleState.AddTransition(walkState);
            toWalk.hasExitTime = false;
            toWalk.duration = 0.18f;
            toWalk.AddCondition(AnimatorConditionMode.If, 0f, "IsWalking");

            var toIdle = walkState.AddTransition(idleState);
            toIdle.hasExitTime = false;
            toIdle.duration = 0.18f;
            toIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsWalking");
        }

        // Gerçek Sit veya etkileşim HeadTilt klibini IsSitting parametresine bağla
        AnimationClip interactClip = sitClip != null ? sitClip : headTiltClip;
        if (interactClip != null)
        {
            string interactStateName = sitClip != null ? "Sit" : "HeadTilt";
            AnimatorState interactState = sm.AddState(interactStateName, new Vector3(260, 220, 0));
            interactState.motion = interactClip;

            var toInteract = idleState.AddTransition(interactState);
            toInteract.hasExitTime = false;
            toInteract.duration = 0.22f;
            toInteract.AddCondition(AnimatorConditionMode.If, 0f, "IsSitting");

            var backToIdle = interactState.AddTransition(idleState);
            backToIdle.hasExitTime = false;
            backToIdle.duration = 0.22f;
            backToIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsSitting");
        }

        // HeadTilt ayrı bir klip olarak kalırsa (Sit de varsa) veya PawLick varsa state olarak ekle
        if (sitClip != null && headTiltClip != null)
        {
            AnimatorState htState = sm.AddState("HeadTilt", new Vector3(540, 220, 0));
            htState.motion = headTiltClip;
        }
        if (pawLickClip != null)
        {
            AnimatorState plState = sm.AddState("PawLick", new Vector3(540, 320, 0));
            plState.motion = pawLickClip;
        }

        EditorUtility.SetDirty(ctrl);
        AssetDatabase.SaveAssets();

        List<string> missingClips = new List<string>();
        if (walkClip == null) missingClips.Add("Walk");
        if (runClip == null) missingClips.Add("Run");
        if (sitClip == null) missingClips.Add("Sit (IsSitting -> gerçek HeadTilt klibine bağlandı)");
        if (FindClipByKeywords(realClips, "sleep") == null) missingClips.Add("Sleep");

        sb.AppendLine($"• AnimatorController oluşturuldu: {BlackCatControllerPath}");
        sb.AppendLine($"  Parametreler: Speed (Float), IsWalking (Bool), IsSitting (Bool)");
        sb.AppendLine($"  Atanan Gerçek Klipler: Idle={idleClip?.name ?? "YOK"}, HeadTilt={headTiltClip?.name ?? "YOK"}, PawLick={pawLickClip?.name ?? "YOK"}, Walk={walkClip?.name ?? "YOK"}");
        sb.AppendLine($"  Asset İçinde Eksik Klipler (uydurma klip atanmadı): {string.Join(", ", missingClips)}");
        return ctrl;
    }

    static AnimationClip FindClipByKeywords(Dictionary<string, AnimationClip> clips, params string[] keywords)
    {
        foreach (var kv in clips)
        {
            string lower = kv.Key.ToLowerInvariant();
            for (int i = 0; i < keywords.Length; i++)
            {
                if (lower.Contains(keywords[i]))
                    return kv.Value;
            }
        }
        return null;
    }

    static void UpdateCatSourcePrefab(
        string prefabPath,
        AnimatorController controller,
        Avatar avatar,
        Material catMat,
        Material tongueUrpMat,
        StringBuilder sb)
    {
        if (!File.Exists(prefabPath)) return;

        GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
        try
        {
            Animator anim = root.GetComponent<Animator>();
            if (anim == null) anim = root.AddComponent<Animator>();
            anim.runtimeAnimatorController = controller;
            anim.avatar = avatar;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            ApplyUrpMaterialsToVisual(root, catMat, tongueUrpMat);
            RemoveExtraPhysicsFromVisual(root);

            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            sb.AppendLine($"• {prefabPath} güncellendi (Controller=BlackCat, Generic Avatar, applyRootMotion=False, AlwaysAnimate).");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    static GameObject FindOrCreateCatRoot(Scene scene, StringBuilder sb)
    {
        BlackCatAI existingAI = UnityEngine.Object.FindFirstObjectByType<BlackCatAI>(FindObjectsInactive.Include);
        if (existingAI != null)
        {
            sb.AppendLine($"• Mevcut kedi kök objesi bulundu (BlackCatAI): '{existingAI.gameObject.name}' pos={existingAI.transform.position}");
            return existingAI.gameObject;
        }

        CatAudioController existingAudio = UnityEngine.Object.FindFirstObjectByType<CatAudioController>(FindObjectsInactive.Include);
        if (existingAudio != null)
        {
            sb.AppendLine($"• Mevcut kedi kök objesi bulundu (CatAudioController): '{existingAudio.gameObject.name}' pos={existingAudio.transform.position}");
            return existingAudio.gameObject;
        }

        GameObject byName = GameObject.Find("Cat") ?? GameObject.Find("BlackCat") ?? GameObject.Find("Kedi") ?? GameObject.Find("kedi");
        if (byName != null)
        {
            sb.AppendLine($"• Mevcut kedi kök objesi bulundu (isim): '{byName.name}' pos={byName.transform.position}");
            return byName;
        }

        // Sahnede hiç yoksa oyuncu yakınında yürünebilir NavMesh noktası bul ve oluştur
        Vector3 spawnPos = Vector3.zero;
        GameObject player = GameObject.FindWithTag("Player") ?? GameObject.Find("Mobile_FreeSample_male_1");
        if (player != null) spawnPos = player.transform.position + player.transform.forward * 2.5f;

        if (NavMesh.SamplePosition(spawnPos, out NavMeshHit hit, 10f, NavMesh.AllAreas))
            spawnPos = hit.position;

        GameObject newCat = new GameObject("BlackCat");
        newCat.transform.position = spawnPos;
        newCat.AddComponent<NavMeshAgent>();
        newCat.AddComponent<InspectableObject>();
        newCat.AddComponent<BlackCatAI>();
        newCat.AddComponent<CatAudioController>();
        sb.AppendLine($"• Sahnede mevcut kedi bulunamadı; NavMesh üzerinde yeni 'BlackCat' kökü oluşturuldu: pos={spawnPos}");
        return newCat;
    }

    static void IntegrateCatVisualOnRoot(
        GameObject catRoot,
        AnimatorController controller,
        Avatar avatar,
        Material catMat,
        Material tongueUrpMat,
        StringBuilder sb)
    {
        // Kök üzerinde doğrudan eski placeholder MeshRenderer varsa silmeden kapat (kök scriptleri/Collider'ı koru)
        MeshRenderer rootMr = catRoot.GetComponent<MeshRenderer>();
        if (rootMr != null && rootMr.enabled)
        {
            rootMr.enabled = false;
            EditorUtility.SetDirty(rootMr);
            sb.AppendLine("  Kök üzerindeki eski placeholder MeshRenderer kapatıldı.");
        }

        // Kök üzerinde eski Animator varsa devre dışı bırak (GetComponentInChildren çakışmasını önle)
        Animator rootAnim = catRoot.GetComponent<Animator>();
        if (rootAnim != null && rootAnim.enabled)
        {
            rootAnim.enabled = false;
            EditorUtility.SetDirty(rootAnim);
            sb.AppendLine("  Kök üzerindeki eski Animator devre dışı bırakıldı.");
        }

        // Mevcut alt görsel objeleri silmeden _OldCatVisualBackup altına taşı veya kapat
        Transform backupContainer = catRoot.transform.Find("_OldCatVisualBackup");
        List<Transform> childrenToBackup = new List<Transform>();
        Transform existingNewVisual = null;

        for (int i = 0; i < catRoot.transform.childCount; i++)
        {
            Transform ch = catRoot.transform.GetChild(i);
            if (ch.name == "_OldCatVisualBackup") continue;

            if (ch.name == "CatVisual")
            {
                Animator ca = ch.GetComponent<Animator>();
                if (ca != null && ca.avatar == avatar)
                {
                    existingNewVisual = ch;
                    continue;
                }
            }

            // Eski görsel child'ları (Renderers/Animators içeren) yedekle
            if (ch.GetComponentInChildren<Renderer>(true) != null || ch.GetComponentInChildren<Animator>(true) != null)
            {
                childrenToBackup.Add(ch);
            }
        }

        if (childrenToBackup.Count > 0)
        {
            if (backupContainer == null)
            {
                GameObject backupGo = new GameObject("_OldCatVisualBackup");
                backupGo.transform.SetParent(catRoot.transform, false);
                backupContainer = backupGo.transform;
            }

            for (int i = 0; i < childrenToBackup.Count; i++)
            {
                Transform oldChild = childrenToBackup[i];
                sb.AppendLine($"  Eski görsel yedeklendi -> _OldCatVisualBackup/{oldChild.name} (eski scale={oldChild.localScale}, rot={oldChild.localEulerAngles}, pos={oldChild.localPosition})");
                oldChild.SetParent(backupContainer, true);
                DisableComponentsOnBackup(oldChild.gameObject);
                oldChild.gameObject.SetActive(false);
            }

            DisableComponentsOnBackup(backupContainer.gameObject);
            backupContainer.gameObject.SetActive(false);
        }
        else if (backupContainer != null)
        {
            DisableComponentsOnBackup(backupContainer.gameObject);
            backupContainer.gameObject.SetActive(false);
        }

        // Yeni görseli oluştur veya mevcut CatVisual'ı güncelle
        GameObject catVisual;
        if (existingNewVisual != null)
        {
            catVisual = existingNewVisual.gameObject;
            catVisual.SetActive(true);
        }
        else
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CatAnimatedPrefabPath);
            if (prefab == null) prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CatAnimatedFbxPath);

            catVisual = (GameObject)PrefabUtility.InstantiatePrefab(prefab, catRoot.transform);
            if (catVisual == null) catVisual = UnityEngine.Object.Instantiate(prefab, catRoot.transform);
            catVisual.name = "CatVisual";
        }

        // Önce sıfırla ve ham boy + yön ölç
        catVisual.transform.localPosition = Vector3.zero;
        catVisual.transform.localRotation = Quaternion.identity;
        catVisual.transform.localScale = Vector3.one;

        // 1) İleri yön (Head/Paw/Tongue - Tail_Base) kontrolü -> +Z (transform.forward) ile hizala
        float yawFix = DetectForwardYawFix(catRoot.transform, catVisual.transform, sb);
        catVisual.transform.localRotation = Quaternion.Euler(0f, yawFix, 0f);

        // 2) Kök ölçeği (olası eski placeholder non-uniform scale) kompanzasyonu ile doğal kedi oranı (~0.40m)
        Vector3 rootLossy = catRoot.transform.lossyScale;
        float sx = Mathf.Max(0.001f, Mathf.Abs(rootLossy.x));
        float sy = Mathf.Max(0.001f, Mathf.Abs(rootLossy.y));
        float sz = Mathf.Max(0.001f, Mathf.Abs(rootLossy.z));
        bool swappedXZ = Mathf.Abs(Mathf.Abs(yawFix) - 90f) < 1f;
        float divX = swappedXZ ? sz : sx;
        float divZ = swappedXZ ? sx : sz;

        catVisual.transform.localScale = new Vector3(1f / divX, 1f / sy, 1f / divZ);
        MeasureExactWorldY(catVisual, out float rawMinY, out float rawMaxY, out _);
        float rawHeight = Mathf.Max(0.05f, rawMaxY - rawMinY);
        float uniformWorldScale = Mathf.Clamp(TargetCatTotalHeight / rawHeight, 0.05f, 3.0f);
        catVisual.transform.localScale = new Vector3(uniformWorldScale / divX, uniformWorldScale / sy, uniformWorldScale / divZ);
        float rootScaleY = sy;

        // 3) URP Materyaller & Fazla Collider/Rigidbody temizliği
        ApplyUrpMaterialsToVisual(catVisual, catMat, tongueUrpMat);
        RemoveExtraPhysicsFromVisual(catVisual);

        // 4) Animator: BlackCat.controller, Generic Avatar, applyRootMotion=False, AlwaysAnimate
        Animator anim = catVisual.GetComponent<Animator>();
        if (anim == null) anim = catVisual.AddComponent<Animator>();
        anim.enabled = true;
        anim.runtimeAnimatorController = controller;
        anim.avatar = avatar;
        anim.applyRootMotion = false;
        anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        // 5) Zemin & NavMesh yüksekliğini ölç ve patileri tam yere oturt
        float groundY = MeasureGroundY(catRoot, out float navY, out bool hasNav, out bool hasRay);

        // Kök pozisyonunu NavMesh / zemin üzerine al
        Vector3 rootPos = catRoot.transform.position;
        float targetGroundY = hasRay ? groundY : (hasNav ? navY : rootPos.y);
        if (hasNav && Mathf.Abs(navY - targetGroundY) < 0.35f)
            targetGroundY = navY; // NavMesh ile zemin yakınsa NavMesh üstüne oturt

        rootPos.y = targetGroundY;
        catRoot.transform.position = rootPos;

        MeasureExactWorldY(catVisual, out float scaledMinY, out float scaledMaxY, out float boundsMinY);
        float footDelta = targetGroundY - scaledMinY;
        if (Mathf.Abs(footDelta) > 0.001f && Mathf.Abs(footDelta) < 2.5f)
        {
            Vector3 lp = catVisual.transform.localPosition;
            lp.y += footDelta / rootScaleY;
            catVisual.transform.localPosition = lp;
        }

        // Son doğrulama ölçümü
        MeasureExactWorldY(catVisual, out float finalMinY, out float finalMaxY, out float finalBoundsMinY);
        float finalHeight = finalMaxY - finalMinY;

        sb.AppendLine($"• Yeni Görsel: 'CatVisual' (yawFix={yawFix:0}° | localScale={catVisual.transform.localScale} | localPosY={catVisual.transform.localPosition.y:0.000})");
        sb.AppendLine($"• Boy & Pati Hizası: toplamBoy={finalHeight:0.00}m | bakedPatiMinY={finalMinY:0.000} | bounds.min.y={finalBoundsMinY:0.000} | groundY={groundY:0.000} (ray={hasRay}) | navY={navY:0.000} (nav={hasNav}) | fark={(finalMinY - targetGroundY):+0.000;-0.000;0.000}m");
        sb.AppendLine($"• Animator: ctrl='{anim.runtimeAnimatorController?.name}', avatar='{anim.avatar?.name}', applyRootMotion={anim.applyRootMotion}, culling={anim.cullingMode}");
    }

    static float DetectForwardYawFix(Transform catRoot, Transform catVisual, StringBuilder sb)
    {
        Transform head = FindDeepChild(catVisual, "Head") ?? FindDeepChild(catVisual, "Tongue") ?? FindDeepChild(catVisual, "Paw");
        Transform tail = FindDeepChild(catVisual, "Tail_Base") ?? FindDeepChild(catVisual, "Tail_Mid");

        if (head == null || tail == null)
        {
            sb.AppendLine("  Yön ölçümü: Head/Tail kemiği bulunamadı, varsayılan yawFix=0° kullanıldı.");
            return 0f;
        }

        Vector3 localFront = catRoot.InverseTransformPoint(head.position) - catRoot.InverseTransformPoint(tail.position);
        localFront.y = 0f;
        if (localFront.sqrMagnitude < 0.00001f)
            return 0f;

        localFront.Normalize();
        // +Z (0,0,1) ile aradaki imzalı açıyı hesapla ve 90 dereceye yuvarla
        float signedAngle = Vector3.SignedAngle(localFront, Vector3.forward, Vector3.up);
        float snappedYaw = Mathf.Round(signedAngle / 90f) * 90f;
        sb.AppendLine($"  Yön doğrulaması: Head-Tail yerel vektörü=({localFront.x:0.00}, {localFront.z:0.00}) -> +Z hizalaması için yawFix={snappedYaw:0}°");
        return snappedYaw;
    }

    static Transform FindDeepChild(Transform parent, string targetName)
    {
        if (parent == null) return null;
        if (string.Equals(parent.name, targetName, StringComparison.OrdinalIgnoreCase))
            return parent;
        for (int i = 0; i < parent.childCount; i++)
        {
            Transform res = FindDeepChild(parent.GetChild(i), targetName);
            if (res != null) return res;
        }
        return null;
    }

    static float MeasureGroundY(GameObject catRoot, out float navY, out bool hasNav, out bool hasRay)
    {
        Vector3 pos = catRoot.transform.position;
        navY = pos.y;
        hasNav = false;
        hasRay = false;

        int waterLayer = LayerMask.NameToLayer("Water");
        int mask = waterLayer >= 0 ? ~(1 << waterLayer) : ~0;

        RaycastHit[] hits = Physics.RaycastAll(pos + Vector3.up * 3f, Vector3.down, 10f, mask, QueryTriggerInteraction.Ignore);
        float bestY = float.MinValue;
        for (int i = 0; i < hits.Length; i++)
        {
            if (hits[i].collider == null) continue;
            if (hits[i].collider.transform.IsChildOf(catRoot.transform)) continue;
            if (hits[i].point.y > bestY)
            {
                bestY = hits[i].point.y;
                hasRay = true;
            }
        }

        int walkableMask = 1; // Built-in Walkable area
        int waterArea = NavMesh.GetAreaFromName("Water");
        int areaMask = waterArea >= 0 ? (NavMesh.AllAreas & ~(1 << waterArea)) : walkableMask;
        if (NavMesh.SamplePosition(pos, out NavMeshHit navHit, 5f, areaMask))
        {
            navY = navHit.position.y;
            hasNav = true;
        }

        return hasRay ? bestY : navY;
    }

    static void ConfigureCatNavMeshAndCollider(GameObject catRoot, StringBuilder sb)
    {
        NavMeshAgent agent = catRoot.GetComponent<NavMeshAgent>();
        if (agent != null)
        {
            agent.radius = 0.24f;
            agent.height = 0.50f;
            agent.baseOffset = 0f;
            agent.speed = 1.6f;

            int waterArea = NavMesh.GetAreaFromName("Water");
            if (waterArea >= 0)
            {
                agent.areaMask &= ~(1 << waterArea);
            }
            if (agent.areaMask == 0) agent.areaMask = 1;

            EditorUtility.SetDirty(agent);
            sb.AppendLine($"• NavMeshAgent: radius={agent.radius:0.00}, height={agent.height:0.00}, baseOffset={agent.baseOffset:0.00}, speed={agent.speed:0.00}, areaMask={agent.areaMask}");
        }
        else
        {
            sb.AppendLine("• UYARI: NavMeshAgent bileşeni yok.");
        }

        // Kök etkileşim Collider'ı: kediyi ve biraz üstünü sarsın (ayaktaki oyuncudan rahat [E])
        CapsuleCollider cap = catRoot.GetComponent<CapsuleCollider>();
        BoxCollider box = catRoot.GetComponent<BoxCollider>();
        if (cap == null && box == null)
        {
            cap = catRoot.AddComponent<CapsuleCollider>();
        }

        Vector3 rootLossy = catRoot.transform.lossyScale;
        float rScaleXZ = Mathf.Max(0.001f, Mathf.Max(Mathf.Abs(rootLossy.x), Mathf.Abs(rootLossy.z)));
        float rScaleY = Mathf.Max(0.001f, Mathf.Abs(rootLossy.y));

        if (cap != null)
        {
            cap.radius = 0.35f / rScaleXZ;
            cap.height = 0.85f / rScaleY;
            cap.center = new Vector3(0f, 0.425f / rScaleY, 0f);
            EditorUtility.SetDirty(cap);
            sb.AppendLine($"• Etkileşim Collider (Capsule): r={cap.radius:0.00}, h={cap.height:0.00}, center={cap.center} (worldHeight≈0.85m)");
        }
        else if (box != null)
        {
            box.size = new Vector3(0.60f / rScaleXZ, 0.85f / rScaleY, 0.80f / rScaleXZ);
            box.center = new Vector3(0f, 0.425f / rScaleY, 0f);
            EditorUtility.SetDirty(box);
            sb.AppendLine($"• Etkileşim Collider (Box): size={box.size}, center={box.center} (worldHeight≈0.85m)");
        }
    }

    static void VerifyCatScriptsAndAudio(GameObject catRoot, StringBuilder sb)
    {
        BlackCatAI ai = catRoot.GetComponent<BlackCatAI>();
        CatAudioController audioCtrl = catRoot.GetComponent<CatAudioController>();
        InspectableObject inspectable = catRoot.GetComponent<InspectableObject>();
        NPCDialogue npcDlg = catRoot.GetComponent<NPCDialogue>();
        WorldProgressionProps prog = catRoot.GetComponent<WorldProgressionProps>();
        AudioSource[] sources = catRoot.GetComponents<AudioSource>();

        if (ai != null)
        {
            ai.walkSpeed = 1.6f;
            EditorUtility.SetDirty(ai);
        }

        sb.AppendLine($"• Script & Ses Doğrulaması:");
        sb.AppendLine($"  Tag='{catRoot.tag}', Layer={LayerMask.LayerToName(catRoot.layer)}({catRoot.layer})");
        sb.AppendLine($"  BlackCatAI={(ai != null ? $"OK (walkSpeed={ai.walkSpeed}, params={ai.speedParam}/{ai.isWalkingParam}/{ai.isSittingParam})" : "YOK")}");
        sb.AppendLine($"  InspectableObject={(inspectable != null ? $"OK ('{inspectable.objectName}', verb='{inspectable.actionVerb}', dist={inspectable.interactDistance})" : "YOK")}");
        sb.AppendLine($"  CatAudioController={(audioCtrl != null ? $"OK (meowClips={audioCtrl.meowClips?.Length ?? 0}, purrClip={audioCtrl.purrClip?.name ?? "YOK"}, meowSrc={(audioCtrl.meowSource != null)}, purrSrc={(audioCtrl.purrSource != null)})" : "YOK")}");
        sb.AppendLine($"  AudioSource Sayısı={sources.Length} | NPCDialogue={(npcDlg != null)} | WorldProgressionProps={(prog != null)}");
    }

    static void ApplyUrpMaterialsToVisual(GameObject visualRoot, Material catMat, Material tongueUrpMat)
    {
        Renderer[] rends = visualRoot.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < rends.Length; i++)
        {
            Renderer r = rends[i];
            if (r == null) continue;

            Material[] mats = r.sharedMaterials;
            bool changed = false;
            for (int m = 0; m < mats.Length; m++)
            {
                if (mats[m] == null)
                {
                    if (catMat != null) { mats[m] = catMat; changed = true; }
                    continue;
                }

                string shName = mats[m].shader != null ? mats[m].shader.name : "";
                bool isBadShader = string.IsNullOrEmpty(shName) ||
                                   shName == "Standard" ||
                                   shName.StartsWith("Legacy Shaders/", StringComparison.OrdinalIgnoreCase) ||
                                   shName.Contains("InternalErrorShader");

                if (isBadShader)
                {
                    if (r.name.IndexOf("Tongue", StringComparison.OrdinalIgnoreCase) >= 0 && tongueUrpMat != null)
                    {
                        mats[m] = tongueUrpMat;
                        changed = true;
                    }
                    else if (catMat != null)
                    {
                        mats[m] = catMat;
                        changed = true;
                    }
                }
            }

            if (changed)
            {
                r.sharedMaterials = mats;
                EditorUtility.SetDirty(r);
            }
        }
    }

    static void DisableComponentsOnBackup(GameObject backupRoot)
    {
        foreach (Animator a in backupRoot.GetComponentsInChildren<Animator>(true))
            if (a != null) a.enabled = false;
        foreach (Collider c in backupRoot.GetComponentsInChildren<Collider>(true))
            if (c != null) c.enabled = false;
        foreach (Rigidbody rb in backupRoot.GetComponentsInChildren<Rigidbody>(true))
            if (rb != null) { rb.useGravity = false; rb.isKinematic = true; }
    }

    static void RemoveExtraPhysicsFromVisual(GameObject visualRoot)
    {
        foreach (Collider c in visualRoot.GetComponentsInChildren<Collider>(true))
            if (c != null) UnityEngine.Object.DestroyImmediate(c);
        foreach (Rigidbody rb in visualRoot.GetComponentsInChildren<Rigidbody>(true))
            if (rb != null) UnityEngine.Object.DestroyImmediate(rb);
    }

    static void MeasureExactWorldY(GameObject root, out float bakedMinY, out float bakedMaxY, out float boundsMinY)
    {
        bakedMinY = float.MaxValue;
        bakedMaxY = float.MinValue;
        boundsMinY = float.MaxValue;

        Renderer[] rends = root.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < rends.Length; i++)
        {
            Renderer r = rends[i];
            if (r == null || !r.enabled) continue;

            if (r.bounds.min.y < boundsMinY) boundsMinY = r.bounds.min.y;

            SkinnedMeshRenderer smr = r as SkinnedMeshRenderer;
            if (smr != null && smr.sharedMesh != null)
            {
                Mesh baked = new Mesh();
                smr.BakeMesh(baked, false);
                Matrix4x4 trsNoScale = Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);
                Vector3[] verts = baked.vertices;
                for (int v = 0; v < verts.Length; v++)
                {
                    float wy = trsNoScale.MultiplyPoint3x4(verts[v]).y;
                    if (wy < bakedMinY) bakedMinY = wy;
                    if (wy > bakedMaxY) bakedMaxY = wy;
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
                        if (wy < bakedMinY) bakedMinY = wy;
                        if (wy > bakedMaxY) bakedMaxY = wy;
                    }
                }
            }
        }

        if (boundsMinY == float.MaxValue) boundsMinY = root.transform.position.y;
        if (bakedMinY == float.MaxValue) bakedMinY = boundsMinY;
        if (bakedMaxY == float.MinValue) bakedMaxY = bakedMinY + 0.4f;
    }
}
