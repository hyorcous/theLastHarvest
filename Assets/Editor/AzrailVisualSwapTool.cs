using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class AzrailVisualSwapTool
{
    private const string PlayerPrefabPath = "Assets/Art/Prefabs/Characters/Mobile_FreeSample_male_1.prefab";
    private const string NewAzrailPrefabPath = "Assets/Art/Prefabs/Characters/azrail_tirpansiz.prefab";
    private const string NewAzrailRawFbxPath = "Assets/Art/Models/azrail_tirpansiz.fbx";
    private const string NewAzrailRiggedFbxPath = "Assets/Animations/Azrail/azrail_tirpansiz/Idle.fbx";
    private const string AzrailControllerPath = "Assets/Animations/Azrail/Azrail.controller";
    private const string AzrailMaterialPath = "Assets/Art/Materials/azrail.mat";

    private static readonly string[] TargetScenes =
    {
        "Assets/Scenes/IslandScene.unity",
        "Assets/Scenes/HouseInteriorScene.unity",
        "Assets/Scenes/PlayerRoomScene.unity",
        "Assets/Scenes/IntroScene.unity"
    };

    [MenuItem("Tools/The Last Harvest/Swap Player Visual to Azrail Tirpansiz (Prefab + Scenes)")]
    public static void SwapPlayerToAzrailTirpansiz()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogError("[AzrailVisualSwapTool] Play Mode aktifken çalıştırılamaz.");
            return;
        }

        string originalScenePath = SceneManager.GetActiveScene().path;
        StringBuilder sb = new StringBuilder();
        sb.AppendLine("========== [AzrailVisualSwapTool] Kurulum & Doğrulama Raporu ==========");

        // 1. Rig (Humanoid), Kendi Avatar'ı (CreateFromThisModel) ve Feet Ayarları
        ConfigureRawFbxSafe(NewAzrailRawFbxPath, sb);
        ConfigureRiggedAzrailFbx(NewAzrailRiggedFbxPath, sb);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Avatar newAvatar = LoadValidHumanoidAvatar(NewAzrailRiggedFbxPath);
        if (newAvatar == null) newAvatar = LoadValidHumanoidAvatar(NewAzrailRawFbxPath);

        RuntimeAnimatorController playerController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(AzrailControllerPath);
        Material azrailMat = VerifyAndUpgradeMaterialToURP(AzrailMaterialPath, sb);

        if (newAvatar == null)
        {
            Debug.LogError($"[AzrailVisualSwapTool] Yeni modelin geçerli Humanoid Avatar'ı oluşturulamadı: {NewAzrailRiggedFbxPath}");
            return;
        }
        if (playerController == null)
        {
            Debug.LogError($"[AzrailVisualSwapTool] Oyuncu AnimatorController bulunamadı: {AzrailControllerPath}");
            return;
        }

        sb.AppendLine($"• Yeni Avatar: '{newAvatar.name}' (valid={newAvatar.isValid}, human={newAvatar.isHuman}) | Controller: '{playerController.name}'");

        // 2. azrail_tirpansiz.prefab içini temizle (Controller=Azrail, own Avatar, applyRootMotion=False, AlwaysAnimate)
        UpdateNewAzrailSourcePrefab(playerController, newAvatar, azrailMat, sb);

        GameObject newVisualPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(NewAzrailPrefabPath);
        if (newVisualPrefab == null) newVisualPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(NewAzrailRiggedFbxPath);
        if (newVisualPrefab == null)
        {
            Debug.LogError("[AzrailVisualSwapTool] Geçerli azrail_tirpansiz görsel prefab/modeli bulunamadı!");
            return;
        }

        // 3. Ham boy ölçümü (hedef boy: mevcut Azrail ile uyumlu ~1.78m)
        float rawNewHeight = MeasurePrefabExactHeight(newVisualPrefab);
        const float targetAzrailHeight = 1.78f;
        float computedScale = rawNewHeight > 0.05f
            ? Mathf.Clamp(targetAzrailHeight / rawNewHeight, 0.25f, 4.0f)
            : 1.35f;
        sb.AppendLine($"• Yeni Model Kaynağı: {AssetDatabase.GetAssetPath(newVisualPrefab)} | Ham Boy={rawNewHeight:0.00}m -> Hedef={targetAzrailHeight:0.00}m (Ölçek={computedScale:0.00})");

        // 4. Ana Player Prefab'ını (Mobile_FreeSample_male_1.prefab) PrefabUtility ile güvenli güncelle
        UpdatePlayerPrefab(newVisualPrefab, playerController, newAvatar, azrailMat, computedScale, sb);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        // 5. Tüm oyun sahnelerindeki Player örneklerini kontrol et, override'ları koruyarak senkronize et ve kaydet
        List<string> updatedScenes = new List<string>();
        for (int i = 0; i < TargetScenes.Length; i++)
        {
            string scenePath = TargetScenes[i];
            if (!File.Exists(scenePath)) continue;

            if (VerifyAndFixScenePlayer(scenePath, newVisualPrefab, playerController, newAvatar, azrailMat, computedScale, sb))
            {
                updatedScenes.Add(Path.GetFileNameWithoutExtension(scenePath));
            }
        }

        if (!string.IsNullOrEmpty(originalScenePath) && File.Exists(originalScenePath))
        {
            EditorSceneManager.OpenScene(originalScenePath, OpenSceneMode.Single);
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        sb.AppendLine($"• Kaydedilen Sahne(ler): {(updatedScenes.Count > 0 ? string.Join(", ", updatedScenes) : "Yok")}");
        sb.AppendLine("=======================================================================");
        Debug.Log(sb.ToString());
    }

    static void ConfigureRawFbxSafe(string fbxPath, StringBuilder sb)
    {
        if (!File.Exists(fbxPath)) return;
        ModelImporter imp = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
        if (imp == null) return;

        GameObject go = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
        bool hasSkinned = go != null && go.GetComponentInChildren<SkinnedMeshRenderer>(true) != null;

        if (hasSkinned)
        {
            bool ch = false;
            if (imp.animationType != ModelImporterAnimationType.Human) { imp.animationType = ModelImporterAnimationType.Human; ch = true; }
            if (imp.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel) { imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel; ch = true; }
            if (ch) imp.SaveAndReimport();
            sb.AppendLine($"• Ham model Humanoid + CreateFromThisModel yapıldı: {fbxPath}");
        }
        else
        {
            if (imp.animationType != ModelImporterAnimationType.None)
            {
                imp.animationType = ModelImporterAnimationType.None;
                imp.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
                imp.SaveAndReimport();
            }
            sb.AppendLine($"• Ham model ({fbxPath}) iskeletsiz (static mesh) olduğu için animationType=None korundu (Hips hatası önlendi).");
        }
    }

    static void ConfigureRiggedAzrailFbx(string fbxPath, StringBuilder sb)
    {
        if (!File.Exists(fbxPath)) return;
        ModelImporter imp = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
        if (imp == null) return;

        bool changed = false;
        if (imp.animationType != ModelImporterAnimationType.Human)
        {
            imp.animationType = ModelImporterAnimationType.Human;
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
                imp.clipAnimations = clips;
                changed = true;
            }
        }

        if (changed)
        {
            imp.SaveAndReimport();
            sb.AppendLine($"• Rigli FBX Reimport edildi ({fbxPath}): Humanoid + CreateFromThisModel + loopTime=True + lockY=True + feet=True + off=0");
        }
        else
        {
            sb.AppendLine($"• Rigli FBX zaten güncel ({fbxPath}): Humanoid + CreateFromThisModel + Feet OK");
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

        string shName = mat.shader != null ? mat.shader.name : "NULL";
        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");

        bool needsUpgrade = urpLit != null &&
            (string.IsNullOrEmpty(shName) ||
             shName == "Standard" ||
             shName.StartsWith("Legacy Shaders/", StringComparison.OrdinalIgnoreCase) ||
             shName.Contains("InternalErrorShader"));

        if (needsUpgrade)
        {
            Texture mainTex = mat.HasProperty("_MainTex") ? mat.GetTexture("_MainTex") : null;
            Color col = mat.HasProperty("_Color") ? mat.GetColor("_Color") : Color.white;
            Texture bump = mat.HasProperty("_BumpMap") ? mat.GetTexture("_BumpMap") : null;
            Texture metal = mat.HasProperty("_MetallicGlossMap") ? mat.GetTexture("_MetallicGlossMap") : null;

            mat.shader = urpLit;
            if (mainTex != null && mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", mainTex);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", col);
            if (bump != null && mat.HasProperty("_BumpMap")) mat.SetTexture("_BumpMap", bump);
            if (metal != null && mat.HasProperty("_MetallicGlossMap")) mat.SetTexture("_MetallicGlossMap", metal);
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            sb.AppendLine($"• Materyal URP'ye çevrildi ({matPath}): '{shName}' -> 'Universal Render Pipeline/Lit'");
        }
        else
        {
            if (!mat.enableInstancing)
            {
                mat.enableInstancing = true;
                EditorUtility.SetDirty(mat);
            }
            sb.AppendLine($"• Materyal zaten URP uyumlu ({matPath}): Shader='{shName}' (dönüşüm gerekmedi).");
        }

        return mat;
    }

    static void UpdateNewAzrailSourcePrefab(RuntimeAnimatorController controller, Avatar avatar, Material mat, StringBuilder sb)
    {
        if (!File.Exists(NewAzrailPrefabPath)) return;

        GameObject root = PrefabUtility.LoadPrefabContents(NewAzrailPrefabPath);
        try
        {
            root.transform.localPosition = Vector3.zero;
            root.transform.localRotation = Quaternion.identity;
            root.transform.localScale = Vector3.one;

            Animator anim = root.GetComponent<Animator>();
            if (anim == null) anim = root.AddComponent<Animator>();
            anim.runtimeAnimatorController = controller;
            anim.avatar = avatar;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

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

            RemoveExtraPhysicsFromVisual(root);
            PrefabUtility.SaveAsPrefabAsset(root, NewAzrailPrefabPath);
            sb.AppendLine($"• {NewAzrailPrefabPath} güncellendi (Controller=Azrail, Avatar='{avatar.name}', applyRootMotion=False, AlwaysAnimate).");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    static void UpdatePlayerPrefab(
        GameObject newVisualPrefab,
        RuntimeAnimatorController controller,
        Avatar newAvatar,
        Material mat,
        float scale,
        StringBuilder sb)
    {
        if (!File.Exists(PlayerPrefabPath))
        {
            sb.AppendLine($"• UYARI: Oyuncu prefab'ı bulunamadı: {PlayerPrefabPath}");
            return;
        }

        GameObject root = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
        try
        {
            sb.AppendLine($"\n--- Prefab Güncelleme: {PlayerPrefabPath} ---");
            SwapVisualOnPlayerRoot(root, newVisualPrefab, controller, newAvatar, mat, scale, sb);
            PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
            sb.AppendLine("  -> Mobile_FreeSample_male_1.prefab kaydedildi.");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    static bool VerifyAndFixScenePlayer(
        string scenePath,
        GameObject newVisualPrefab,
        RuntimeAnimatorController controller,
        Avatar newAvatar,
        Material mat,
        float scale,
        StringBuilder sb)
    {
        Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
        GameObject player = GameObject.FindWithTag("Player");
        if (player == null) player = GameObject.Find("Mobile_FreeSample_male_1");

        if (player == null)
        {
            sb.AppendLine($"• [{scene.name}] Oyuncu objesi yok (atlandı).");
            return false;
        }

        sb.AppendLine($"\n--- Sahne Kontrolü: {scene.name} ({player.name}) ---");

        bool isPrefabInst = PrefabUtility.IsPartOfPrefabInstance(player);
        if (isPrefabInst)
        {
            PropertyModification[] mods = PrefabUtility.GetPropertyModifications(player);
            sb.AppendLine($"  PrefabInstance=True | Mevcut sahne override sayısı={(mods != null ? mods.Length : 0)} (konum/kamera/sahne scriptleri korunuyor).");
        }
        else
        {
            sb.AppendLine("  PrefabInstance=False (bağımsız sahne objesi — doğrudan güncelleniyor).");
        }

        // Eğer sahnedeki örnek zaten güncel prefab üzerinden yeni AzrailVisual'ı aldıysa sadece doğrula;
        // yoksa (bağımsız sahne objesi veya eski override'lıysa) aynı güvenli değişimi uygula.
        Transform existingVis = player.transform.Find("AzrailVisual");
        Animator visAnim = existingVis != null ? existingVis.GetComponent<Animator>() : null;
        bool alreadyHasNewAvatar = visAnim != null && visAnim.avatar == newAvatar && existingVis.gameObject.activeSelf;

        if (!alreadyHasNewAvatar)
        {
            SwapVisualOnPlayerRoot(player, newVisualPrefab, controller, newAvatar, mat, scale, sb);
        }
        else
        {
            // Sadece eski yedek/kök Animator ve PlayerToolVisuals.targetAnimator bağlantısını kesinleştir
            DisableLegacyRootAnimator(player, controller, sb);
            EnsureToolVisualsWired(player, visAnim, sb);
            LogPlayerMetrics(player, existingVis.gameObject, visAnim, sb);
        }

        EditorUtility.SetDirty(player);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        return true;
    }

    static void SwapVisualOnPlayerRoot(
        GameObject playerRoot,
        GameObject newVisualPrefab,
        RuntimeAnimatorController controller,
        Avatar newAvatar,
        Material mat,
        float scale,
        StringBuilder sb)
    {
        // 1. Kök üzerindeki eski Supercyan Animator'ını kapat (GetComponentInChildren çakışmasını önle)
        DisableLegacyRootAnimator(playerRoot, controller, sb);

        // 2. Eski görseli silmeden _OldAzrailVisualBackup olarak yedekle ve kapat (Animator + Collider kapalı)
        Transform oldVis = playerRoot.transform.Find("AzrailVisual");
        Transform existingBackup = playerRoot.transform.Find("_OldAzrailVisualBackup");

        if (oldVis != null)
        {
            Animator oldAnim = oldVis.GetComponent<Animator>();
            bool isAlreadyNew = oldAnim != null && oldAnim.avatar == newAvatar;

            if (!isAlreadyNew)
            {
                if (existingBackup != null)
                {
                    if (!PrefabUtility.IsPartOfPrefabInstance(existingBackup.gameObject))
                    {
                        UnityEngine.Object.DestroyImmediate(existingBackup.gameObject);
                    }
                    else
                    {
                        DisableComponentsOnBackup(existingBackup.gameObject);
                        existingBackup.gameObject.SetActive(false);
                    }
                }

                oldVis.name = "_OldAzrailVisualBackup";
                DisableComponentsOnBackup(oldVis.gameObject);
                oldVis.gameObject.SetActive(false);
                sb.AppendLine("  Eski AzrailVisual -> '_OldAzrailVisualBackup' olarak kapatıldı (Animator & Collider devre dışı).");
            }
            else if (!PrefabUtility.IsPartOfPrefabInstance(oldVis.gameObject))
            {
                UnityEngine.Object.DestroyImmediate(oldVis.gameObject);
            }
            else
            {
                oldVis.name = "_OldAzrailVisualBackup";
                DisableComponentsOnBackup(oldVis.gameObject);
                oldVis.gameObject.SetActive(false);
            }
        }

        if (existingBackup != null && existingBackup.gameObject.activeSelf)
        {
            DisableComponentsOnBackup(existingBackup.gameObject);
            existingBackup.gameObject.SetActive(false);
        }

        // 3. Yeni azrail_tirpansiz modelini AzrailVisual child olarak ekle
        GameObject newVis = (GameObject)PrefabUtility.InstantiatePrefab(newVisualPrefab, playerRoot.transform);
        if (newVis == null) newVis = UnityEngine.Object.Instantiate(newVisualPrefab, playerRoot.transform);
        newVis.name = "AzrailVisual";
        newVis.transform.localPosition = Vector3.zero;
        newVis.transform.localRotation = Quaternion.identity;
        newVis.transform.localScale = Vector3.one * scale;

        if (mat != null)
        {
            Renderer[] rends = newVis.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < rends.Length; i++)
            {
                if (rends[i] == null) continue;
                Material[] mats = new Material[Mathf.Max(1, rends[i].sharedMaterials.Length)];
                for (int m = 0; m < mats.Length; m++) mats[m] = mat;
                rends[i].sharedMaterials = mats;
            }
        }

        RemoveExtraPhysicsFromVisual(newVis);

        Animator anim = newVis.GetComponent<Animator>();
        if (anim == null) anim = newVis.AddComponent<Animator>();
        anim.runtimeAnimatorController = controller;
        anim.avatar = newAvatar;
        anim.applyRootMotion = false;
        anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        // 4. Ayak tabanını kök Collider (CharacterController veya CapsuleCollider) tabanına hizala
        float colliderBottomLocalY = GetRootColliderBottomLocalY(playerRoot, out string colDesc);
        float worldTargetBottomY = playerRoot.transform.TransformPoint(new Vector3(0f, colliderBottomLocalY, 0f)).y;

        MeasureExactWorldY(newVis, out float bakedMinY, out float bakedMaxY, out float boundsMinY);
        float footDelta = worldTargetBottomY - bakedMinY;
        if (Mathf.Abs(footDelta) > 0.002f && Mathf.Abs(footDelta) < 3f)
        {
            float rootScaleY = Mathf.Max(0.001f, Mathf.Abs(playerRoot.transform.lossyScale.y));
            Vector3 lp = newVis.transform.localPosition;
            lp.y += footDelta / rootScaleY;
            newVis.transform.localPosition = lp;
        }

        // 5. PlayerToolVisuals.targetAnimator ve RightHand / Chest kemik doğrulaması
        EnsureToolVisualsWired(playerRoot, anim, sb);

        // 6. Rapor metriklerini ölç
        LogPlayerMetrics(playerRoot, newVis, anim, sb);
        sb.AppendLine($"  Kök Collider: {colDesc} (bottomLocalY={colliderBottomLocalY:0.000})");
    }

    static void DisableLegacyRootAnimator(GameObject playerRoot, RuntimeAnimatorController targetCtrl, StringBuilder sb)
    {
        Animator rootAnim = playerRoot.GetComponent<Animator>();
        if (rootAnim != null && rootAnim.enabled && rootAnim.runtimeAnimatorController != targetCtrl)
        {
            rootAnim.enabled = false;
            EditorUtility.SetDirty(rootAnim);
            sb.AppendLine($"  Kök üzerindeki eski Supercyan Animator devre dışı bırakıldı (controller='{(rootAnim.runtimeAnimatorController != null ? rootAnim.runtimeAnimatorController.name : "NULL")}').");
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

    static void EnsureToolVisualsWired(GameObject playerRoot, Animator newAnim, StringBuilder sb)
    {
        PlayerToolVisuals toolVisuals = playerRoot.GetComponent<PlayerToolVisuals>();
        if (toolVisuals != null)
        {
            toolVisuals.targetAnimator = newAnim;
            EditorUtility.SetDirty(toolVisuals);
        }

        Transform rightHand = newAnim != null && newAnim.isHuman ? newAnim.GetBoneTransform(HumanBodyBones.RightHand) : null;
        Transform chest = newAnim != null && newAnim.isHuman ? newAnim.GetBoneTransform(HumanBodyBones.Chest) : null;
        sb.AppendLine($"  PlayerToolVisuals.targetAnimator -> '{(newAnim != null ? newAnim.gameObject.name : "NULL")}' | RightHand='{(rightHand != null ? rightHand.name : "YOK")}' | Chest='{(chest != null ? chest.name : "YOK")}'");
    }

    static void LogPlayerMetrics(GameObject playerRoot, GameObject visualObj, Animator anim, StringBuilder sb)
    {
        MeasureExactWorldY(visualObj, out float bakedMinY, out float bakedMaxY, out float boundsMinY);
        float height = bakedMaxY - bakedMinY;
        float colBottomLocal = GetRootColliderBottomLocalY(playerRoot, out _);
        float colBottomWorld = playerRoot.transform.TransformPoint(new Vector3(0f, colBottomLocal, 0f)).y;

        bool hasMove = playerRoot.GetComponent<CharacterMovement>() != null;
        bool hasToolCtrl = playerRoot.GetComponent<PlayerToolController>() != null;
        bool hasToolVis = playerRoot.GetComponent<PlayerToolVisuals>() != null;
        Camera childCam = playerRoot.GetComponentInChildren<Camera>(true);

        sb.AppendLine(
            $"  Ölçüm: boy={height:0.00}m | localScale={visualObj.transform.localScale} | localPosY={visualObj.transform.localPosition.y:0.000}\n" +
            $"  Taban Hizası: bakedFootMinY={bakedMinY:0.000} | bounds.min.y={boundsMinY:0.000} | ColliderTabanY={colBottomWorld:0.000} (fark={(bakedMinY - colBottomWorld):+0.000;-0.000;0.000}m)\n" +
            $"  Animator: ctrl='{(anim.runtimeAnimatorController != null ? anim.runtimeAnimatorController.name : "NULL")}', avatar='{(anim.avatar != null ? anim.avatar.name : "NULL")}', applyRootMotion={anim.applyRootMotion}, culling={anim.cullingMode}\n" +
            $"  Kök Referanslar: Tag='{playerRoot.tag}', CharacterMovement={hasMove}, PlayerToolController={hasToolCtrl}, PlayerToolVisuals={hasToolVis}, ChildCamera='{(childCam != null ? childCam.name : "Yok (sahnede bağımsız)")}'"
        );
    }

    static float GetRootColliderBottomLocalY(GameObject playerRoot, out string desc)
    {
        CharacterController cc = playerRoot.GetComponent<CharacterController>();
        if (cc != null)
        {
            desc = $"CharacterController(h={cc.height:0.00}, r={cc.radius:0.00}, center={cc.center})";
            return cc.center.y - cc.height * 0.5f;
        }

        CapsuleCollider cap = playerRoot.GetComponent<CapsuleCollider>();
        if (cap != null)
        {
            desc = $"CapsuleCollider(h={cap.height:0.00}, r={cap.radius:0.00}, center={cap.center})";
            // Not: Mobile_FreeSample_male_1'de kök Y=0.02 zeminde durur; CapsuleCollider tabanı hafif negatif (-0.05) ise 0f güvenli zemin hizasıdır.
            float capBottom = cap.center.y - cap.height * 0.5f;
            return Mathf.Max(0f, capBottom);
        }

        desc = "Kök Collider yok (localY=0.000 referans alındı)";
        return 0f;
    }

    static float MeasurePrefabExactHeight(GameObject prefab)
    {
        GameObject temp = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        if (temp == null) temp = UnityEngine.Object.Instantiate(prefab);
        temp.transform.position = Vector3.zero;
        temp.transform.rotation = Quaternion.identity;
        temp.transform.localScale = Vector3.one;

        MeasureExactWorldY(temp, out float mnY, out float mxY, out _);
        UnityEngine.Object.DestroyImmediate(temp);
        return Mathf.Max(0.1f, mxY - mnY);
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
                // BakeMesh(false) zaten lossyScale'i içerir; TRS(..., Vector3.one) ile çift ölçeklemeyi önleriz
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
        if (bakedMaxY == float.MinValue) bakedMaxY = bakedMinY + 1.6f;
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
}
