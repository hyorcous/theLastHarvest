using UnityEngine;

public class AnimalCareVFX : MonoBehaviour
{
    public enum EffectKind { WaterPour, FoodPour, Hearts }

    public EffectKind effectKind = EffectKind.WaterPour;
    public float autoDestroySeconds = 2.0f;

    private static Texture2D cachedCircleTex;
    private static Texture2D cachedHeartTex;
    private static Material cachedWaterPourMat;
    private static Material cachedFoodPourMat;
    private static Material cachedHeartMat;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        cachedCircleTex = null;
        cachedHeartTex = null;
        cachedWaterPourMat = null;
        cachedFoodPourMat = null;
        cachedHeartMat = null;
    }

    void Start()
    {
        if (autoDestroySeconds > 0f)
        {
            Destroy(gameObject, autoDestroySeconds);
        }
    }

    public static Texture2D GetSoftCircleTexture()
    {
        if (cachedCircleTex != null) return cachedCircleTex;

        const int size = 64;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.name = "AnimalCare_SoftCircle";
        tex.wrapMode = TextureWrapMode.Clamp;

        float center = (size - 1) * 0.5f;
        float invRadius = 1f / center;
        Color[] pixels = new Color[size * size];

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x - center) * invRadius;
                float dy = (y - center) * invRadius;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                float alpha = Mathf.Clamp01(1f - dist);
                alpha = alpha * alpha * (3f - 2f * alpha);
                pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
            }
        }

        tex.SetPixels(pixels);
        tex.Apply();
        cachedCircleTex = tex;
        return tex;
    }

    public static Texture2D GetHeartTexture()
    {
        if (cachedHeartTex != null) return cachedHeartTex;

        const int size = 64;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.name = "AnimalCare_Heart";
        tex.wrapMode = TextureWrapMode.Clamp;

        Color[] pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                // Normalize to [-1.35, 1.35], shift Y slightly down so heart centers nicely
                float px = (x / (float)(size - 1) - 0.5f) * 2.7f;
                float py = (y / (float)(size - 1) - 0.44f) * 2.7f;

                // Implicit heart equation: (x^2 + y^2 - 1)^3 - x^2 * y^3 <= 0
                float a = px * px + py * py - 1f;
                float f = a * a * a - px * px * py * py * py;

                float alpha = Mathf.Clamp01(1f - f * 2.6f);
                if (f > 0f)
                    alpha = Mathf.Clamp01(1f - f * 5.5f);
                else
                    alpha = 1f;

                pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
            }
        }

        tex.SetPixels(pixels);
        tex.Apply();
        cachedHeartTex = tex;
        return tex;
    }

    public static Material CreateParticleMaterial(Texture2D tex)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null) shader = Shader.Find("Particles/Standard Unlit");
        if (shader == null) shader = Shader.Find("Sprites/Default");

        Material mat = new Material(shader);
        mat.SetFloat("_Surface", 1f); // Transparent
        mat.SetFloat("_Blend", 0f);   // Alpha
        mat.SetFloat("_ZWrite", 0f);
        mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.DisableKeyword("_ALPHATEST_ON");
        mat.renderQueue = 3000;

        if (tex != null)
        {
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
        }
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);

        return mat;
    }

    static Material GetWaterPourMaterial()
    {
        if (cachedWaterPourMat == null)
        {
            cachedWaterPourMat = CreateParticleMaterial(GetSoftCircleTexture());
            cachedWaterPourMat.name = "Runtime_WaterPourMat";
        }
        return cachedWaterPourMat;
    }

    static Material GetFoodPourMaterial()
    {
        if (cachedFoodPourMat == null)
        {
            cachedFoodPourMat = CreateParticleMaterial(GetSoftCircleTexture());
            cachedFoodPourMat.name = "Runtime_FoodPourMat";
        }
        return cachedFoodPourMat;
    }

    static Material GetHeartMaterial()
    {
        if (cachedHeartMat == null)
        {
            cachedHeartMat = CreateParticleMaterial(GetHeartTexture());
            cachedHeartMat.name = "Runtime_HeartMat";
        }
        return cachedHeartMat;
    }

    public static GameObject SpawnPour(Vector3 worldPos, bool isWater, GameObject prefabOverride = null)
    {
        Vector3 spawnPos = worldPos + Vector3.up * 0.45f;
        GameObject go;

        if (prefabOverride != null)
        {
            go = Instantiate(prefabOverride, spawnPos, Quaternion.identity);
            ConfigurePourParticleSystem(go, isWater);
            AnimalCareVFX vfx = go.GetComponent<AnimalCareVFX>();
            if (vfx == null) vfx = go.AddComponent<AnimalCareVFX>();
            vfx.effectKind = isWater ? EffectKind.WaterPour : EffectKind.FoodPour;
            vfx.autoDestroySeconds = 1.8f;
            return go;
        }

        go = new GameObject(isWater ? "WaterPourVFX" : "FoodPourVFX");
        go.transform.position = spawnPos;
        ConfigurePourParticleSystem(go, isWater);

        AnimalCareVFX selfVfx = go.AddComponent<AnimalCareVFX>();
        selfVfx.effectKind = isWater ? EffectKind.WaterPour : EffectKind.FoodPour;
        selfVfx.autoDestroySeconds = 1.8f;
        return go;
    }

    public static void ConfigurePourParticleSystem(GameObject go, bool isWater)
    {
        ParticleSystem ps = go.GetComponent<ParticleSystem>();
        if (ps == null) ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.duration = 0.75f;
        main.loop = false;
        main.startLifetime = isWater ? new ParticleSystem.MinMaxCurve(0.45f, 0.72f) : new ParticleSystem.MinMaxCurve(0.5f, 0.85f);
        main.startSpeed = isWater ? new ParticleSystem.MinMaxCurve(0.6f, 1.3f) : new ParticleSystem.MinMaxCurve(0.45f, 1.15f);
        main.startSize = isWater ? new ParticleSystem.MinMaxCurve(0.045f, 0.09f) : new ParticleSystem.MinMaxCurve(0.04f, 0.085f);
        main.gravityModifier = isWater ? 1.6f : 1.8f;
        main.maxParticles = 48;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startColor = isWater
            ? new ParticleSystem.MinMaxGradient(new Color(0.35f, 0.78f, 0.98f, 0.95f), new Color(0.66f, 0.90f, 1.0f, 0.85f))
            : new ParticleSystem.MinMaxGradient(new Color(0.89f, 0.70f, 0.35f, 0.95f), new Color(0.78f, 0.54f, 0.24f, 0.95f));

        var emission = ps.emission;
        emission.enabled = true;
        emission.rateOverTime = isWater ? 34f : 28f;
        emission.SetBursts(new[]
        {
            new ParticleSystem.Burst(0.0f, isWater ? (short)10 : (short)8),
            new ParticleSystem.Burst(0.25f, isWater ? (short)8 : (short)6)
        });

        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = isWater ? 16f : 26f;
        shape.radius = isWater ? 0.05f : 0.08f;
        shape.rotation = new Vector3(90f, 0f, 0f); // Aim straight down

        var sizeOverLife = ps.sizeOverLifetime;
        sizeOverLife.enabled = true;
        AnimationCurve sizeCurve = new AnimationCurve(
            new Keyframe(0f, 0.85f),
            new Keyframe(0.7f, 1.0f),
            new Keyframe(1f, 0.15f)
        );
        sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, sizeCurve);

        var colorOverLife = ps.colorOverLifetime;
        colorOverLife.enabled = true;
        Gradient grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0.85f, 0.7f), new GradientAlphaKey(0f, 1f) }
        );
        colorOverLife.color = grad;

        var psr = go.GetComponent<ParticleSystemRenderer>();
        if (psr != null)
        {
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            psr.sharedMaterial = isWater ? GetWaterPourMaterial() : GetFoodPourMaterial();
        }

        ps.Play();
    }

    public static GameObject SpawnHearts(Vector3 worldPos, GameObject prefabOverride = null)
    {
        GameObject go;
        if (prefabOverride != null)
        {
            go = Instantiate(prefabOverride, worldPos, Quaternion.identity);
            ConfigureHeartParticleSystem(go);
            AnimalCareVFX vfx = go.GetComponent<AnimalCareVFX>();
            if (vfx == null) vfx = go.AddComponent<AnimalCareVFX>();
            vfx.effectKind = EffectKind.Hearts;
            vfx.autoDestroySeconds = 2.4f;
            return go;
        }

        go = new GameObject("AnimalHeartVFX");
        go.transform.position = worldPos;
        ConfigureHeartParticleSystem(go);

        AnimalCareVFX selfVfx = go.AddComponent<AnimalCareVFX>();
        selfVfx.effectKind = EffectKind.Hearts;
        selfVfx.autoDestroySeconds = 2.4f;
        return go;
    }

    public static void ConfigureHeartParticleSystem(GameObject go)
    {
        ParticleSystem ps = go.GetComponent<ParticleSystem>();
        if (ps == null) ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.duration = 0.8f;
        main.loop = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.3f, 1.75f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.45f, 0.75f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.28f);
        main.gravityModifier = -0.08f;
        main.maxParticles = 8;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(1.0f, 0.56f, 0.64f, 0.95f), // pastel pink #FF8FA3
            new Color(1.0f, 0.84f, 0.65f, 0.95f)  // warm peach #FFD6A5
        );

        var emission = ps.emission;
        emission.enabled = true;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[]
        {
            new ParticleSystem.Burst(0.0f, 1),
            new ParticleSystem.Burst(0.18f, 1),
            new ParticleSystem.Burst(0.36f, 1),
            new ParticleSystem.Burst(0.54f, 1)
        });

        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 22f;
        shape.radius = 0.22f;
        shape.rotation = new Vector3(-90f, 0f, 0f); // Float gently upward

        var sizeOverLife = ps.sizeOverLifetime;
        sizeOverLife.enabled = true;
        AnimationCurve curve = new AnimationCurve(
            new Keyframe(0f, 0.35f),
            new Keyframe(0.22f, 1.15f),
            new Keyframe(0.6f, 1.0f),
            new Keyframe(1f, 0.4f)
        );
        sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, curve);

        var colorOverLife = ps.colorOverLifetime;
        colorOverLife.enabled = true;
        Gradient grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0.9f, 0.65f), new GradientAlphaKey(0f, 1f) }
        );
        colorOverLife.color = grad;

        var psr = go.GetComponent<ParticleSystemRenderer>();
        if (psr != null)
        {
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            psr.sharedMaterial = GetHeartMaterial();
        }

        ps.Play();
    }
}
