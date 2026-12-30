#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class StoneWellGenerator
{
    private const string MeshFolder = "Assets/Art/Models/Generated";
    private const string MatFolder = "Assets/Art/Materials/GeneratedWell";
    private const string TownStoneDir = "Assets/Art/Textures/Ground/Town Stone";

    private const string StonesMeshPath = MeshFolder + "/StoneWell_Stones.asset";
    private const string CoreMeshPath = MeshFolder + "/StoneWell_Core.asset";
    private const string WaterMeshPath = MeshFolder + "/StoneWell_Water.asset";

    [MenuItem("Tools/The Last Harvest/Generate 3D Stone Well")]
    public static string GenerateAndPlaceInIslandScene()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (scene.name != "IslandScene")
        {
            scene = EditorSceneManager.OpenScene("Assets/Scenes/IslandScene.unity", OpenSceneMode.Single);
        }

        GameObject wellRoot = GameObject.Find("Well");
        if (wellRoot == null)
        {
            Debug.LogError("[StoneWellGenerator] IslandScene içinde 'Well' objesi bulunamadı.");
            return "ERROR: Well not found";
        }

        Transform oldCylinderTf = wellRoot.transform.Find("Cylinder");
        MeshRenderer oldCylinderRend = oldCylinderTf != null ? oldCylinderTf.GetComponent<MeshRenderer>() : null;

        // Mevcut kuyu gövdesinin gerçek dünya merkezini ve zemin yüksekliğini al
        MeshRenderer wellRootRend = wellRoot.GetComponent<MeshRenderer>();
        Vector3 centerSource;
        if (wellRootRend != null)
            centerSource = wellRootRend.bounds.center;
        else if (oldCylinderRend != null)
            centerSource = oldCylinderRend.bounds.center;
        else
            centerSource = wellRoot.transform.position;

        float groundY = 0f;
        RaycastHit[] hits = Physics.RaycastAll(new Vector3(centerSource.x, 3f, centerSource.z), Vector3.down, 10f);
        float bestY = float.NegativeInfinity;
        for (int i = 0; i < hits.Length; i++)
        {
            Collider col = hits[i].collider;
            if (col == null || col.isTrigger) continue;
            if (col.transform == wellRoot.transform || col.transform.IsChildOf(wellRoot.transform)) continue;
            if (hits[i].point.y > bestY)
            {
                bestY = hits[i].point.y;
                groundY = bestY;
            }
        }

        float baseY = groundY - 0.04f; // zemine 4cm gömülü; havada kalma riski yok
        Vector3 worldCenter = new Vector3(centerSource.x, baseY, centerSource.z);

        // Well.fbx tuğla gövdesini (y=-0.06..0.96, r=0.690..0.917) dıştan, üstten ve içten
        // Z-fighting olmadan tamamen saran ölçüler (ahşap çatı, direkler, çıkrık, ip ve kova korunur)
        float radius = 0.98f;
        float height = 1.01f;

        EnsureFolder(MeshFolder);
        EnsureFolder(MatFolder);

        // 1. PBR Materyaller (Town Stone PBR dokularıyla 3 ton varyasyonu + harç + su)
        Material matA, matB, matC, matMortar, matWater;
        CreateOrUpdateMaterials(out matA, out matB, out matC, out matMortar, out matWater);

        // 2. Kalıcı Mesh Asset'leri
        Mesh stonesMesh = BuildStaggeredStonesMesh(radius, height);
        Mesh coreMesh = BuildCoreMortarMesh(radius, height);
        Mesh waterMesh = BuildWaterDiskMesh(radius, height);

        SaveOrReplaceMeshAsset(stonesMesh, StonesMeshPath);
        SaveOrReplaceMeshAsset(coreMesh, CoreMeshPath);
        SaveOrReplaceMeshAsset(waterMesh, WaterMeshPath);
        AssetDatabase.SaveAssets();

        Mesh loadedStones = AssetDatabase.LoadAssetAtPath<Mesh>(StonesMeshPath);
        Mesh loadedCore = AssetDatabase.LoadAssetAtPath<Mesh>(CoreMeshPath);
        Mesh loadedWater = AssetDatabase.LoadAssetAtPath<Mesh>(WaterMeshPath);

        // 3. Eski düz silindirin yalnızca MeshRenderer'ını kapat (collider, çatı, kova, [E] etkileşimi korunur)
        if (oldCylinderRend != null)
        {
            oldCylinderRend.enabled = false;
            EditorUtility.SetDirty(oldCylinderRend);
        }

        // 4. Custom_StoneWell_3D objesini Well altına yerleştir (mevcut varsa yenile)
        Transform existing = wellRoot.transform.Find("Custom_StoneWell_3D");
        if (existing != null) Object.DestroyImmediate(existing.gameObject);

        GameObject customRoot = new GameObject("Custom_StoneWell_3D");
        customRoot.transform.position = new Vector3(worldCenter.x, baseY, worldCenter.z);
        customRoot.transform.rotation = Quaternion.identity;
        customRoot.transform.localScale = Vector3.one;
        // Parent'a dünya dönüşümünü koruyarak bağla (Well kökünün non-unit ölçeğini otomatik telafi eder)
        customRoot.transform.SetParent(wellRoot.transform, true);

        CreateMeshChild(customRoot.transform, "StoneWell_Stones", loadedStones, new[] { matA, matB, matC });
        CreateMeshChild(customRoot.transform, "StoneWell_Core", loadedCore, new[] { matMortar });
        CreateMeshChild(customRoot.transform, "StoneWell_Water", loadedWater, new[] { matWater });

        EditorUtility.SetDirty(wellRoot);
        EditorSceneManager.MarkSceneDirty(scene);

        string summary = $"OK: Custom_StoneWell_3D placed at ({worldCenter.x:F2}, {baseY:F2}, {worldCenter.z:F2}) r={radius:F2} h={height:F2}";
        Debug.Log("[StoneWellGenerator] " + summary);
        return summary;
    }

    static void CreateMeshChild(Transform parent, string name, Mesh mesh, Material[] mats)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = Vector3.zero;
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = Vector3.one;

        MeshFilter mf = go.AddComponent<MeshFilter>();
        mf.sharedMesh = mesh;
        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterials = mats;
    }

    // ---------------------------------------------------------------- PBR Materyaller

    static void CreateOrUpdateMaterials(out Material matA, out Material matB, out Material matC, out Material matMortar, out Material matWater)
    {
        Texture2D albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(TownStoneDir + "/PavingStones153_1K-PNG_Color.png");
        Texture2D normal = AssetDatabase.LoadAssetAtPath<Texture2D>(TownStoneDir + "/PavingStones153_1K-PNG_NormalGL.png");
        Texture2D ao = AssetDatabase.LoadAssetAtPath<Texture2D>(TownStoneDir + "/PavingStones153_1K-PNG_AmbientOcclusion.png");

        if (normal != null)
        {
            TextureImporter ni = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(normal)) as TextureImporter;
            if (ni != null && ni.textureType != TextureImporterType.NormalMap)
            {
                ni.textureType = TextureImporterType.NormalMap;
                ni.SaveAndReimport();
            }
        }

        Shader lit = Shader.Find("Universal Render Pipeline/Lit");
        if (lit == null) lit = Shader.Find("Standard");

        matA = SaveOrUpdateStoneMat(MatFolder + "/M_WellStone_A.mat", lit, albedo, normal, ao, new Color(0.84f, 0.81f, 0.75f, 1f), 0.22f);
        matB = SaveOrUpdateStoneMat(MatFolder + "/M_WellStone_B.mat", lit, albedo, normal, ao, new Color(0.68f, 0.66f, 0.62f, 1f), 0.18f);
        matC = SaveOrUpdateStoneMat(MatFolder + "/M_WellStone_C.mat", lit, albedo, normal, ao, new Color(0.76f, 0.70f, 0.61f, 1f), 0.25f);

        matMortar = LoadOrCreateMat(MatFolder + "/M_WellMortar.mat", lit);
        SetLitColor(matMortar, new Color(0.36f, 0.33f, 0.29f, 1f));
        SetFloatIfHas(matMortar, "_Smoothness", 0.08f);
        SetFloatIfHas(matMortar, "_Metallic", 0f);
        EditorUtility.SetDirty(matMortar);

        matWater = LoadOrCreateMat(MatFolder + "/M_WellWater.mat", lit);
        SetLitColor(matWater, new Color(0.06f, 0.24f, 0.28f, 1f));
        SetFloatIfHas(matWater, "_Smoothness", 0.92f);
        SetFloatIfHas(matWater, "_Metallic", 0.12f);
        EditorUtility.SetDirty(matWater);
    }

    static Material SaveOrUpdateStoneMat(string path, Shader shader, Texture2D albedo, Texture2D normal, Texture2D ao, Color tint, float smoothness)
    {
        Material m = LoadOrCreateMat(path, shader);
        SetLitColor(m, tint);
        if (albedo != null)
        {
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", albedo);
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", albedo);
        }
        if (normal != null && m.HasProperty("_BumpMap"))
        {
            m.EnableKeyword("_NORMALMAP");
            m.SetTexture("_BumpMap", normal);
            SetFloatIfHas(m, "_BumpScale", 1.05f);
        }
        if (ao != null && m.HasProperty("_OcclusionMap"))
        {
            m.SetTexture("_OcclusionMap", ao);
            SetFloatIfHas(m, "_OcclusionStrength", 0.65f);
        }
        SetFloatIfHas(m, "_Smoothness", smoothness);
        SetFloatIfHas(m, "_Metallic", 0f);
        EditorUtility.SetDirty(m);
        return m;
    }

    static Material LoadOrCreateMat(string path, Shader shader)
    {
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(shader);
            AssetDatabase.CreateAsset(m, path);
        }
        else if (m.shader != shader)
        {
            m.shader = shader;
        }
        return m;
    }

    static void SetLitColor(Material m, Color c)
    {
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        if (m.HasProperty("_Color")) m.SetColor("_Color", c);
    }

    static void SetFloatIfHas(Material m, string prop, float val)
    {
        if (m.HasProperty(prop)) m.SetFloat(prop, val);
    }

    // ---------------------------------------------------------------- Mesh Üretimi

    static Mesh BuildStaggeredStonesMesh(float outerRadius, float totalHeight)
    {
        var verts = new List<Vector3>();
        var norms = new List<Vector3>();
        var uvs = new List<Vector2>();
        var subTris = new List<int>[] { new List<int>(), new List<int>(), new List<int>() };

        var rng = new System.Random(20261230);

        float copingHeight = 0.13f;
        float wallHeight = Mathf.Max(0.45f, totalHeight - copingHeight);
        int rows = 6;
        int stonesPerRow = 13;
        float rowH = wallHeight / rows;
        float midRadius = outerRadius - 0.05f;

        // 6 sıra şaşırtmalı pahlı 3B taş örgüsü
        for (int r = 0; r < rows; r++)
        {
            float rowCenterY = (r + 0.5f) * rowH;
            float angleStep = (Mathf.PI * 2f) / stonesPerRow;
            float stagger = (r % 2 == 1) ? angleStep * 0.5f : 0f;

            for (int s = 0; s < stonesPerRow; s++)
            {
                float ang = s * angleStep + stagger + NextRange(rng, -0.015f, 0.015f);
                float outerArc = 2f * Mathf.PI * (midRadius + 0.07f) / stonesPerRow;

                float w = outerArc * NextRange(rng, 0.96f, 1.03f);
                float h = rowH * NextRange(rng, 0.93f, 1.01f);
                float d = 0.16f * NextRange(rng, 0.94f, 1.12f);
                float radialJitter = NextRange(rng, -0.008f, 0.022f);

                Vector3 center = new Vector3(
                    Mathf.Sin(ang) * (midRadius + radialJitter),
                    rowCenterY + NextRange(rng, -0.005f, 0.005f),
                    Mathf.Cos(ang) * (midRadius + radialJitter)
                );

                Quaternion rot = Quaternion.Euler(
                    NextRange(rng, -1.8f, 1.8f),
                    ang * Mathf.Rad2Deg,
                    NextRange(rng, -1.5f, 1.5f)
                );

                int matIdx = rng.Next(0, 3);
                Vector2 uvOff = new Vector2(NextRange(rng, 0f, 1f), NextRange(rng, 0f, 1f));
                AddBeveledBox(verts, norms, uvs, subTris[matIdx], center, rot, new Vector3(w, h, d), 0.16f, uvOff);
            }
        }

        // Üst kapak taş halkası (Coping Stones) — r=0.64..1.03 aralığını tam kapatan yassı taşlar
        int copingCount = 14;
        float copingStep = (Mathf.PI * 2f) / copingCount;
        float copingDepth = 0.39f;
        float copingRadius = 0.835f;
        float copingCenterY = wallHeight + copingHeight * 0.5f;

        for (int c = 0; c < copingCount; c++)
        {
            float ang = c * copingStep;
            float outerArc = 2f * Mathf.PI * 1.03f / copingCount;
            float w = outerArc * 0.99f;
            float h = copingHeight * NextRange(rng, 0.97f, 1.03f);
            float d = copingDepth;

            Vector3 center = new Vector3(
                Mathf.Sin(ang) * copingRadius,
                copingCenterY,
                Mathf.Cos(ang) * copingRadius
            );
            Quaternion rot = Quaternion.Euler(NextRange(rng, -0.6f, 0.6f), ang * Mathf.Rad2Deg, NextRange(rng, -0.6f, 0.6f));
            int matIdx = (c % 3 == 0) ? 0 : rng.Next(0, 3);
            Vector2 uvOff = new Vector2(NextRange(rng, 0f, 1f), NextRange(rng, 0f, 1f));
            AddBeveledBox(verts, norms, uvs, subTris[matIdx], center, rot, new Vector3(w, h, d), 0.12f, uvOff);
        }

        Mesh mesh = new Mesh();
        mesh.name = "StoneWell_Stones";
        mesh.indexFormat = verts.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
        mesh.SetVertices(verts);
        mesh.SetNormals(norms);
        mesh.SetUVs(0, uvs);
        mesh.subMeshCount = 3;
        for (int i = 0; i < 3; i++) mesh.SetTriangles(subTris[i], i);
        mesh.RecalculateBounds();
        return mesh;
    }

    // Pahlı (beveled) taş blok: 6 ana yüz + üst/alt kenar pahı için temiz flat-shaded/crisp normal'lı kutu
    static void AddBeveledBox(List<Vector3> verts, List<Vector3> norms, List<Vector2> uvs, List<int> tris, Vector3 center, Quaternion rot, Vector3 size, float bevelFrac, Vector2 uvOffset)
    {
        float hx = size.x * 0.5f;
        float hy = size.y * 0.5f;
        float hz = size.z * 0.5f;
        float b = Mathf.Min(hx, Mathf.Min(hy, hz)) * Mathf.Clamp(bevelFrac, 0.05f, 0.35f);

        // Üst ve alt yüzü hafifçe içeri çekerek pahlı (chamfered) taş formu ver
        Vector3[] top =
        {
            new Vector3(-hx + b, hy, -hz + b),
            new Vector3( hx - b, hy, -hz + b),
            new Vector3( hx - b, hy,  hz - b),
            new Vector3(-hx + b, hy,  hz - b)
        };
        Vector3[] midTop =
        {
            new Vector3(-hx, hy - b, -hz),
            new Vector3( hx, hy - b, -hz),
            new Vector3( hx, hy - b,  hz),
            new Vector3(-hx, hy - b,  hz)
        };
        Vector3[] midBot =
        {
            new Vector3(-hx, -hy + b, -hz),
            new Vector3( hx, -hy + b, -hz),
            new Vector3( hx, -hy + b,  hz),
            new Vector3(-hx, -hy + b,  hz)
        };
        Vector3[] bot =
        {
            new Vector3(-hx + b, -hy, -hz + b),
            new Vector3( hx - b, -hy, -hz + b),
            new Vector3( hx - b, -hy,  hz - b),
            new Vector3(-hx + b, -hy,  hz - b)
        };

        // Üst & Alt yüzler
        AddQuad(verts, norms, uvs, tris, center, rot, top[3], top[2], top[1], top[0], size.x, size.z, uvOffset);
        AddQuad(verts, norms, uvs, tris, center, rot, bot[0], bot[1], bot[2], bot[3], size.x, size.z, uvOffset);

        // 4 yan yüz + üst/alt pah şeritleri
        for (int i = 0; i < 4; i++)
        {
            int next = (i + 1) % 4;
            float sideW = (i % 2 == 0) ? size.x : size.z;
            // Ana yan yüz
            AddQuad(verts, norms, uvs, tris, center, rot, midBot[i], midTop[i], midTop[next], midBot[next], sideW, size.y - 2f * b, uvOffset);
            // Üst pah
            AddQuad(verts, norms, uvs, tris, center, rot, midTop[i], top[i], top[next], midTop[next], sideW, b * 1.4f, uvOffset);
            // Alt pah
            AddQuad(verts, norms, uvs, tris, center, rot, bot[i], midBot[i], midBot[next], bot[next], sideW, b * 1.4f, uvOffset);
        }
    }

    static void AddQuad(List<Vector3> verts, List<Vector3> norms, List<Vector2> uvs, List<int> tris, Vector3 center, Quaternion rot, Vector3 a, Vector3 b, Vector3 c, Vector3 d, float uScale, float vScale, Vector2 uvOffset)
    {
        Vector3 wa = center + rot * a;
        Vector3 wb = center + rot * b;
        Vector3 wc = center + rot * c;
        Vector3 wd = center + rot * d;

        Vector3 n = Vector3.Cross(wb - wa, wc - wa).normalized;
        int start = verts.Count;

        verts.Add(wa); verts.Add(wb); verts.Add(wc); verts.Add(wd);
        norms.Add(n); norms.Add(n); norms.Add(n); norms.Add(n);

        // Her taş bloğunda tek bir doğal taş dokusu okunsun (minik tuğla ızgarası yerine)
        float uvMult = 0.28f;
        uvs.Add(uvOffset + new Vector2(0f, 0f));
        uvs.Add(uvOffset + new Vector2(0f, vScale * uvMult));
        uvs.Add(uvOffset + new Vector2(uScale * uvMult, vScale * uvMult));
        uvs.Add(uvOffset + new Vector2(uScale * uvMult, 0f));

        tris.Add(start + 0); tris.Add(start + 1); tris.Add(start + 2);
        tris.Add(start + 0); tris.Add(start + 2); tris.Add(start + 3);
    }

    static Mesh BuildCoreMortarMesh(float outerRadius, float totalHeight)
    {
        var verts = new List<Vector3>();
        var norms = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();

        int segs = 28;
        float coreOuterR = 0.935f; // eski tuğla dışı (0.917) dışında, yeni taşlar (0.98) içinde
        float coreInnerR = 0.660f; // eski tuğla içi (0.690) içinde
        float coreH = totalHeight - 0.04f;

        // Dış harç silindiri (taş aralarından boşluk görünmesini engeller)
        AddCylinderWall(verts, norms, uvs, tris, coreOuterR, 0f, coreH, segs, outward: true);
        // İç kuyu duvarı (kuyunun içine bakınca koyu taş/harç duvar)
        AddCylinderWall(verts, norms, uvs, tris, coreInnerR, 0f, coreH, segs, outward: false);

        Mesh mesh = new Mesh();
        mesh.name = "StoneWell_Core";
        mesh.SetVertices(verts);
        mesh.SetNormals(norms);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateBounds();
        return mesh;
    }

    static void AddCylinderWall(List<Vector3> verts, List<Vector3> norms, List<Vector2> uvs, List<int> tris, float radius, float y0, float y1, int segs, bool outward)
    {
        int baseIdx = verts.Count;
        for (int i = 0; i <= segs; i++)
        {
            float u = i / (float)segs;
            float ang = u * Mathf.PI * 2f;
            float s = Mathf.Sin(ang);
            float c = Mathf.Cos(ang);
            Vector3 n = outward ? new Vector3(s, 0f, c) : new Vector3(-s, 0f, -c);

            verts.Add(new Vector3(s * radius, y0, c * radius));
            norms.Add(n);
            uvs.Add(new Vector2(u * 4f, 0f));

            verts.Add(new Vector3(s * radius, y1, c * radius));
            norms.Add(n);
            uvs.Add(new Vector2(u * 4f, 1f));
        }

        for (int i = 0; i < segs; i++)
        {
            int i0 = baseIdx + i * 2;
            int i1 = i0 + 1;
            int i2 = i0 + 2;
            int i3 = i0 + 3;
            if (outward)
            {
                tris.Add(i0); tris.Add(i3); tris.Add(i1);
                tris.Add(i0); tris.Add(i2); tris.Add(i3);
            }
            else
            {
                tris.Add(i0); tris.Add(i1); tris.Add(i3);
                tris.Add(i0); tris.Add(i3); tris.Add(i2);
            }
        }
    }

    static Mesh BuildWaterDiskMesh(float outerRadius, float totalHeight)
    {
        var verts = new List<Vector3>();
        var norms = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();

        int segs = 28;
        float r = 0.665f;
        float y = totalHeight * 0.66f;

        verts.Add(new Vector3(0f, y, 0f));
        norms.Add(Vector3.up);
        uvs.Add(new Vector2(0.5f, 0.5f));

        for (int i = 0; i <= segs; i++)
        {
            float ang = (i / (float)segs) * Mathf.PI * 2f;
            float s = Mathf.Sin(ang);
            float c = Mathf.Cos(ang);
            verts.Add(new Vector3(s * r, y, c * r));
            norms.Add(Vector3.up);
            uvs.Add(new Vector2(0.5f + s * 0.5f, 0.5f + c * 0.5f));
        }

        for (int i = 1; i <= segs; i++)
        {
            tris.Add(0);
            tris.Add(i);
            tris.Add(i + 1);
        }

        Mesh mesh = new Mesh();
        mesh.name = "StoneWell_Water";
        mesh.SetVertices(verts);
        mesh.SetNormals(norms);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateBounds();
        return mesh;
    }

    static float NextRange(System.Random rng, float min, float max) => min + (float)rng.NextDouble() * (max - min);

    static void SaveOrReplaceMeshAsset(Mesh mesh, string assetPath)
    {
        Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
        if (existing != null)
        {
            EditorUtility.CopySerialized(mesh, existing);
            EditorUtility.SetDirty(existing);
        }
        else
        {
            AssetDatabase.CreateAsset(mesh, assetPath);
        }
    }

    static void EnsureFolder(string assetPath)
    {
        if (AssetDatabase.IsValidFolder(assetPath)) return;
        string[] parts = assetPath.Split('/');
        string current = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = current + "/" + parts[i];
            if (!AssetDatabase.IsValidFolder(next))
            {
                AssetDatabase.CreateFolder(current, parts[i]);
            }
            current = next;
        }
    }
}
#endif
