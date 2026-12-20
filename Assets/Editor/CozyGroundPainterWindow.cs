using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

public class CozyGroundPainterWindow : EditorWindow
{
    public const string ShaderName = "Custom/StylizedGroundBlend";
    public const string DefaultSplatmapPath = "Assets/Art/Textures/T_IslandSplatmap.png";
    public const string DefaultMaterialPath = "Assets/Art/Materials/M_IslandGroundBlend.mat";
    public const int DefaultSplatResolution = 1024;

    private static readonly int PropSplatMap = Shader.PropertyToID("_SplatMap");
    private static readonly int PropMapOriginXZ = Shader.PropertyToID("_MapOriginXZ");
    private static readonly int PropMapSizeXZ = Shader.PropertyToID("_MapSizeXZ");

    private static readonly string[] LayerLabels =
    {
        "1: Çimen (Temizle)",
        "2: Patika (Toprak)",
        "3: Taş (Kasaba)",
        "4: Kum (Kumsal)"
    };

    private static readonly Color[] LayerGizmoColors =
    {
        new Color(0.45f, 0.85f, 0.38f, 0.95f), // 1: Grass
        new Color(0.76f, 0.53f, 0.32f, 0.95f), // 2: Dirt
        new Color(0.84f, 0.82f, 0.76f, 0.95f), // 3: Stone
        new Color(0.98f, 0.86f, 0.56f, 0.95f)  // 4: Sand
    };

    private bool paintModeEnabled = false;
    private Material targetMaterial;
    private int selectedLayer = 1; // 0: Grass, 1: Dirt, 2: Stone, 3: Sand

    private float brushRadius = 3.5f;
    private float brushStrength = 0.45f;
    private float brushSoftness = 0.55f;

    private bool isPaintingStroke = false;
    private Vector3 lastStrokeWorldPos;
    private bool hasLastStrokePos = false;
    private Vector3 lastHoverWorldPos;
    private bool hasHoverHit = false;
    private string statusMessage = "";

    [MenuItem("Tools/Cozy Ground Painter")]
    public static void ShowWindow()
    {
        CozyGroundPainterWindow win = GetWindow<CozyGroundPainterWindow>("Cozy Ground Painter");
        win.minSize = new Vector2(320f, 440f);
        win.Show();
    }

    [MenuItem("Tools/The Last Harvest/Initialize Cozy Ground Splatmap & Material")]
    public static void InitializeGroundAssetsAndBounds()
    {
        Texture2D splatTex = EnsureSplatmapTextureAsset(DefaultSplatmapPath, DefaultSplatResolution, forceResetToGrass: false);
        Material mat = EnsureGroundBlendMaterial(DefaultMaterialPath, splatTex);

        if (mat != null)
        {
            if (TryComputeSceneGroundBoundsXZ(out Vector2 originXZ, out Vector2 sizeXZ, out string boundsDetails))
            {
                mat.SetVector(PropMapOriginXZ, new Vector4(originXZ.x, originXZ.y, 0f, 0f));
                mat.SetVector(PropMapSizeXZ, new Vector4(sizeXZ.x, sizeXZ.y, 0f, 0f));
                EditorUtility.SetDirty(mat);
                AssetDatabase.SaveAssets();

                Debug.Log(
                    $"[CozyGroundPainter] Kurulum tamamlandı!\n" +
                    $"• Shader: {ShaderName}\n" +
                    $"• Splatmap: {DefaultSplatmapPath} ({DefaultSplatResolution}x{DefaultSplatResolution}, sRGB=false, Readable=true, Uncompressed)\n" +
                    $"• Materyal: {DefaultMaterialPath}\n" +
                    $"• Otomatik Ada XZ Sınırları: Origin=({originXZ.x:0.00}, {originXZ.y:0.00}), Size=({sizeXZ.x:0.00}, {sizeXZ.y:0.00})\n" +
                    $"• Ölçülen Objeler: {boundsDetails}"
                );
            }
            else
            {
                EditorUtility.SetDirty(mat);
                AssetDatabase.SaveAssets();
                Debug.LogWarning("[CozyGroundPainter] Sahne zemin sınırları hesaplanamadı, varsayılan _MapOriginXZ / _MapSizeXZ bırakıldı.");
            }
        }
    }

