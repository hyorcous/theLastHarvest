using UnityEngine;

public enum CropType
{
    None,
    Pumpkin,
    Wheat,
    Corn
}

[System.Serializable]
public class CropVisualData
{
    public CropType cropType = CropType.Pumpkin;
    public string displayName = "Balkabağı";
    [Tooltip("Opsiyonel filiz modeli. Boş bırakılırsa mevcut varsayılan küre kullanılır.")]
    public GameObject sproutPrefab;
    [Tooltip("Opsiyonel olgun ekin modeli. Boş bırakılırsa mevcut varsayılan silindir kullanılır.")]
    public GameObject maturePrefab;
    public Color fallbackMatureColor = new Color(0.95f, 0.50f, 0.12f, 1f);
    public Vector3 modelOffset = new Vector3(0f, 0.2f, 0f);
    public Vector3 modelScale = Vector3.one;
}

public static class CropUtility
{
    public static readonly CropType[] AllCrops = new CropType[]
    {
        CropType.Pumpkin,
        CropType.Wheat,
        CropType.Corn
    };

    public static string GetDefaultDisplayName(CropType type)
    {
        switch (type)
        {
            case CropType.Pumpkin: return "Balkabağı";
            case CropType.Wheat: return "Buğday";
            case CropType.Corn: return "Mısır";
            default: return "Yok";
        }
    }

    public static Color GetDefaultMatureColor(CropType type)
    {
        switch (type)
        {
            case CropType.Pumpkin: return new Color(0.95f, 0.50f, 0.12f, 1f); // Turuncu
            case CropType.Wheat: return new Color(0.95f, 0.80f, 0.20f, 1f);   // Altın sarısı
            case CropType.Corn: return new Color(0.75f, 0.88f, 0.22f, 1f);    // Sarı-yeşil
            default: return Color.white;
        }
    }

    // Tarladaki filizlerin rengi: türler bir bakışta ayırt edilsin diye birbirinden uzak tonlar
    public static Color GetSeedColor(CropType type)
    {
        switch (type)
        {
            case CropType.Pumpkin: return new Color(0.93f, 0.40f, 0.10f, 1f); // Koyu turuncu
            case CropType.Wheat: return new Color(1.00f, 0.90f, 0.52f, 1f);   // Açık buğday sarısı
            case CropType.Corn: return new Color(0.52f, 0.80f, 0.22f, 1f);    // Taze yeşil
            default: return Color.white;
        }
    }

    public static CropVisualData CreateDefaultVisual(CropType type)
    {
        return new CropVisualData
        {
            cropType = type,
            displayName = GetDefaultDisplayName(type),
            sproutPrefab = null,
            maturePrefab = null,
            fallbackMatureColor = GetDefaultMatureColor(type),
            modelOffset = new Vector3(0f, 0.2f, 0f),
            modelScale = Vector3.one
        };
    }

    public static CropVisualData[] CreateDefaultVisuals()
    {
        return new CropVisualData[]
        {
            CreateDefaultVisual(CropType.Pumpkin),
            CreateDefaultVisual(CropType.Wheat),
            CreateDefaultVisual(CropType.Corn)
        };
    }
}
