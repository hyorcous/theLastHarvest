using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

public static class IslandSceneMerger
{
    private const string FarmScenePath = "Assets/Scenes/FarmScene.unity";
    private const string TownScenePath = "Assets/Scenes/TownScene.unity";
    private const string IslandScenePath = "Assets/Scenes/IslandScene.unity";
    private const string PlayerRoomScenePath = "Assets/Scenes/PlayerRoomScene.unity";
    private const string HouseInteriorScenePath = "Assets/Scenes/HouseInteriorScene.unity";
    private const string IslandSceneName = "IslandScene";

    private static readonly Vector3 TownOffset = new Vector3(0f, 0f, 50f);

    [MenuItem("Tools/The Last Harvest/Merge Farm & Town into IslandScene")]
    public static void MergeFarmAndTownIntoIslandScene()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog(
                "Play Mode Aktif",
                "Lütfen sahneleri birleştirmeden önce Play Mode'dan çıkın.",
                "Tamam"
            );
            return;
        }

        if (!File.Exists(FarmScenePath) || !File.Exists(TownScenePath))
        {
            EditorUtility.DisplayDialog(
                "Kaynak Sahne Eksik",
                $"Gerekli sahneler bulunamadı:\n- {FarmScenePath}\n- {TownScenePath}",
                "Tamam"
            );
            return;
        }

        bool confirmed = EditorUtility.DisplayDialog(
            "Farm & Town -> IslandScene Birleştirme",
            "Bu işlem:\n" +
            "• FarmScene.unity sahnesini IslandScene.unity olarak kopyalar (FarmScene ve TownScene yedek olarak korunur).\n" +
            "• TownScene içeriğini kopya sistem objelerini atlayarak TownRoot altında (0, 0, 50) ofsetiyle IslandScene'e taşır.\n" +
            "• Eski Farm <-> Town kapı/portallarını devre dışı bırakır.\n" +
            "• PlayerRoomScene ve HouseInteriorScene dönüş kapılarını IslandScene'e yönlendirir.\n" +
            "• IslandScene'i Build Settings'e ekler.\n\n" +
            "Devam etmek istiyor musunuz?",
            "Evet, Birleştir",
            "İptal"
        );

        if (!confirmed) return;

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;
        }

        List<string> movedObjects = new List<string>();
        List<string> skippedObjects = new List<string>();
        List<string> disabledFarmExits = new List<string>();
        List<string> updatedInteriorDoors = new List<string>();

        try
        {
            // 1. FarmScene.unity -> IslandScene.unity olarak kopyala (FarmScene ve TownScene'e dokunma)
            if (File.Exists(IslandScenePath))
            {
                AssetDatabase.DeleteAsset(IslandScenePath);
            }

            if (!AssetDatabase.CopyAsset(FarmScenePath, IslandScenePath))
            {
                Debug.LogError($"[IslandSceneMerger] {FarmScenePath} -> {IslandScenePath} kopyalanamadı!");
                return;
            }
            AssetDatabase.Refresh();

            // 2. IslandScene'i aç ve TownScene'i Additive olarak yanına ekle
            Scene islandScene = EditorSceneManager.OpenScene(IslandScenePath, OpenSceneMode.Single);
            Scene townScene = EditorSceneManager.OpenScene(TownScenePath, OpenSceneMode.Additive);

            // 3. TownScene içinde TownRoot oluştur ve uygun objeleri altına taşı
            GameObject[] townRoots = townScene.GetRootGameObjects();
            GameObject townRootObj = new GameObject("TownRoot");
            EditorSceneManager.MoveGameObjectToScene(townRootObj, townScene);
            townRootObj.transform.position = Vector3.zero;
            townRootObj.transform.rotation = Quaternion.identity;
            townRootObj.transform.localScale = Vector3.one;

            foreach (GameObject root in townRoots)
            {
                if (root == null || root == townRootObj) continue;

                if (ShouldSkipTownObject(root, out string skipReason))
                {
                    skippedObjects.Add($"{root.name} ({skipReason})");
                    continue;
                }

                root.transform.SetParent(townRootObj.transform, true);
                movedObjects.Add(root.name);
            }

            // 4. TownRoot'u IslandScene'e taşı ve belirgin ofsete al
            EditorSceneManager.MoveGameObjectToScene(townRootObj, islandScene);
            townRootObj.transform.position = TownOffset;

            // 5. TownScene'i kaydetmeden kapat
            EditorSceneManager.CloseScene(townScene, true);

            // 6. IslandScene içindeki hedefi TownScene olan eski çiftlik çıkış kapılarını/portallarını pasif yap
            DisableOldFarmToTownExits(islandScene, disabledFarmExits);

            // 7. IslandScene'i kaydet
            EditorSceneManager.MarkSceneDirty(islandScene);
            EditorSceneManager.SaveScene(islandScene);

            // 8. İç mekân sahnelerindeki (PlayerRoomScene & HouseInteriorScene) kapı hedeflerini IslandScene yap
            UpdateInteriorSceneDoors(PlayerRoomScenePath, updatedInteriorDoors);
            UpdateInteriorSceneDoors(HouseInteriorScenePath, updatedInteriorDoors);

            // 9. IslandScene'i Build Settings'e ekle (zaten varsa tekrar ekleme)
            bool addedToBuildSettings = EnsureSceneInBuildSettings(IslandScenePath);

            // 10. IslandScene'i açık bırak
            EditorSceneManager.OpenScene(IslandScenePath, OpenSceneMode.Single);

            // 11. Net özet logu yaz
            LogMergeSummary(movedObjects, skippedObjects, disabledFarmExits, updatedInteriorDoors, addedToBuildSettings);
        }
        catch (Exception ex)
        {
            Debug.LogError($"[IslandSceneMerger] Birleştirme sırasında hata oluştu: {ex}");
        }
    }

    static bool ShouldSkipTownObject(GameObject obj, out string reason)
    {
        reason = "";
        if (obj == null) return true;

        // Main Camera / Camera bileşeni
        if (obj.CompareTag("MainCamera") || obj.GetComponentInChildren<Camera>(true) != null)
        {
            reason = "Camera / MainCamera";
            return true;
        }

        // Directional Light
        Light[] lights = obj.GetComponentsInChildren<Light>(true);
        for (int i = 0; i < lights.Length; i++)
        {
            if (lights[i] != null && lights[i].type == LightType.Directional)
            {
                reason = "Directional Light";
                return true;
            }
        }

        // Kopya Global Volume
        Volume[] volumes = obj.GetComponentsInChildren<Volume>(true);
        for (int i = 0; i < volumes.Length; i++)
        {
            if (volumes[i] != null && volumes[i].isGlobal)
            {
                reason = "Global Volume";
                return true;
            }
        }

        // Player objesi
        if (obj.CompareTag("Player") ||
            obj.GetComponentInChildren<CharacterMovement>(true) != null ||
            obj.GetComponentInChildren<PlayerToolController>(true) != null ||
            obj.GetComponentInChildren<FootstepDetector>(true) != null)
        {
            reason = "Player / PlayerToolController";
            return true;
        }

        // Kopya yöneticiler ve EventSystem
        if (obj.GetComponentInChildren<GameManager>(true) != null) { reason = "GameManager"; return true; }
        if (obj.GetComponentInChildren<DayNightCycle>(true) != null) { reason = "DayNightCycle"; return true; }
        if (obj.GetComponentInChildren<SleepDreamManager>(true) != null) { reason = "SleepDreamManager"; return true; }
        if (obj.GetComponentInChildren<PauseMenuManager>(true) != null) { reason = "PauseMenuManager"; return true; }
        if (obj.GetComponentInChildren<CozyHUDManager>(true) != null) { reason = "CozyHUDManager"; return true; }
        if (obj.GetComponentInChildren<FarmAudioManager>(true) != null) { reason = "FarmAudioManager"; return true; }
        if (obj.GetComponentInChildren<WorldProgressionManager>(true) != null) { reason = "WorldProgressionManager"; return true; }
        if (obj.GetComponentInChildren<EventSystem>(true) != null) { reason = "EventSystem"; return true; }

        // Hedefi FarmScene olan eski "Çiftliğe Dön" kapısı / portalı
        SceneDoor[] doors = obj.GetComponentsInChildren<SceneDoor>(true);
        for (int i = 0; i < doors.Length; i++)
        {
            if (doors[i] != null && string.Equals(doors[i].targetSceneName, "FarmScene", StringComparison.OrdinalIgnoreCase))
            {
                reason = "Eski FarmScene SceneDoor";
                return true;
            }
        }

        ScenePortal[] portals = obj.GetComponentsInChildren<ScenePortal>(true);
        for (int i = 0; i < portals.Length; i++)
        {
            if (portals[i] != null && string.Equals(portals[i].targetSceneName, "FarmScene", StringComparison.OrdinalIgnoreCase))
            {
                reason = "Eski FarmScene ScenePortal";
                return true;
            }
        }

        return false;
    }

    static void DisableOldFarmToTownExits(Scene islandScene, List<string> disabledLog)
    {
        GameObject[] roots = islandScene.GetRootGameObjects();
        HashSet<GameObject> processed = new HashSet<GameObject>();

        foreach (GameObject root in roots)
        {
            if (root == null) continue;

            SceneDoor[] doors = root.GetComponentsInChildren<SceneDoor>(true);
            foreach (SceneDoor door in doors)
            {
                if (door == null) continue;
                if (string.Equals(door.targetSceneName, "TownScene", StringComparison.OrdinalIgnoreCase))
                {
                    DisableExitObject(door.gameObject, "SceneDoor -> TownScene", processed, disabledLog);
                }
            }

            ScenePortal[] portals = root.GetComponentsInChildren<ScenePortal>(true);
            foreach (ScenePortal portal in portals)
            {
                if (portal == null) continue;
                if (string.Equals(portal.targetSceneName, "TownScene", StringComparison.OrdinalIgnoreCase))
                {
                    DisableExitObject(portal.gameObject, "ScenePortal -> TownScene", processed, disabledLog);
                }
            }
        }
    }

    static void DisableExitObject(GameObject go, string detail, HashSet<GameObject> processed, List<string> disabledLog)
    {
        if (go == null || processed.Contains(go)) return;
        processed.Add(go);

        string oldName = go.name;
        if (!go.name.EndsWith("_OLD_DISABLED"))
        {
            go.name = go.name + "_OLD_DISABLED";
        }
        go.SetActive(false);
        EditorUtility.SetDirty(go);

        disabledLog.Add($"{oldName} -> {go.name} ({detail})");
    }

    static void UpdateInteriorSceneDoors(string scenePath, List<string> updatedLog)
    {
        if (!File.Exists(scenePath))
        {
            Debug.LogWarning($"[IslandSceneMerger] İç mekân sahnesi bulunamadı, atlandı: {scenePath}");
            return;
        }

        Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
        bool dirty = false;

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root == null) continue;

            SceneDoor[] doors = root.GetComponentsInChildren<SceneDoor>(true);
            foreach (SceneDoor door in doors)
            {
                if (door == null) continue;
                if (string.Equals(door.targetSceneName, "FarmScene", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(door.targetSceneName, "TownScene", StringComparison.OrdinalIgnoreCase))
                {
                    string prevTarget = door.targetSceneName;
                    SerializedObject so = new SerializedObject(door);
                    SerializedProperty targetProp = so.FindProperty("targetSceneName");
                    if (targetProp != null)
                    {
                        targetProp.stringValue = IslandSceneName;
                        so.ApplyModifiedProperties();
                        EditorUtility.SetDirty(door);
                        dirty = true;
                        updatedLog.Add($"{scene.name} / {door.gameObject.name} (SceneDoor): {prevTarget} -> {IslandSceneName}");
                    }
                }
            }

            ScenePortal[] portals = root.GetComponentsInChildren<ScenePortal>(true);
            foreach (ScenePortal portal in portals)
            {
                if (portal == null) continue;
                if (string.Equals(portal.targetSceneName, "FarmScene", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(portal.targetSceneName, "TownScene", StringComparison.OrdinalIgnoreCase))
                {
                    string prevTarget = portal.targetSceneName;
                    SerializedObject so = new SerializedObject(portal);
                    SerializedProperty targetProp = so.FindProperty("targetSceneName");
                    if (targetProp != null)
                    {
                        targetProp.stringValue = IslandSceneName;
                        so.ApplyModifiedProperties();
                        EditorUtility.SetDirty(portal);
                        dirty = true;
                        updatedLog.Add($"{scene.name} / {portal.gameObject.name} (ScenePortal): {prevTarget} -> {IslandSceneName}");
                    }
                }
            }
        }

        if (dirty)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }
    }

    static bool EnsureSceneInBuildSettings(string scenePath)
    {
        List<EditorBuildSettingsScene> scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        for (int i = 0; i < scenes.Count; i++)
        {
            if (string.Equals(scenes[i].path, scenePath, StringComparison.OrdinalIgnoreCase))
            {
                if (!scenes[i].enabled)
                {
                    scenes[i].enabled = true;
                    EditorBuildSettings.scenes = scenes.ToArray();
                }
                return false;
            }
        }

        scenes.Add(new EditorBuildSettingsScene(scenePath, true));
        EditorBuildSettings.scenes = scenes.ToArray();
        return true;
    }

    static void LogMergeSummary(
        List<string> movedObjects,
        List<string> skippedObjects,
        List<string> disabledFarmExits,
        List<string> updatedInteriorDoors,
        bool addedToBuildSettings)
    {
        StringBuilder sb = new StringBuilder();
        sb.AppendLine("========== [IslandSceneMerger] Birleştirme Tamamlandı ==========");
        sb.AppendLine($"Hedef Sahne: {IslandScenePath} (TownRoot ofseti: {TownOffset})");
        sb.AppendLine($"Build Settings: {(addedToBuildSettings ? "IslandScene yeni eklendi" : "IslandScene zaten listedeydi (etkin)")}");

        sb.AppendLine($"\n• TownRoot Altına Taşınan Objeler ({movedObjects.Count}):");
        foreach (string item in movedObjects) sb.AppendLine($"   - {item}");

        sb.AppendLine($"\n• Atlanan Kopya Sistem / Eski Geçiş Objeleri ({skippedObjects.Count}):");
        foreach (string item in skippedObjects) sb.AppendLine($"   - {item}");

        sb.AppendLine($"\n• IslandScene İçinde Pasif Yapılan Eski Town Çıkışları ({disabledFarmExits.Count}):");
        if (disabledFarmExits.Count == 0) sb.AppendLine("   - (Yok)");
        else foreach (string item in disabledFarmExits) sb.AppendLine($"   - {item}");

        sb.AppendLine($"\n• İç Mekân Sahnelerinde Güncellenen Kapılar ({updatedInteriorDoors.Count}):");
        if (updatedInteriorDoors.Count == 0) sb.AppendLine("   - (Yok)");
        else foreach (string item in updatedInteriorDoors) sb.AppendLine($"   - {item}");

        sb.AppendLine("================================================================");
        Debug.Log(sb.ToString());
    }
}
