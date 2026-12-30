#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Ülkü Hoca korkuluğunu sahnedeki karakterlerin gerçek boyuna göre ölçekler ve tarlanın kenarına yerleştirir.
// Tekrar çalıştırılırsa yeni kopya eklemez, var olanı günceller. Sahneyi kaydetmez; Ctrl+Z ile geri alınır.
public static class UlkuHocaScarecrowTool
{
    private const string ScenePath = "Assets/Scenes/IslandScene.unity";
    private const string ModelPath = "Assets/Art/Models/UlkuHoca.fbx";
    private const string PalettePath = "Assets/Art/Models/UlkuHoca_Palette.png";
    private const string ObjectName = "Korkuluk_UlkuHoca";
    private const string ReportPath = "Logs/UlkuHocaScarecrow.txt";

    // Şapkanın tepesi, çiftçinin boyunun bu oranında olur (direk bunun üstüne çıkar)
    private const float HeightRatio = 0.95f;
    // Modelde şapka tepesinin toplam yüksekliğe (direk dahil) oranı
    private const float HatTopFraction = 0.872f;
    // Tarla kenarından uzaklık ve çevrede boş kalması gereken yarıçap (m)
    private const float EdgeOffset = 1.1f;
    private const float Clearance = 0.95f;

    [MenuItem("Tools/The Last Harvest/Place Ulku Hoca Scarecrow (IslandScene)")]
    public static void Place()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogError("[UlkuHoca] Önce Play modundan çık, sonra tekrar çalıştır.");
            return;
        }

        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }

        var report = new StringBuilder("[UlkuHoca] Korkuluk yerleştirme\n");
        ConfigureImport();

        GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        if (model == null) { Debug.LogError("[UlkuHoca] Model bulunamadı: " + ModelPath); return; }

        // 1. Karakter boyları
        FarmerAI farmer = Object.FindFirstObjectByType<FarmerAI>(FindObjectsInactive.Include);
        CharacterMovement player = Object.FindFirstObjectByType<CharacterMovement>(FindObjectsInactive.Include);
        float farmerHeight = farmer != null ? MeasureHeight(farmer.gameObject) : 0f;
        float playerHeight = player != null ? MeasureHeight(player.gameObject) : 0f;
        float reference = farmerHeight > 0.5f ? farmerHeight : playerHeight;
        report.AppendLine($"Çiftçi boyu: {farmerHeight:0.00} m | Oyuncu boyu: {playerHeight:0.00} m");
        if (farmer != null) report.AppendLine($"Çiftçi kaba sınır yüksekliği (kontrol): {RendererBounds(farmer.gameObject).size.y:0.00} m, ölçek {farmer.transform.lossyScale.y:0.00}");
        if (reference < 0.5f) { Debug.LogError(report + "Karakter boyu ölçülemedi, hiçbir şey değiştirilmedi."); return; }

        // 2. Tarla sınırları
        FarmGrid grid = Object.FindFirstObjectByType<FarmGrid>(FindObjectsInactive.Exclude);
        if (grid == null) { Debug.LogError(report + "Tarla (FarmGrid) bulunamadı, hiçbir şey değiştirilmedi."); return; }
        Bounds field = FieldBounds(grid);
        report.AppendLine($"Tarla: {grid.width}x{grid.height} kare, merkez {field.center:0.00}, boyut {field.size:0.00}");

        // 3. Var olan korkuluk (elle sürüklenmiş olan dahil) ya da yeni kopya
        List<GameObject> existing = FindExisting(scene);
        GameObject go = existing.Count > 0 ? existing[0] : null;
        if (existing.Count > 1) report.AppendLine($"UYARI: sahnede {existing.Count} Ülkü Hoca var; yalnızca '{go.name}' güncellendi, diğerleri duruyor.");

        // 4. Boş yer
        if (!FindSpot(scene, field, existing, farmer, player, out Vector3 spot, report))
        {
            Debug.LogError(report + "Tarlanın çevresinde boş yer bulunamadı, hiçbir şey değiştirilmedi.");
            return;
        }

        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("Place Ulku Hoca Scarecrow");
        if (go == null)
        {
            go = (GameObject)PrefabUtility.InstantiatePrefab(model, scene);
            Undo.RegisterCreatedObjectUndo(go, "Create scarecrow");
        }
        Undo.RegisterFullObjectHierarchyUndo(go, "Update scarecrow");
        if (go.transform.parent != null) Undo.SetTransformParent(go.transform, null, "Unparent scarecrow");
        go.name = ObjectName;
        go.SetActive(true);

        // 5. Ölçek: önce 1'de ölç, sonra hedef boya getir
        go.transform.SetPositionAndRotation(spot, Quaternion.identity);
        go.transform.localScale = Vector3.one;
        float raw = RendererBounds(go).size.y;
        float target = reference * HeightRatio;
        float scale = target / (raw * HatTopFraction);
        go.transform.localScale = Vector3.one * scale;

        // Yüzü (+Z) tarlaya baksın
        Vector3 look = field.center - spot; look.y = 0f;
        go.transform.rotation = Quaternion.LookRotation(look.normalized, Vector3.up);

        // Direğin ve botların altı zemine otursun
        go.transform.position += Vector3.up * (spot.y - 0.02f - RendererBounds(go).min.y);

        // İçinden geçilmesin (NavMesh oyuğunu oyun başında NavObstacles açar)
        CapsuleCollider cap = go.GetComponent<CapsuleCollider>();
        if (cap == null) cap = Undo.AddComponent<CapsuleCollider>(go);
        cap.direction = 1;
        cap.radius = 0.34f;
        cap.height = raw;
        cap.center = new Vector3(0f, raw * 0.5f, 0f);

        PrefabUtility.RecordPrefabInstancePropertyModifications(go.transform);
        EditorUtility.SetDirty(go);
        EditorSceneManager.MarkSceneDirty(scene);
        Undo.CollapseUndoOperations(Undo.GetCurrentGroup());
        Selection.activeGameObject = go;
        if (SceneView.lastActiveSceneView != null) SceneView.lastActiveSceneView.FrameSelected();

        report.AppendLine($"Hedef şapka tepesi: {target:0.00} m (çiftçinin %{HeightRatio * 100f:0}'i) | direkle toplam: {raw * scale:0.00} m | ölçek: {scale:0.000}");
        report.AppendLine($"Konum: {go.transform.position:0.00} | dönüş Y: {go.transform.eulerAngles.y:0}");
        report.AppendLine("Sahne KAYDEDİLMEDİ: kontrol edip Ctrl+S ile kaydet.");
        Directory.CreateDirectory("Logs");
        File.WriteAllText(ReportPath, report.ToString(), Encoding.UTF8);
        Debug.Log(report.ToString(), go);
    }

    // Palet dokusunda komşu renkler karışmasın
    private static void ConfigureImport()
    {
        if (AssetImporter.GetAtPath(PalettePath) is TextureImporter tex &&
            (tex.filterMode != FilterMode.Point || tex.mipmapEnabled || tex.textureCompression != TextureImporterCompression.Uncompressed))
        {
            tex.filterMode = FilterMode.Point;
            tex.mipmapEnabled = false;
            tex.textureCompression = TextureImporterCompression.Uncompressed;
            tex.SaveAndReimport();
        }
    }

    // Ayaktan tepeye gerçek boy; deri kaplı mesh'lerin şişkin sınırları yerine o anki pozu ölçer, eldeki aletleri saymaz
    private static float MeasureHeight(GameObject root)
    {
        float min = float.PositiveInfinity, max = float.NegativeInfinity;
        var baked = new Mesh();
        foreach (SkinnedMeshRenderer s in root.GetComponentsInChildren<SkinnedMeshRenderer>(false))
        {
            if (!s.enabled || s.sharedMesh == null || IsTool(s.transform, root.transform)) continue;
            s.BakeMesh(baked, true);
            Matrix4x4 m = s.transform.localToWorldMatrix;
            foreach (Vector3 v in baked.vertices)
            {
                float y = m.MultiplyPoint3x4(v).y;
                min = Mathf.Min(min, y);
                max = Mathf.Max(max, y);
            }
        }
        Object.DestroyImmediate(baked);

        if (max <= min)
        {
            foreach (MeshRenderer r in root.GetComponentsInChildren<MeshRenderer>(false))
            {
                if (!r.enabled || IsTool(r.transform, root.transform)) continue;
                min = Mathf.Min(min, r.bounds.min.y);
                max = Mathf.Max(max, r.bounds.max.y);
            }
        }
        return max > min ? max - min : 0f;
    }

    private static bool IsTool(Transform t, Transform root)
    {
        for (; t != null && t != root; t = t.parent)
        {
            string n = t.name.ToLowerInvariant();
            if (n.Contains("scythe") || n.Contains("tirpan_") || n.Contains("tool") || n.Contains("hoe") || n.Contains("watering")) return true;
        }
        return false;
    }

    // Kareler oyun başında FarmGrid tarafından üretilir; alan aynı ayarlardan hesaplanır
    private static Bounds FieldBounds(FarmGrid g)
    {
        Vector3 c = g.transform.position;
        float spanX = (g.width - 1) * g.spacing, spanZ = (g.height - 1) * g.spacing;
        if (!g.centerOnTransform) c += new Vector3(spanX * 0.5f, 0f, spanZ * 0.5f);

        float groundY = float.NegativeInfinity;
        foreach (RaycastHit h in Physics.RaycastAll(c + Vector3.up * 5f, Vector3.down, 20f, g.groundLayers, QueryTriggerInteraction.Ignore))
            if (!h.collider.transform.IsChildOf(g.transform)) groundY = Mathf.Max(groundY, h.point.y);
        if (!float.IsNegativeInfinity(groundY)) c.y = groundY;
        return new Bounds(c, new Vector3(spanX + g.spacing, 0.2f, spanZ + g.spacing));
    }

    private static Bounds RendererBounds(GameObject go)
    {
        Renderer[] rs = go.GetComponentsInChildren<Renderer>();
        Bounds b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        return b;
    }

    private static List<GameObject> FindExisting(Scene scene)
    {
        var found = new List<GameObject>();
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null || AssetDatabase.GetAssetPath(mf.sharedMesh) != ModelPath) continue;
                GameObject instance = PrefabUtility.GetNearestPrefabInstanceRoot(mf.gameObject);
                if (instance == null) instance = mf.gameObject;
                if (!found.Contains(instance)) found.Add(instance);
            }
        return found;
    }

    // Tarlanın dört kenarı boyunca adayları dener; engellerden, kapılardan ve karakterlerden uzak olanlar arasından
    // köşeye yakın ve yürüyüş yolunu kapatmayan (oyuncuya ve çiftçiye en uzak) yeri seçer
    private static bool FindSpot(Scene scene, Bounds field, List<GameObject> self, FarmerAI farmer, CharacterMovement player, out Vector3 spot, StringBuilder report)
    {
        var blockers = new List<Bounds>();
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(false))
            {
                if (!(r is MeshRenderer || r is SkinnedMeshRenderer) || !r.enabled) continue;
                if (r.GetComponentInParent<FarmGrid>() != null || self.Exists(g => r.transform.IsChildOf(g.transform))) continue;
                Bounds b = r.bounds;
                if (b.size.y < 0.3f || b.size.x > 25f || b.size.z > 25f) continue;           // zemin ve arazi
                if (b.max.y < field.min.y + 0.25f || b.min.y > field.max.y + 2.2f) continue;  // yere gömülü ya da havada
                blockers.Add(b);
            }

        var keepAway = new List<Vector3>();
        foreach (SceneDoor d in Object.FindObjectsByType<SceneDoor>(FindObjectsSortMode.None)) keepAway.Add(d.transform.position);
        foreach (ScenePortal p in Object.FindObjectsByType<ScenePortal>(FindObjectsSortMode.None)) keepAway.Add(p.transform.position);
        if (farmer != null) keepAway.Add(farmer.transform.position);
        if (player != null) keepAway.Add(player.transform.position);

        spot = Vector3.zero;
        float best = float.NegativeInfinity;
        int tried = 0, free = 0;
        for (float extra = 0f; extra <= 1.5f; extra += 0.5f)
        {
            float x0 = field.min.x - EdgeOffset - extra, x1 = field.max.x + EdgeOffset + extra;
            float z0 = field.min.z - EdgeOffset - extra, z1 = field.max.z + EdgeOffset + extra;
            for (float t = 0f; t <= 1.0001f; t += 0.05f)
                foreach (Vector2 c in new[] { new Vector2(Mathf.Lerp(x0, x1, t), z0), new Vector2(Mathf.Lerp(x0, x1, t), z1), new Vector2(x0, Mathf.Lerp(z0, z1, t)), new Vector2(x1, Mathf.Lerp(z0, z1, t)) })
                {
                    tried++;
                    bool blocked = false;
                    foreach (Bounds b in blockers)
                    {
                        float dx = Mathf.Max(b.min.x - c.x, 0f, c.x - b.max.x), dz = Mathf.Max(b.min.z - c.y, 0f, c.y - b.max.z);
                        if (dx * dx + dz * dz < Clearance * Clearance) { blocked = true; break; }
                    }
                    if (blocked) continue;

                    float nearest = 12f;
                    foreach (Vector3 k in keepAway) nearest = Mathf.Min(nearest, Vector2.Distance(c, new Vector2(k.x, k.z)));
                    if (nearest < 2f || !TryGround(c, field, out float y)) continue;

                    free++;
                    float score = nearest * 0.25f - extra * 2f;
                    if (score > best) { best = score; spot = new Vector3(c.x, y, c.y); }
                }
        }
        report.AppendLine($"Denenen yer: {tried}, boş: {free}");
        return free > 0;
    }

    private static bool TryGround(Vector2 c, Bounds field, out float y)
    {
        y = float.NegativeInfinity;
        foreach (RaycastHit h in Physics.RaycastAll(new Vector3(c.x, field.max.y + 4f, c.y), Vector3.down, 10f, ~0, QueryTriggerInteraction.Ignore))
            if (h.collider.GetComponentInParent<FarmGrid>() == null) y = Mathf.Max(y, h.point.y);
        return Mathf.Abs(y - field.center.y) < 0.8f; // tarlayla aynı düzlükte olmalı
    }
}
#endif