    void OnEnable()
    {
        if (targetMaterial == null)
        {
            targetMaterial = AssetDatabase.LoadAssetAtPath<Material>(DefaultMaterialPath);
        }

        SceneView.duringSceneGui -= OnSceneGUI;
        SceneView.duringSceneGui += OnSceneGUI;
        Undo.undoRedoPerformed -= OnUndoRedoPerformed;
        Undo.undoRedoPerformed += OnUndoRedoPerformed;
    }

    void OnDisable()
    {
        paintModeEnabled = false;
        isPaintingStroke = false;
        hasLastStrokePos = false;
        SceneView.duringSceneGui -= OnSceneGUI;
        Undo.undoRedoPerformed -= OnUndoRedoPerformed;
    }

    void OnUndoRedoPerformed()
    {
        Texture2D splatTex = GetWritableSplatTexture();
        if (splatTex != null)
        {
            splatTex.Apply(false, false);
            SaveSplatmapToDisk(splatTex, reimport: false);
            SceneView.RepaintAll();
        }
    }

    void OnGUI()
    {
        EditorGUILayout.Space(6);
        EditorGUILayout.LabelField("Cozy Ground Painter (4-Katman Splatmap)", EditorStyles.boldLabel);
        EditorGUILayout.Space(4);

        // 1. Boyama Modu Aç/Kapa
        Color prevBg = GUI.backgroundColor;
        GUI.backgroundColor = paintModeEnabled
            ? new Color(0.45f, 0.90f, 0.48f, 1f)
            : new Color(0.92f, 0.62f, 0.55f, 1f);

        string toggleLabel = paintModeEnabled
            ? "BOYAMA MODU: AÇIK (Kapatmak için tıkla)"
            : "BOYAMA MODU: KAPALI (Başlatmak için tıkla)";

        if (GUILayout.Button(toggleLabel, GUILayout.Height(34f)))
        {
            paintModeEnabled = !paintModeEnabled;
            isPaintingStroke = false;
            hasLastStrokePos = false;
            SceneView.RepaintAll();
        }
        GUI.backgroundColor = prevBg;

        EditorGUILayout.Space(8);

        // 2. Hedef Materyal & Ada Sınırları
        EditorGUILayout.LabelField("Hedef Materyal & Harita Sınırları", EditorStyles.boldLabel);
        targetMaterial = (Material)EditorGUILayout.ObjectField("Hedef Materyal", targetMaterial, typeof(Material), false);

        if (targetMaterial == null)
        {
            EditorGUILayout.HelpBox("M_IslandGroundBlend.mat atanmamış. Aşağıdan otomatik oluşturup bağlayabilirsin.", MessageType.Warning);
            if (GUILayout.Button("Varsayılan Splatmap & Materyali Oluştur / Yükle", GUILayout.Height(26f)))
            {
                InitializeGroundAssetsAndBounds();
                targetMaterial = AssetDatabase.LoadAssetAtPath<Material>(DefaultMaterialPath);
                statusMessage = "Splatmap ve M_IslandGroundBlend.mat hazırlandı.";
            }
        }
        else
        {
            Vector4 origin = targetMaterial.HasProperty(PropMapOriginXZ) ? targetMaterial.GetVector(PropMapOriginXZ) : Vector4.zero;
            Vector4 size = targetMaterial.HasProperty(PropMapSizeXZ) ? targetMaterial.GetVector(PropMapSizeXZ) : new Vector4(100f, 100f, 0f, 0f);
            EditorGUILayout.LabelField($"Origin XZ: ({origin.x:0.0}, {origin.y:0.0})   |   Size XZ: ({size.x:0.0}, {size.y:0.0})", EditorStyles.miniLabel);

            if (GUILayout.Button("Ada Sınırlarını Seçili Objelere Göre Hesapla", GUILayout.Height(26f)))
            {
                RecalculateBoundsFromSelectionOrScene();
            }
        }

        EditorGUILayout.Space(10);

        // 3. 4 Katman Seçici (1-4)
        EditorGUILayout.LabelField("Boyama Katmanı (Scene İçi Kısayol: 1 - 4)", EditorStyles.boldLabel);
        for (int i = 0; i < 4; i++)
        {
            bool isSelected = selectedLayer == i;
            GUI.backgroundColor = isSelected ? LayerGizmoColors[i] : Color.white;
            if (GUILayout.Button(isSelected ? $"▶ {LayerLabels[i]}" : LayerLabels[i], GUILayout.Height(26f)))
            {
                selectedLayer = i;
                SceneView.RepaintAll();
            }
        }
        GUI.backgroundColor = prevBg;

        EditorGUILayout.Space(10);

        // 4. Fırça Ayarları
        EditorGUILayout.LabelField("Fırça Ayarları", EditorStyles.boldLabel);
        brushRadius = EditorGUILayout.Slider("Fırça Boyutu (Radius)", brushRadius, 0.5f, 25f);
        brushStrength = EditorGUILayout.Slider("Güç (Strength)", brushStrength, 0.05f, 1f);
        brushSoftness = EditorGUILayout.Slider("Kenar Yumuşaklığı (Softness)", brushSoftness, 0.05f, 1f);

        EditorGUILayout.Space(10);

        // 5. Kayıt & Sıfırlama İşlemleri
        EditorGUILayout.LabelField("Splatmap İşlemleri", EditorStyles.boldLabel);
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("PNG Olarak Kaydet", GUILayout.Height(28f)))
        {
            Texture2D tex = GetWritableSplatTexture();
            if (tex != null)
            {
                SaveSplatmapToDisk(tex, reimport: true);
                statusMessage = "Splatmap PNG olarak diske kaydedildi.";
            }
            else
            {
                statusMessage = "Kaydedilecek geçerli Splatmap bulunamadı.";
            }
        }

