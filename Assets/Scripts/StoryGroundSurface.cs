using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// StylizedFarmGroundBlend zemininin verilen noktada nasıl göründüğünü (toprak mı çimen mi) söyler.
// Shader'daki yeşerme kuralının aynısını maske dokusundan okur (R: patika, G: çimen olabilir, B: yeşerme sırası).
public static class StoryGroundSurface
{
    private const int MaskSize = 256;
    private const string PavingMaterialName = "PathRocks";

    private static readonly Dictionary<Texture, Color32[]> masks = new Dictionary<Texture, Color32[]>();
    private static readonly List<MeshRenderer> paving = new List<MeshRenderer>();
    private static int pavingScene = -1;
    private static readonly int MaskId = Shader.PropertyToID("_FarmMask");
    private static readonly int BoundsMinId = Shader.PropertyToID("_BoundsMinXZ");
    private static readonly int BoundsSizeId = Shader.PropertyToID("_BoundsSizeXZ");
    private static readonly int SoftnessId = Shader.PropertyToID("_GrowthEdgeSoftness");

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        masks.Clear();
        paving.Clear();
        pavingScene = -1;
    }

    // Parke taşlarının collider'ı yok; ışın alttaki zemine çarpıyor. Taş parçalarının alanına bakılır.
    public static bool IsPaved(Vector3 point)
    {
        int scene = SceneManager.GetActiveScene().handle.GetHashCode();
        if (scene != pavingScene)
        {
            pavingScene = scene;
            paving.Clear();
            foreach (MeshRenderer r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include))
                if (r.sharedMaterial != null && r.sharedMaterial.name == PavingMaterialName) paving.Add(r);
        }

        foreach (MeshRenderer r in paving)
        {
            if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
            Bounds b = r.bounds;
            if (point.x > b.min.x && point.x < b.max.x && point.z > b.min.z && point.z < b.max.z) return true;
        }
        return false;
    }

    public static bool TryGet(FarmGroundStoryProgression ground, Vector3 point, out FootstepSurface surface)
    {
        surface = FootstepSurface.Dirt;
        Renderer r = ground.targetRenderer != null ? ground.targetRenderer : ground.GetComponent<Renderer>();
        Material mat = r != null ? r.sharedMaterial : null;
        if (mat == null || !mat.HasProperty(MaskId)) return false;

        Texture mask = mat.GetTexture(MaskId);
        if (mask == null) return false;
        if (!masks.TryGetValue(mask, out Color32[] pixels))
        {
            pixels = ReadMask(mask);
            masks[mask] = pixels;
        }

        Vector4 min = mat.GetVector(BoundsMinId);
        Vector4 size = mat.GetVector(BoundsSizeId);
        float u = Mathf.Clamp01((point.x - min.x) / Mathf.Max(0.001f, size.x));
        float v = Mathf.Clamp01((point.z - min.y) / Mathf.Max(0.001f, size.y));
        Color32 c = pixels[Mathf.Min(MaskSize - 1, (int)(v * MaskSize)) * MaskSize + Mathf.Min(MaskSize - 1, (int)(u * MaskSize))];

        float progress = ground.CurrentLushProgress;
        if (progress <= 0.001f || c.r > 127) return true;

        float softness = Mathf.Max(mat.HasProperty(SoftnessId) ? mat.GetFloat(SoftnessId) : 0.14f, 0.02f);
        float threshold = Mathf.Lerp(-softness, 1f + softness, progress);
        float order = Mathf.Clamp(c.b / 255f, 0.02f, 0.98f);
        float spread = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(threshold - softness, threshold + softness, order));
        if (spread * (c.g / 255f) >= 0.5f) surface = FootstepSurface.Grass;
        return true;
    }

    // Doku "Read/Write" kapalı olsa da çalışsın diye ekran kartı üzerinden bir kez okunur
    static Color32[] ReadMask(Texture mask)
    {
        RenderTexture rt = RenderTexture.GetTemporary(MaskSize, MaskSize, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
        RenderTexture previous = RenderTexture.active;
        Graphics.Blit(mask, rt);
        RenderTexture.active = rt;
        Texture2D copy = new Texture2D(MaskSize, MaskSize, TextureFormat.RGBA32, false, true);
        copy.ReadPixels(new Rect(0, 0, MaskSize, MaskSize), 0, 0);
        copy.Apply();
        RenderTexture.active = previous;
        RenderTexture.ReleaseTemporary(rt);
        Color32[] pixels = copy.GetPixels32();
        Object.Destroy(copy);
        return pixels;
    }
}
