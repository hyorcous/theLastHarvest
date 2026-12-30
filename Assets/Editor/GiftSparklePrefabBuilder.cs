#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

// PF_GiftSparkle.prefab (siyah alfa kenarsız yumuşak altın parıltı VFX) üreticisi.
// Unity Editor menüsünden: Tools/The Last Harvest/Create PF_GiftSparkle Prefab
public static class GiftSparklePrefabBuilder
{
    private const string VfxFolder = "Assets/Prefabs/VFX";
    private const string ResourcesVfxFolder = "Assets/Resources/VFX";
    private const string MatFolder = "Assets/Materials/VFX";

    [MenuItem("Tools/The Last Harvest/Create PF_GiftSparkle Prefab")]
    public static void CreateGiftSparklePrefab()
    {
        EnsureFolder(VfxFolder);
        EnsureFolder(ResourcesVfxFolder);
        EnsureFolder(MatFolder);

        string texPath = MatFolder + "/T_GiftSparkle_Soft.png";
        Texture2D runtimeTex = CarnivalRewardManager.GetSoftSparkleTexture();
        byte[] png = runtimeTex.EncodeToPNG();
        File.WriteAllBytes(texPath, png);
        AssetDatabase.ImportAsset(texPath, ImportAssetOptions.ForceUpdate);

        TextureImporter importer = AssetImporter.GetAtPath(texPath) as TextureImporter;
        if (importer != null)
        {
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.mipmapEnabled = false;
            importer.SaveAndReimport();
        }

        Texture2D savedTex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);

        string matPath = MatFolder + "/M_GiftSparkle.mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat == null)
        {
            mat = AnimalCareVFX.CreateParticleMaterial(savedTex);
            AssetDatabase.CreateAsset(mat, matPath);
        }
        else
        {
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", savedTex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", savedTex);
            EditorUtility.SetDirty(mat);
        }

        GameObject temp = new GameObject("PF_GiftSparkle");
        try
        {
            CarnivalRewardManager.ConfigureGiftSparkleParticleSystem(temp);
            ParticleSystemRenderer psr = temp.GetComponent<ParticleSystemRenderer>();
            if (psr != null) psr.sharedMaterial = mat;

            PrefabUtility.SaveAsPrefabAsset(temp, VfxFolder + "/PF_GiftSparkle.prefab");
            PrefabUtility.SaveAsPrefabAsset(temp, ResourcesVfxFolder + "/PF_GiftSparkle.prefab");
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[GiftSparklePrefabBuilder] PF_GiftSparkle.prefab oluşturuldu (Assets/Prefabs/VFX ve Assets/Resources/VFX).");
        }
        finally
        {
            Object.DestroyImmediate(temp);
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