        GUI.backgroundColor = new Color(0.95f, 0.55f, 0.52f, 1f);
        if (GUILayout.Button("Tüm Haritayı Çimenle Sıfırla", GUILayout.Height(28f)))
        {
            ConfirmAndResetSplatmapToGrass();
        }
        GUI.backgroundColor = prevBg;
        GUILayout.EndHorizontal();

        EditorGUILayout.Space(6);
        EditorGUILayout.HelpBox(
            "Kullanım:\n" +
            "• Boyama Modunu açın, 1-4 ile katman seçin.\n" +
            "• Sol Tık + Sürükle ile boyayın, Alt + Sürükle ile kamerayı döndürün.\n" +
            "• Fareyi bıraktığınızda PNG otomatik kaydedilir (Ctrl+Z Undo destekli).",
            MessageType.Info
        );

        if (!string.IsNullOrEmpty(statusMessage))
        {
            EditorGUILayout.HelpBox(statusMessage, MessageType.None);
        }
    }

    void OnSceneGUI(SceneView sceneView)
    {
        if (!paintModeEnabled || targetMaterial == null) return;

        Event e = Event.current;
        if (e == null) return;

        // 1-4 katman kısayolları (Alt/Ctrl/Cmd basılı değilken)
        if (e.type == EventType.KeyDown && !e.alt && !e.control && !e.command)
        {
            if (e.keyCode == KeyCode.Alpha1) { selectedLayer = 0; e.Use(); Repaint(); }
            else if (e.keyCode == KeyCode.Alpha2) { selectedLayer = 1; e.Use(); Repaint(); }
            else if (e.keyCode == KeyCode.Alpha3) { selectedLayer = 2; e.Use(); Repaint(); }
            else if (e.keyCode == KeyCode.Alpha4) { selectedLayer = 3; e.Use(); Repaint(); }
            else if (e.keyCode == KeyCode.LeftBracket) { brushRadius = Mathf.Max(0.5f, brushRadius - 0.5f); e.Use(); Repaint(); }
            else if (e.keyCode == KeyCode.RightBracket) { brushRadius = Mathf.Min(25f, brushRadius + 0.5f); e.Use(); Repaint(); }
        }

        // Alt basılıyken kamera dönüşüne kesinlikle müdahale etme
        if (e.alt) return;

        // Zemin objesini yanlışlıkla seçmeyi engelle
        int controlID = GUIUtility.GetControlID(FocusType.Passive);
        if (e.type == EventType.Layout)
        {
            HandleUtility.AddDefaultControl(controlID);
        }

        // Fare konumundan zemine ışın gönder (Physics.Raycast veya Y=0 düzlemi)
        Ray ray = HandleUtility.GUIPointToWorldRay(e.mousePosition);
        hasHoverHit = TryRaycastGround(ray, out lastHoverWorldPos, out Vector3 hitNormal);

        // Scene içi fırça halkası önizlemesi
        if (hasHoverHit)
        {
            Color discColor = LayerGizmoColors[Mathf.Clamp(selectedLayer, 0, 3)];
            Handles.color = discColor;
            Handles.DrawWireDisc(lastHoverWorldPos + hitNormal * 0.04f, hitNormal, brushRadius);

            float innerRadius = brushRadius * Mathf.Clamp01(1f - brushSoftness);
            if (innerRadius > 0.1f)
            {
                Handles.color = new Color(discColor.r, discColor.g, discColor.b, 0.45f);
                Handles.DrawWireDisc(lastHoverWorldPos + hitNormal * 0.04f, hitNormal, innerRadius);
            }
        }

        // Sol tık & sürükleme ile boyama
        if (e.button == 0)
        {
            if (e.type == EventType.MouseDown && hasHoverHit)
            {
                Texture2D splatTex = GetWritableSplatTexture();
                if (splatTex != null)
                {
                    Undo.RegisterCompleteObjectUndo(splatTex, "Cozy Ground Paint");
                    isPaintingStroke = true;
                    lastStrokeWorldPos = lastHoverWorldPos;
                    hasLastStrokePos = true;

                    PaintAtWorldPosition(splatTex, lastHoverWorldPos, brushStrength);
                    splatTex.Apply(false, false);
                    e.Use();
                }
            }
            else if (e.type == EventType.MouseDrag && isPaintingStroke && hasHoverHit)
            {
                Texture2D splatTex = GetWritableSplatTexture();
                if (splatTex != null)
                {
                    float stepSpacing = Mathf.Max(0.25f, brushRadius * 0.25f);
                    Vector3 fromPos = hasLastStrokePos ? lastStrokeWorldPos : lastHoverWorldPos;
                    float dist = Vector3.Distance(fromPos, lastHoverWorldPos);

                    if (dist >= stepSpacing)
                    {
                        int steps = Mathf.Clamp(Mathf.CeilToInt(dist / stepSpacing), 1, 24);
                        for (int s = 1; s <= steps; s++)
                        {
                            Vector3 samplePos = Vector3.Lerp(fromPos, lastHoverWorldPos, (float)s / steps);
                            PaintAtWorldPosition(splatTex, samplePos, brushStrength * 0.65f);
                        }
                        lastStrokeWorldPos = lastHoverWorldPos;
                        splatTex.Apply(false, false);
                    }
                    else
                    {
                        PaintAtWorldPosition(splatTex, lastHoverWorldPos, brushStrength * 0.35f);
                        splatTex.Apply(false, false);
                    }
                    e.Use();
                }
            }
            else if (e.type == EventType.MouseUp && isPaintingStroke)
            {
                isPaintingStroke = false;
                hasLastStrokePos = false;

                Texture2D splatTex = GetWritableSplatTexture();
                if (splatTex != null)
                {
                    SaveSplatmapToDisk(splatTex, reimport: false);
                    statusMessage = "Fırça darbesi PNG dosyasına kaydedildi.";
                    Repaint();
                }
                e.Use();
            }
        }

        if (e.type == EventType.MouseMove || e.type == EventType.MouseDrag)
        {
            sceneView.Repaint();
        }
    }

    bool TryRaycastGround(Ray ray, out Vector3 hitPoint, out Vector3 hitNormal)
    {
        RaycastHit[] hits = Physics.RaycastAll(ray, 500f, ~0, QueryTriggerInteraction.Ignore);
        if (hits != null && hits.Length > 0)
        {
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            for (int i = 0; i < hits.Length; i++)
            {
                Collider col = hits[i].collider;
                if (col == null) continue;
                // Deniz düzlemini atlayıp altındaki/yanındaki zemin collider'ına öncelik ver
                if (col.name.Equals("Sea", StringComparison.OrdinalIgnoreCase)) continue;

                hitPoint = hits[i].point;
                hitNormal = hits[i].normal.sqrMagnitude > 0.001f ? hits[i].normal : Vector3.up;
                return true;
            }
        }

        // Collider yoksa Y = 0 düzlemiyle kesişim al
        Plane groundPlane = new Plane(Vector3.up, Vector3.zero);
        if (groundPlane.Raycast(ray, out float enter))
        {
            hitPoint = ray.GetPoint(enter);
            hitNormal = Vector3.up;
            return true;
        }

        hitPoint = Vector3.zero;
        hitNormal = Vector3.up;
        return false;
    }

    void PaintAtWorldPosition(Texture2D splatTex, Vector3 worldPos, float effectiveStrength)
    {
        Vector4 originVec = targetMaterial.GetVector(PropMapOriginXZ);
        Vector4 sizeVec = targetMaterial.GetVector(PropMapSizeXZ);

        float originX = originVec.x;
        float originZ = originVec.y;
        float sizeX = Mathf.Max(0.01f, sizeVec.x);
        float sizeZ = Mathf.Max(0.01f, sizeVec.y);

        int texW = splatTex.width;
        int texH = splatTex.height;

        float centerU = (worldPos.x - originX) / sizeX;
        float centerV = (worldPos.z - originZ) / sizeZ;

        float radiusU = brushRadius / sizeX;
        float radiusV = brushRadius / sizeZ;

        int minX = Mathf.Clamp(Mathf.FloorToInt((centerU - radiusU) * texW), 0, texW - 1);
        int maxX = Mathf.Clamp(Mathf.CeilToInt((centerU + radiusU) * texW), 0, texW - 1);
        int minY = Mathf.Clamp(Mathf.FloorToInt((centerV - radiusV) * texH), 0, texH - 1);
        int maxY = Mathf.Clamp(Mathf.CeilToInt((centerV + radiusV) * texH), 0, texH - 1);

        int blockW = maxX - minX + 1;
        int blockH = maxY - minY + 1;
        if (blockW <= 0 || blockH <= 0) return;

        Color[] pixels = splatTex.GetPixels(minX, minY, blockW, blockH);
        float softness = Mathf.Clamp(brushSoftness, 0.05f, 1f);
        float innerRatio = 1f - softness;
        float safeRadius = Mathf.Max(0.01f, brushRadius);

        for (int py = 0; py < blockH; py++)
        {
            float v = (minY + py + 0.5f) / texH;
            float wz = originZ + v * sizeZ;
            float dz = wz - worldPos.z;

            for (int px = 0; px < blockW; px++)
            {
                float u = (minX + px + 0.5f) / texW;
                float wx = originX + u * sizeX;
                float dx = wx - worldPos.x;

                float distNorm = Mathf.Sqrt(dx * dx + dz * dz) / safeRadius;
                if (distNorm >= 1f) continue;

                float falloff = distNorm <= innerRatio
                    ? 1f
                    : 1f - SmoothStep01((distNorm - innerRatio) / Mathf.Max(0.001f, 1f - innerRatio));

                float delta = Mathf.Clamp01(falloff * effectiveStrength);
                if (delta <= 0.0001f) continue;

                int idx = py * blockW + px;
                Color c = pixels[idx];
                float r = c.r;
                float g = c.g;
                float b = c.b;

                if (selectedLayer == 0)
                {
                    // Katman 1: Çimen (Temizle -> R, G, B kanallarını yumuşakça 0'a çek)
                    float keep = 1f - delta;
                    r *= keep;
                    g *= keep;
                    b *= keep;
                }
                else if (selectedLayer == 1)
                {
                    // Katman 2: Patika (R)
                    r = Mathf.Lerp(r, 1f, delta);
                    float remain = Mathf.Max(0f, 1f - r);
                    float otherSum = g + b;
                    if (otherSum > remain && otherSum > 0.0001f)
                    {
                        float scale = remain / otherSum;
                        g *= scale;
                        b *= scale;
                    }
                }
                else if (selectedLayer == 2)
                {
                    // Katman 3: Taş (G)
                    g = Mathf.Lerp(g, 1f, delta);
                    float remain = Mathf.Max(0f, 1f - g);
                    float otherSum = r + b;
                    if (otherSum > remain && otherSum > 0.0001f)
                    {
                        float scale = remain / otherSum;
                        r *= scale;
                        b *= scale;
                    }
                }
                else if (selectedLayer == 3)
                {
                    // Katman 4: Kum (B)
                    b = Mathf.Lerp(b, 1f, delta);
                    float remain = Mathf.Max(0f, 1f - b);
                    float otherSum = r + g;
                    if (otherSum > remain && otherSum > 0.0001f)
                    {
                        float scale = remain / otherSum;
                        r *= scale;
                        g *= scale;
                    }
                }

                // R + G + B <= 1 ve Alpha = 1 garantisi
                float total = r + g + b;
                if (total > 1f)
                {
                    float inv = 1f / total;
                    r *= inv;
                    g *= inv;
                    b *= inv;
                }

                pixels[idx] = new Color(Mathf.Clamp01(r), Mathf.Clamp01(g), Mathf.Clamp01(b), 1f);
            }
        }

        splatTex.SetPixels(minX, minY, blockW, blockH, pixels);
    }

    Texture2D GetWritableSplatTexture()
    {
        if (targetMaterial == null || !targetMaterial.HasProperty(PropSplatMap))
            return null;

        Texture2D tex = targetMaterial.GetTexture(PropSplatMap) as Texture2D;
        if (tex == null) return null;

        if (!tex.isReadable)
        {
            string path = AssetDatabase.GetAssetPath(tex);
            if (!string.IsNullOrEmpty(path))
            {
                ConfigureSplatmapImporter(path);
                tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            }
        }

        return tex;
    }

    void RecalculateBoundsFromSelectionOrScene()
    {
        if (targetMaterial == null) return;

        Bounds combined = new Bounds();
        bool hasBounds = false;
        int counted = 0;

        GameObject[] selected = Selection.gameObjects;
        if (selected != null && selected.Length > 0)
        {
            for (int i = 0; i < selected.Length; i++)
            {
                if (selected[i] == null) continue;
                Renderer[] rends = selected[i].GetComponentsInChildren<Renderer>(true);
                for (int r = 0; r < rends.Length; r++)
                {
                    if (rends[r] == null) continue;
                    if (!hasBounds) { combined = rends[r].bounds; hasBounds = true; }
                    else combined.Encapsulate(rends[r].bounds);
                    counted++;
                }
            }
        }

        Vector2 originXZ;
        Vector2 sizeXZ;
        string details;

        if (hasBounds)
        {
            float pad = 2f;
            originXZ = new Vector2(combined.min.x - pad, combined.min.z - pad);
            sizeXZ = new Vector2(Mathf.Max(4f, combined.size.x + pad * 2f), Mathf.Max(4f, combined.size.z + pad * 2f));
            details = $"{counted} seçili renderer";
        }
        else if (!TryComputeSceneGroundBoundsXZ(out originXZ, out sizeXZ, out details))
        {
            statusMessage = "Sınır hesaplamak için sahnede uygun obje bulunamadı.";
            return;
        }

        Undo.RecordObject(targetMaterial, "Recalculate Ground Map Bounds");
        targetMaterial.SetVector(PropMapOriginXZ, new Vector4(originXZ.x, originXZ.y, 0f, 0f));
        targetMaterial.SetVector(PropMapSizeXZ, new Vector4(sizeXZ.x, sizeXZ.y, 0f, 0f));
        EditorUtility.SetDirty(targetMaterial);
        AssetDatabase.SaveAssets();

        statusMessage = $"Sınırlar güncellendi ({details}): Origin=({originXZ.x:0.0}, {originXZ.y:0.0}), Size=({sizeXZ.x:0.0}, {sizeXZ.y:0.0})";
        SceneView.RepaintAll();
    }

    void ConfirmAndResetSplatmapToGrass()
    {
        Texture2D tex = GetWritableSplatTexture();
        if (tex == null)
        {
            statusMessage = "Sıfırlanacak geçerli Splatmap bulunamadı.";
            return;
        }

        bool confirmed = EditorUtility.DisplayDialog(
            "Haritayı Çimenle Sıfırla",
            "Splatmap üzerindeki tüm patika, taş ve kum boyamaları silinip harita %100 Çimen olarak sıfırlanacaktır.\nDevam etmek istiyor musunuz?",
            "Evet, Sıfırla",
            "İptal"
        );
        if (!confirmed) return;

        Undo.RegisterCompleteObjectUndo(tex, "Reset Splatmap To Grass");
        Color[] black = new Color[tex.width * tex.height];
        Color grassBase = new Color(0f, 0f, 0f, 1f);
        for (int i = 0; i < black.Length; i++) black[i] = grassBase;

        tex.SetPixels(black);
        tex.Apply(false, false);
        SaveSplatmapToDisk(tex, reimport: false);
        statusMessage = "Tüm harita %100 Çimen olarak sıfırlandı ve PNG kaydedildi.";
        SceneView.RepaintAll();
    }

    static Texture2D EnsureSplatmapTextureAsset(string assetPath, int resolution, bool forceResetToGrass)
    {
        EnsureFolder(Path.GetDirectoryName(assetPath)?.Replace('\\', '/'));

        bool exists = File.Exists(assetPath);
        if (!exists || forceResetToGrass)
        {
            Texture2D tex = new Texture2D(resolution, resolution, TextureFormat.RGBA32, false, true);
            Color[] pixels = new Color[resolution * resolution];
            Color baseGrass = new Color(0f, 0f, 0f, 1f); // R=0, G=0, B=0, A=1 => %100 Çimen
            for (int i = 0; i < pixels.Length; i++) pixels[i] = baseGrass;

            tex.SetPixels(pixels);
            tex.Apply();
            byte[] png = tex.EncodeToPNG();
            DestroyImmediate(tex);

            File.WriteAllBytes(assetPath, png);
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
        }

        ConfigureSplatmapImporter(assetPath);
        return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
    }

    static void ConfigureSplatmapImporter(string assetPath)
    {
        TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
        if (importer == null) return;

        bool changed = false;
        if (!importer.isReadable) { importer.isReadable = true; changed = true; }
        if (importer.sRGBTexture) { importer.sRGBTexture = false; changed = true; }
        if (importer.wrapMode != TextureWrapMode.Clamp) { importer.wrapMode = TextureWrapMode.Clamp; changed = true; }
        if (importer.filterMode != FilterMode.Bilinear) { importer.filterMode = FilterMode.Bilinear; changed = true; }
        if (importer.textureCompression != TextureImporterCompression.Uncompressed)
        {
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            changed = true;
        }
        if (importer.mipmapEnabled) { importer.mipmapEnabled = false; changed = true; }
        if (importer.npotScale != TextureImporterNPOTScale.None) { importer.npotScale = TextureImporterNPOTScale.None; changed = true; }

        if (changed)
        {
            importer.SaveAndReimport();
        }
    }

    static Material EnsureGroundBlendMaterial(string assetPath, Texture2D splatTex)
    {
        Shader shader = Shader.Find(ShaderName);
        if (shader == null)
        {
            Debug.LogError($"[CozyGroundPainter] '{ShaderName}' shader'ı bulunamadı!");
            return null;
        }

        EnsureFolder(Path.GetDirectoryName(assetPath)?.Replace('\\', '/'));

        Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, assetPath);
        }
        else if (mat.shader != shader)
        {
            mat.shader = shader;
        }

        if (splatTex != null)
        {
            mat.SetTexture(PropSplatMap, splatTex);
        }

        // Cozy / Ghibli pastel varsayılan 4 katman renkleri
        mat.SetColor("_Layer1Color", new Color(0.50f, 0.72f, 0.38f, 1f)); // Pastel Çimen Yeşili
        mat.SetColor("_Layer2Color", new Color(0.66f, 0.49f, 0.34f, 1f)); // Sıcak Toprak Patika
        mat.SetColor("_Layer3Color", new Color(0.77f, 0.74f, 0.68f, 1f)); // Açık Sıcak Taş
        mat.SetColor("_Layer4Color", new Color(0.94f, 0.86f, 0.71f, 1f)); // Krem Kumsal
        mat.enableInstancing = true;

        EditorUtility.SetDirty(mat);
        return mat;
    }

    static void SaveSplatmapToDisk(Texture2D splatTex, bool reimport)
    {
        if (splatTex == null) return;

        string assetPath = AssetDatabase.GetAssetPath(splatTex);
        if (string.IsNullOrEmpty(assetPath))
            assetPath = DefaultSplatmapPath;

        byte[] png = splatTex.EncodeToPNG();
        File.WriteAllBytes(assetPath, png);

        if (reimport)
        {
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            ConfigureSplatmapImporter(assetPath);
        }
    }

    static bool TryComputeSceneGroundBoundsXZ(out Vector2 originXZ, out Vector2 sizeXZ, out string details)
    {
        originXZ = new Vector2(-50f, -50f);
        sizeXZ = new Vector2(120f, 120f);
        details = "";

        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid()) return false;

        List<string> foundNames = new List<string>();
        Bounds combined = new Bounds();
        bool hasBounds = false;

        GameObject[] roots = scene.GetRootGameObjects();
        for (int r = 0; r < roots.Length; r++)
        {
            if (roots[r] == null) continue;
            Renderer[] renderers = roots[r].GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer rend = renderers[i];
                if (rend == null || !rend.enabled) continue;

                string objName = rend.gameObject.name;
                // Denizi hariç tut
                if (objName.Equals("Sea", StringComparison.OrdinalIgnoreCase) ||
                    objName.Equals("Ocean", StringComparison.OrdinalIgnoreCase) ||
                    objName.Equals("Water", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                Bounds b = rend.bounds;
                bool isNamedGround =
                    objName.IndexOf("Ground", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    objName.IndexOf("Terrain", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    objName.IndexOf("Floor", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    objName.IndexOf("Island", StringComparison.OrdinalIgnoreCase) >= 0;

                // Büyük yatay zemin yüzeylerini veya açıkça adlandırılmış zeminleri kapsa
                bool isLargeHorizontalGround = (b.size.x >= 12f && b.size.z >= 12f && b.size.y <= 10f);

                if (isNamedGround || isLargeHorizontalGround)
                {
                    if (!hasBounds) { combined = b; hasBounds = true; }
                    else combined.Encapsulate(b);

                    if (foundNames.Count < 8)
                        foundNames.Add($"{objName} [{b.min.x:0.0}..{b.max.x:0.0}, {b.min.z:0.0}..{b.max.z:0.0}]");
                }
            }
        }

        // Eğer hiç büyük zemin bulunamadıysa Farm + TownRoot kapsayıcı sınırlarını al
        if (!hasBounds)
        {
            for (int r = 0; r < roots.Length; r++)
            {
                if (roots[r] == null) continue;
                if (roots[r].name.IndexOf("Farm", StringComparison.OrdinalIgnoreCase) < 0 &&
                    roots[r].name.IndexOf("Town", StringComparison.OrdinalIgnoreCase) < 0)
                    continue;

                Renderer[] renderers = roots[r].GetComponentsInChildren<Renderer>(true);
                for (int i = 0; i < renderers.Length; i++)
                {
                    if (renderers[i] == null) continue;
                    if (!hasBounds) { combined = renderers[i].bounds; hasBounds = true; }
                    else combined.Encapsulate(renderers[i].bounds);
                }
                foundNames.Add(roots[r].name);
            }
        }

        if (!hasBounds) return false;

        float padding = 4f;
        originXZ = new Vector2(combined.min.x - padding, combined.min.z - padding);
        sizeXZ = new Vector2(
            Mathf.Max(10f, combined.size.x + padding * 2f),
            Mathf.Max(10f, combined.size.z + padding * 2f)
        );
        details = string.Join(", ", foundNames);
        return true;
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

    static float SmoothStep01(float t)
    {
        t = Mathf.Clamp01(t);
        return t * t * (3f - 2f * t);
    }
}
