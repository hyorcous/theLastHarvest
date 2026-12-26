using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class DayDurationSyncTool
{
    private const float TargetActiveMinutes = 12f;
    private const float TargetFullCycleSeconds = (TargetActiveMinutes * 60f) / GameManager.ActiveDayNormalizedSpan / GameManager.DefaultDaySpeedMultiplier; // 800 sn (GameManager ile aynı)

    private static readonly string[] ScenesToSync =
    {
        "Assets/Scenes/IslandScene.unity",
        "Assets/Scenes/HouseInteriorScene.unity",
        "Assets/Scenes/PlayerRoomScene.unity"
    };

    [MenuItem("Tools/The Last Harvest/Sync Day Duration Across Scenes")]
    public static void SyncDayDurationAcrossScenes()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogError("[DayDurationSyncTool] Play Mode aktifken çalıştırılamaz.");
            return;
        }

        string originalScenePath = SceneManager.GetActiveScene().path;
        StringBuilder sb = new StringBuilder();
        sb.AppendLine("========== [Gün Süresi Senkronizasyon Raporu] ==========");
        sb.AppendLine($"• Hedef: 1 aktif oyun günü (06:00–24:00) = {TargetActiveMinutes:0.#} dk ({TargetActiveMinutes * 60f:0} sn) | Tam 24s döngü = {TargetFullCycleSeconds:0} sn | 1 oyun saati = {TargetFullCycleSeconds / 24f:0.#} sn");

        for (int i = 0; i < ScenesToSync.Length; i++)
        {
            string scenePath = ScenesToSync[i];
            if (!File.Exists(scenePath)) continue;

            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            bool modified = false;

            GameManager[] gms = UnityEngine.Object.FindObjectsByType<GameManager>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int g = 0; g < gms.Length; g++)
            {
                GameManager gm = gms[g];
                if (gm == null) continue;
                float oldSec = gm.dayDurationInSeconds;
                gm.realMinutesPerGameDay = TargetActiveMinutes;
                gm.dayDurationInSeconds = TargetFullCycleSeconds;
                EditorUtility.SetDirty(gm);
                modified = true;
                sb.AppendLine($"  • [{scene.name}] {gm.gameObject.name} (GameManager): dayDurationInSeconds {oldSec:0} -> {TargetFullCycleSeconds:0}, realMinutesPerGameDay = {TargetActiveMinutes:0.#}");
            }

            DayNightCycle[] cycles = UnityEngine.Object.FindObjectsByType<DayNightCycle>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int c = 0; c < cycles.Length; c++)
            {
                DayNightCycle cycle = cycles[c];
                if (cycle == null) continue;
                float oldSec = cycle.dayDurationInSeconds;
                cycle.realMinutesPerGameDay = TargetActiveMinutes;
                cycle.dayDurationInSeconds = TargetFullCycleSeconds;
                EditorUtility.SetDirty(cycle);
                modified = true;
                sb.AppendLine($"  • [{scene.name}] {cycle.gameObject.name} (DayNightCycle): dayDurationInSeconds {oldSec:0} -> {TargetFullCycleSeconds:0}, realMinutesPerGameDay = {TargetActiveMinutes:0.#}");
            }

            if (modified)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                sb.AppendLine($"  -> {scene.name} kaydedildi.");
            }
        }

        if (!string.IsNullOrEmpty(originalScenePath) && File.Exists(originalScenePath))
        {
            EditorSceneManager.OpenScene(originalScenePath, OpenSceneMode.Single);
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        sb.AppendLine("========================================================");
        Debug.Log(sb.ToString());
    }
}
