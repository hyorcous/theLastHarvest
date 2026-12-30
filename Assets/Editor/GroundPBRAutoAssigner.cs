using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

public static class GroundPBRAutoAssigner
{
    public const string GroundPBRFolder = "Assets/Art/Textures/GroundPBR";
    public const string GroundFallbackFolder = "Assets/Art/Textures/Ground";

    private static readonly string[] TargetMaterialPaths =
    {
        "Assets/Art/Materials/M_FarmGround_StoryBlend.mat",
        "Assets/Resources/Environment/M_TownGround_StoryBlend.mat",
        "Assets/Art/Materials/M_IslandGroundBlend.mat"
    };

    private enum GroundLayer
    {
        None,
        DrySoil,
        DirtPath,
        Moss,
        LushGrass,
        Stone,
        Sand
    }

    private enum MapType
    {
        None,
        Albedo,
        Normal,
        Roughness
    }

    [MenuItem("Tools/The Last Harvest/Auto-Assign Ground PBR Textures")]
    public static void MenuAutoAssign()
    {
        AutoAssignAll(showDialog: true);
    }

    public static void AutoAssignAll(bool showDialog = true)
    {
        EnsureFolderExists(GroundPBRFolder);

        var scanFolders = new List<string>();
        // Önce fallback klasörü taransın ki GroundPBR içindeki dosyalar varsa üzerine yazsın (yüksek öncelik)
        if (AssetDatabase.IsValidFolder(GroundFallbackFolder))
            scanFolders.Add(GroundFallbackFolder);
        if (AssetDatabase.IsValidFolder(GroundPBRFolder))
            scanFolders.Add(GroundPBRFolder);

        var assignedMap = new Dictionary<(GroundLayer layer, MapType type), Texture2D>();
        var assignedPaths = new Dictionary<(GroundLayer layer, MapType type), string>();
        int totalFound = 0;
        int reimportedCount = 0;

        foreach (string folder in scanFolders)
        {
            string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { folder });
            if (guids == null || guids.Length == 0) continue;

            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (string.IsNullOrEmpty(path)) continue;

                string fileName = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
                string fullKey = path.Replace('\\', '/').ToLowerInvariant();

                // Displacement / AmbientOcclusion / DirectX normal dosyalarını ve önizleme küçük resimlerini atla
                if (fileName.Contains("displacement") || fileName.Contains("ambientocclusion") || fileName.Contains("_ao") || fileName.Contains("normaldx"))
                    continue;

                MapType mapType = ClassifyMapType(fileName);
                if (mapType == MapType.None)
                    continue;

                GroundLayer layer = ClassifyLayer(fullKey);
                if (layer == GroundLayer.None)
                    continue;

                totalFound++;
                if (ConfigureTextureImporter(path, mapType))
                    reimportedCount++;

                Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                if (tex != null)
                {
                    assignedMap[(layer, mapType)] = tex;
                    assignedPaths[(layer, mapType)] = path;
                }
            }
        }

        if (assignedMap.Count == 0)
        {
            string msg =
                $"'{GroundPBRFolder}' ve '{GroundFallbackFolder}' klasörlerinde eşleşen PBR doku bulunamadı.\n" +
                "DrySoil / DirtPath / Moss / LushGrass / Stone / Sand için Color/Albedo, NormalGL ve Roughness PNG/JPG dosyalarını ekleyin.";
            Debug.Log("[GroundPBRAutoAssigner] " + msg);
            if (showDialog)
                EditorUtility.DisplayDialog("Ground PBR Auto-Assign", msg, "Tamam");
            return;
        }

        // Özel kum (Sand) dokusu yoksa DirtPath dokularını kum için yedek olarak kullan
        foreach (MapType mt in new[] { MapType.Albedo, MapType.Normal, MapType.Roughness })
        {
            if (!assignedMap.ContainsKey((GroundLayer.Sand, mt)) && assignedMap.TryGetValue((GroundLayer.DirtPath, mt), out Texture2D pathFallback))
            {
                assignedMap[(GroundLayer.Sand, mt)] = pathFallback;
                assignedPaths[(GroundLayer.Sand, mt)] = assignedPaths[(GroundLayer.DirtPath, mt)] + " (fallback)";
            }
        }

        int totalSlotsAssigned = 0;
        var updatedMaterials = new List<string>();

        foreach (string matPath in TargetMaterialPaths)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null) continue;

            int matChanges = AssignToMaterial(mat, assignedMap);
            if (matChanges > 0)
            {
                EditorUtility.SetDirty(mat);
                updatedMaterials.Add($"{Path.GetFileName(matPath)} ({matChanges} slot)");
                totalSlotsAssigned += matChanges;
            }
        }

        AssetDatabase.SaveAssets();

        var lines = new List<string>
        {
            $"Bulunan eşleşen harita: {totalFound}",
            $"Import ayarı güncellenen: {reimportedCount}",
            $"Atanan materyal slotu: {totalSlotsAssigned}",
            $"Güncellenen materyaller: {(updatedMaterials.Count > 0 ? string.Join(", ", updatedMaterials) : "Tümü güncel")}"
        };
        foreach (var kv in assignedPaths)
        {
            lines.Add($"  • {kv.Key.layer} / {kv.Key.type}: {kv.Value}");
        }

        string summary = string.Join("\n", lines);
        Debug.Log("[GroundPBRAutoAssigner]\n" + summary);
        if (showDialog)
            EditorUtility.DisplayDialog("Ground PBR Auto-Assign", summary, "Tamam");
    }

    private static void EnsureFolderExists(string assetFolderPath)
    {
        if (AssetDatabase.IsValidFolder(assetFolderPath)) return;
        string full = Path.GetFullPath(assetFolderPath);
        Directory.CreateDirectory(full);
        AssetDatabase.Refresh();
    }

    private static GroundLayer ClassifyLayer(string fullLowerPath)
    {
        // AmbientCG set eşleştirmeleri (Assets/Art/Textures/Ground/)
        if (fullLowerPath.Contains("ground103")) return GroundLayer.DrySoil;
        if (fullLowerPath.Contains("ground069")) return GroundLayer.DirtPath;
        if (fullLowerPath.Contains("ground074")) return GroundLayer.Moss;
        if (fullLowerPath.Contains("ground037")) return GroundLayer.LushGrass;
        if (fullLowerPath.Contains("pavingstones") || fullLowerPath.Contains("town stone")) return GroundLayer.Stone;

        string name = Path.GetFileNameWithoutExtension(fullLowerPath);
        if (name.Contains("drysoil") || name.Contains("dry_soil") || name.Contains("cracked") || (name.Contains("dry") && name.Contains("soil")) || name.Contains("soil"))
            return GroundLayer.DrySoil;
        if (name.Contains("dirtpath") || name.Contains("dirt_path") || name.Contains("gravel") || name.Contains("path") || name.Contains("dirt"))
            return GroundLayer.DirtPath;
        if (name.Contains("moss") || name.Contains("sprout") || name.Contains("lichen"))
            return GroundLayer.Moss;
        if (name.Contains("lushgrass") || name.Contains("lush_grass") || name.Contains("grass") || name.Contains("meadow") || name.Contains("lawn"))
            return GroundLayer.LushGrass;
        if (name.Contains("stone") || name.Contains("rock") || name.Contains("cobble") || name.Contains("cliff"))
            return GroundLayer.Stone;
        if (name.Contains("sand") || name.Contains("beach") || name.Contains("shore"))
            return GroundLayer.Sand;
        return GroundLayer.None;
    }

    private static MapType ClassifyMapType(string name)
    {
        if (name.Contains("normalgl") || name.Contains("normal_gl") || name.Contains("normal") || name.Contains("norm") || name.Contains("bump") || name.EndsWith("_n") || name.EndsWith("_nrm") || name.EndsWith("-n"))
            return MapType.Normal;
        if (name.Contains("roughness") || name.Contains("rough") || name.EndsWith("_r") || name.EndsWith("_rgh") || name.EndsWith("-r"))
            return MapType.Roughness;
        if (name.Contains("albedo") || name.Contains("basecolor") || name.Contains("base_color") || name.Contains("color") || name.Contains("diffuse") || name.EndsWith("_d") || name.EndsWith("_c") || name.EndsWith("-d"))
            return MapType.Albedo;
        return MapType.None;
    }

    private static bool ConfigureTextureImporter(string assetPath, MapType mapType)
    {
        TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
        if (importer == null) return false;

        bool changed = false;

        if (importer.wrapMode != TextureWrapMode.Repeat)
        {
            importer.wrapMode = TextureWrapMode.Repeat;
            changed = true;
        }
        if (importer.anisoLevel != 8)
        {
            importer.anisoLevel = 8;
            changed = true;
        }
        if (!importer.mipmapEnabled)
        {
            importer.mipmapEnabled = true;
            changed = true;
        }

        if (mapType == MapType.Normal)
        {
            if (importer.textureType != TextureImporterType.NormalMap)
            {
                importer.textureType = TextureImporterType.NormalMap;
                changed = true;
            }
            if (importer.sRGBTexture)
            {
                importer.sRGBTexture = false;
                changed = true;
            }
        }
        else if (mapType == MapType.Roughness)
        {
            if (importer.textureType != TextureImporterType.Default)
            {
                importer.textureType = TextureImporterType.Default;
                changed = true;
            }
            if (importer.sRGBTexture)
            {
                importer.sRGBTexture = false;
                changed = true;
            }
        }
        else if (mapType == MapType.Albedo)
        {
            if (importer.textureType != TextureImporterType.Default)
            {
                importer.textureType = TextureImporterType.Default;
                changed = true;
            }
            if (!importer.sRGBTexture)
            {
                importer.sRGBTexture = true;
                changed = true;
            }
        }

        if (changed)
        {
            importer.SaveAndReimport();
        }
        return changed;
    }

    private static int AssignToMaterial(Material mat, Dictionary<(GroundLayer layer, MapType type), Texture2D> maps)
    {
        string shaderName = mat.shader != null ? mat.shader.name : string.Empty;
        int count = 0;

        bool isFarmStory = shaderName == "Custom/StylizedFarmGroundBlend";
        bool isIslandSplat = shaderName == "Custom/StylizedGroundBlend";

        if (!isFarmStory && !isIslandSplat) return 0;

        count += TrySet(mat, "_DrySoilTex", maps, GroundLayer.DrySoil, MapType.Albedo);
        count += TrySet(mat, "_DrySoilBumpMap", maps, GroundLayer.DrySoil, MapType.Normal);
        count += TrySet(mat, "_DrySoilRoughMap", maps, GroundLayer.DrySoil, MapType.Roughness);

        count += TrySet(mat, "_MossTex", maps, GroundLayer.Moss, MapType.Albedo);
        count += TrySet(mat, "_MossBumpMap", maps, GroundLayer.Moss, MapType.Normal);
        count += TrySet(mat, "_MossRoughMap", maps, GroundLayer.Moss, MapType.Roughness);

        if (isFarmStory)
        {
            count += TrySet(mat, "_PathTex", maps, GroundLayer.DirtPath, MapType.Albedo);
            count += TrySet(mat, "_PathBumpMap", maps, GroundLayer.DirtPath, MapType.Normal);
            count += TrySet(mat, "_PathRoughMap", maps, GroundLayer.DirtPath, MapType.Roughness);

            count += TrySet(mat, "_LushGrassTex", maps, GroundLayer.LushGrass, MapType.Albedo);
            count += TrySet(mat, "_LushGrassBumpMap", maps, GroundLayer.LushGrass, MapType.Normal);
            count += TrySet(mat, "_LushGrassRoughMap", maps, GroundLayer.LushGrass, MapType.Roughness);

            count += TrySet(mat, "_StoneTex", maps, GroundLayer.Stone, MapType.Albedo);
            count += TrySet(mat, "_StoneBumpMap", maps, GroundLayer.Stone, MapType.Normal);
            count += TrySet(mat, "_StoneRoughMap", maps, GroundLayer.Stone, MapType.Roughness);
        }
        else if (isIslandSplat)
        {
            count += TrySet(mat, "_Layer1Tex", maps, GroundLayer.LushGrass, MapType.Albedo);
            count += TrySet(mat, "_Layer1BumpMap", maps, GroundLayer.LushGrass, MapType.Normal);
            count += TrySet(mat, "_Layer1RoughMap", maps, GroundLayer.LushGrass, MapType.Roughness);

            count += TrySet(mat, "_Layer2Tex", maps, GroundLayer.DirtPath, MapType.Albedo);
            count += TrySet(mat, "_Layer2BumpMap", maps, GroundLayer.DirtPath, MapType.Normal);
            count += TrySet(mat, "_Layer2RoughMap", maps, GroundLayer.DirtPath, MapType.Roughness);

            count += TrySet(mat, "_Layer3Tex", maps, GroundLayer.Stone, MapType.Albedo);
            count += TrySet(mat, "_Layer3BumpMap", maps, GroundLayer.Stone, MapType.Normal);
            count += TrySet(mat, "_Layer3RoughMap", maps, GroundLayer.Stone, MapType.Roughness);

            count += TrySet(mat, "_Layer4Tex", maps, GroundLayer.Sand, MapType.Albedo);
            count += TrySet(mat, "_Layer4BumpMap", maps, GroundLayer.Sand, MapType.Normal);
            count += TrySet(mat, "_Layer4RoughMap", maps, GroundLayer.Sand, MapType.Roughness);
        }

        return count;
    }

    private static int TrySet(Material mat, string propName, Dictionary<(GroundLayer layer, MapType type), Texture2D> maps, GroundLayer layer, MapType type)
    {
        if (!mat.HasProperty(propName)) return 0;
        if (!maps.TryGetValue((layer, type), out Texture2D tex) || tex == null) return 0;
        if (mat.GetTexture(propName) == tex) return 0;

        mat.SetTexture(propName, tex);
        return 1;
    }
}
