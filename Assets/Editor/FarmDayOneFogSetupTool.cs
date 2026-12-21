using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

public static class FarmDayOneFogSetupTool
{
    private const string IslandScenePath = "Assets/Scenes/IslandScene.unity";
    private const string FogTexturePath = "Assets/Textures/Effects/T_SoftFogPuff.png";
    private const string FogMaterialPath = "Assets/Art/Materials/M_FarmDayOneFogPuff.mat";

    // IslandScene ölçülen çiftlik merkezi (Farm/Ground bounds merkezi: X=[-15.5..22.4], Z=[-10.7..15.2])
    private static readonly Vector3 FarmCenter = new Vector3(3.5f, 0.0f, 2.3f);

    [MenuItem("Tools/The Last Harvest/Setup Day 1 Farm Fog & Perimeter Ring (IslandScene)")]
    public static void SetupDayOneFarmFog()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogError("[FarmDayOneFogSetupTool] Play Mode aktifken çalıştırılamaz.");
            return;
        }

        StringBuilder sb = new StringBuilder();
        sb.AppendLine("========== [FarmDayOneFogSetupTool] Kurulum & Doğrulama Raporu ==========");

        // 1. Yumuşak prosedürel sis puff dokusu üret (Assets/Textures/Effects/T_SoftFogPuff.png)
        Texture2D fogTex = EnsureSoftFogPuffTexture(sb);

        // 2. URP Particles/Unlit (Alpha Blended + Soft Particles) materyalini oluştur
        Material fogMat = EnsureUrpFogMaterial(fogTex, sb);
        if (fogMat == null)
        {
            Debug.LogError("[FarmDayOneFogSetupTool] URP sis materyali oluşturulamadı!");
            return;
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        // 3. IslandScene aç (açık değilse)
        Scene scene = SceneManager.GetActiveScene();
        if (!string.Equals(scene.path, IslandScenePath, System.StringComparison.OrdinalIgnoreCase))
        {
            scene = EditorSceneManager.OpenScene(IslandScenePath, OpenSceneMode.Single);
        }

        // 4. Lighting & Camera grubunu bul ve FarmDayOneFog objesini kur / güncelle
        GameObject lightingGroup = GameObject.Find("--- Lighting & Camera ---");
        GameObject fogRoot = GameObject.Find("FarmDayOneFog");
        if (fogRoot == null)
        {
            fogRoot = new GameObject("FarmDayOneFog");
            if (lightingGroup != null)
                fogRoot.transform.SetParent(lightingGroup.transform, false);
        }
        fogRoot.transform.position = FarmCenter;
        fogRoot.transform.rotation = Quaternion.identity;
        fogRoot.transform.localScale = Vector3.one;

        // Mevcut alt objeleri temizleyip temiz yeniden inşa et (tekrar çalıştırmada kopya oluşmasın)
        for (int i = fogRoot.transform.childCount - 1; i >= 0; i--)
        {
            UnityEngine.Object.DestroyImmediate(fogRoot.transform.GetChild(i).gameObject);
        }

        // 5. FarmPerimeterFogRing grubu (3 katmanlı soft-particle sis halkası)
        GameObject ringGo = new GameObject("FarmPerimeterFogRing");
        ringGo.transform.SetParent(fogRoot.transform, false);
        ringGo.transform.localPosition = Vector3.zero;

        // Katman A: 360° Çiftlik Çevre Halkası (çiftlik içi r<21m tamamen temiz; dış sınırda r=25.5m)
        ParticleSystem psOuter = CreateFogLayer(
            ringGo.transform,
            "OuterPerimeterMist",
            new Vector3(0f, 2.0f, 0f),
            fogMat,
            rateOverTime: 13f,
            maxParticles: 150,
            minLifetime: 12f,
            maxLifetime: 18f,
            minSize: 9f,
            maxSize: 15f,
            alphaWeight: 0.65f,
            shapeType: ParticleSystemShapeType.Donut,
            radius: 25.5f,
            donutRadius: 2.2f,
            boxSize: Vector3.zero,
            driftVelocity: new Vector3(0.22f, 0.05f, 0.30f)
        );

        // Katman B: Kasaba Yönü (+X) Alçak-Orta Yoğun Sis Duvarı (world X≈29.5m — çiftlik kıyısını örtmeden kasabayı kapatır)
        ParticleSystem psTownLow = CreateFogLayer(
            ringGo.transform,
            "TownWallLowMist",
            new Vector3(26.0f, 2.6f, -4.0f),
            fogMat,
            rateOverTime: 16f,
            maxParticles: 150,
            minLifetime: 10f,
            maxLifetime: 15f,
            minSize: 10f,
            maxSize: 16f,
            alphaWeight: 0.92f,
            shapeType: ParticleSystemShapeType.Box,
            radius: 0f,
            donutRadius: 0f,
            boxSize: new Vector3(6.0f, 3.0f, 52f),
            driftVelocity: new Vector3(-0.10f, 0.08f, 0.35f)
        );

        // Katman C: Kasaba Yönü (+X) Yüksek Siluet Perdesi (çatılar 5-7m ve deniz feneri 10.1m tepesini örter: world X≈34m)
        ParticleSystem psTownHigh = CreateFogLayer(
            ringGo.transform,
            "TownWallUpperVeil",
            new Vector3(30.5f, 7.0f, -6.5f),
            fogMat,
            rateOverTime: 15f,
            maxParticles: 140,
            minLifetime: 11f,
            maxLifetime: 17f,
            minSize: 12f,
            maxSize: 19f,
            alphaWeight: 0.92f,
            shapeType: ParticleSystemShapeType.Box,
            radius: 0f,
            donutRadius: 0f,
            boxSize: new Vector3(7.0f, 5.5f, 62f),
            driftVelocity: new Vector3(-0.08f, 0.04f, -0.25f)
        );

        // 6. Opsiyonel TownFogBarrier (varsayılan KESİNLİKLE kapalı: enableTownSoftBarrier = false)
        GameObject barrierGo = new GameObject("TownFogBarrier");
        barrierGo.transform.SetParent(fogRoot.transform, false);
        barrierGo.transform.localPosition = new Vector3(20.5f, 2.5f, -2.0f);
        BoxCollider barrierCol = barrierGo.AddComponent<BoxCollider>();
        barrierCol.size = new Vector3(1.5f, 6f, 44f);
        barrierCol.isTrigger = false;
        barrierGo.SetActive(false);

        // 7. FarmDayOneFogController bileşenini yapılandır
        FarmDayOneFogController ctrl = fogRoot.GetComponent<FarmDayOneFogController>();
        if (ctrl == null) ctrl = fogRoot.AddComponent<FarmDayOneFogController>();

        ctrl.clearMode = FarmDayOneFogController.FogClearMode.DayTwoMorning;
        ctrl.fadeOutDuration = 6.0f;
        ctrl.dayOneFogMode = FogMode.Linear;
        ctrl.farmFogStart = 11f;
        ctrl.farmFogEnd = 29f;
        ctrl.dayFogColor = new Color(0.76f, 0.79f, 0.81f, 1f);
        ctrl.sunsetFogColor = new Color(0.72f, 0.65f, 0.67f, 1f);
        ctrl.nightFogColor = new Color(0.10f, 0.13f, 0.22f, 1f);
        ctrl.perimeterFogRing = ringGo.transform;
        ctrl.fogParticleSystems = new ParticleSystem[] { psOuter, psTownLow, psTownHigh };
        ctrl.ringBaseAlpha = 0.50f;
        ctrl.ringDayBrightness = 1.0f;
        ctrl.ringNightBrightness = 0.48f;
        ctrl.enableTownSoftBarrier = false;
        ctrl.townFogBarrier = barrierGo;
        ctrl.previewInEditor = true;

        ctrl.CacheParticleSystemsIfNeeded(forceRefresh: true);
        ctrl.ApplyImmediateState(ctrl.IsDayOneFogRequired());

        // Edit Mode'da partikül sistemlerini 1 kez simüle et ki Scene penceresinde hemen görünsün
        psOuter.Simulate(10f, true, true);
        psTownLow.Simulate(10f, true, true);
        psTownHigh.Simulate(10f, true, true);

        EditorUtility.SetDirty(ctrl);
        EditorUtility.SetDirty(fogRoot);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        sb.AppendLine($"• Hiyerarşi: {(lightingGroup != null ? "--- Lighting & Camera ---/" : "")}FarmDayOneFog/FarmPerimeterFogRing");
        sb.AppendLine($"• Merkez: {FarmCenter} | Mod: {ctrl.dayOneFogMode} | Start={ctrl.farmFogStart}m, End={ctrl.farmFogEnd}m");
        sb.AppendLine($"• Materyal: {FogMaterialPath} | Shader: '{fogMat.shader.name}' | SoftParticles={fogMat.GetFloat("_SoftParticlesEnabled")}");
        sb.AppendLine($"• Toplam MaxParticles: {psOuter.main.maxParticles + psTownLow.main.maxParticles + psTownHigh.main.maxParticles} (Outer=160, TownLow=150, TownHigh=130)");
        sb.AppendLine($"• TownFogBarrier: active={barrierGo.activeSelf} (enableTownSoftBarrier={ctrl.enableTownSoftBarrier})");
        sb.AppendLine($"• Aktif RenderSettings: fog={RenderSettings.fog}, mode={RenderSettings.fogMode}, start={RenderSettings.fogStartDistance}, end={RenderSettings.fogEndDistance}, color={RenderSettings.fogColor}");
        sb.AppendLine("• IslandScene kaydedildi.");
        sb.AppendLine("=========================================================================");
        Debug.Log(sb.ToString());
    }

    static Texture2D EnsureSoftFogPuffTexture(StringBuilder sb)
    {
        string dir = Path.GetDirectoryName(FogTexturePath);
        if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            Directory.CreateDirectory(dir);

        const int size = 256;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Color[] pixels = new Color[size * size];

        for (int y = 0; y < size; y++)
        {
            float v = (y + 0.5f) / size * 2f - 1f;
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size * 2f - 1f;
                float dist = Mathf.Sqrt(u * u + v * v);

                // Dış kenarda kesinlikle 0'a inen yumuşak radyal zarf + daha organik pamuksu doku kontrastı
                float radial = Mathf.Clamp01(1f - dist * 1.08f);
                radial = radial * radial * (3f - 2f * radial);
                radial = Mathf.Pow(radial, 1.35f);

                // Yumuşak 3 katmanlı bulut gürültüsü
                float n1 = Mathf.PerlinNoise((u + 2.3f) * 2.4f, (v + 1.7f) * 2.4f);
                float n2 = Mathf.PerlinNoise((u + 5.1f) * 5.0f, (v + 3.4f) * 5.0f) * 0.5f;
                float n3 = Mathf.PerlinNoise((u + 9.2f) * 9.0f, (v + 7.8f) * 9.0f) * 0.25f;
                float cloud = (n1 + n2 + n3) / 1.75f;

                float alpha = Mathf.Clamp01(radial * Mathf.Lerp(0.35f, 1.15f, cloud));
                float shade = Mathf.Lerp(0.86f, 1.0f, Mathf.Clamp01((v + 1f) * 0.5f) * 0.6f + cloud * 0.4f);
                pixels[y * size + x] = new Color(shade, shade, shade, alpha);
            }
        }

        tex.SetPixels(pixels);
        tex.Apply();

        byte[] png = tex.EncodeToPNG();
        UnityEngine.Object.DestroyImmediate(tex);
        File.WriteAllBytes(FogTexturePath, png);

        AssetDatabase.ImportAsset(FogTexturePath, ImportAssetOptions.ForceUpdate);
        TextureImporter ti = AssetImporter.GetAtPath(FogTexturePath) as TextureImporter;
        if (ti != null)
        {
            ti.textureType = TextureImporterType.Default;
            ti.alphaIsTransparency = true;
            ti.mipmapEnabled = true;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.filterMode = FilterMode.Bilinear;
            ti.SaveAndReimport();
        }

        sb.AppendLine($"• Yumuşak sis dokusu üretildi: {FogTexturePath} (256x256 RGBA, alphaIsTransparency=True)");
        return AssetDatabase.LoadAssetAtPath<Texture2D>(FogTexturePath);
    }

    static Material EnsureUrpFogMaterial(Texture2D fogTex, StringBuilder sb)
    {
        string dir = Path.GetDirectoryName(FogMaterialPath);
        if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            Directory.CreateDirectory(dir);

        Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (sh == null)
        {
            Debug.LogError("[FarmDayOneFogSetupTool] 'Universal Render Pipeline/Particles/Unlit' shader bulunamadı!");
            return null;
        }

        Material mat = AssetDatabase.LoadAssetAtPath<Material>(FogMaterialPath);
        if (mat == null)
        {
            mat = new Material(sh);
            AssetDatabase.CreateAsset(mat, FogMaterialPath);
        }
        else
        {
            mat.shader = sh;
        }

        // Transparent Alpha Blended + Soft Particles (URP Depth Texture uyumlu)
        mat.SetFloat("_Surface", 1f); // Transparent
        mat.SetFloat("_Blend", 0f);   // Alpha
        mat.SetFloat("_ColorMode", 0f); // Multiply
        mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        mat.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        mat.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
        mat.SetFloat("_ZWrite", 0f);
        mat.SetFloat("_Cull", (float)CullMode.Off);
        mat.SetFloat("_AlphaClip", 0f);
        mat.SetFloat("_SoftParticlesEnabled", 1f);
        mat.SetFloat("_SoftParticlesNearFadeDistance", 0.5f);
        mat.SetFloat("_SoftParticlesFarFadeDistance", 3.5f);
        mat.SetVector("_SoftParticleFadeParams", new Vector4(0.5f, 1f / (3.5f - 0.5f), 0f, 0f));

        if (fogTex != null && mat.HasProperty("_BaseMap"))
            mat.SetTexture("_BaseMap", fogTex);
        if (mat.HasProperty("_BaseColor"))
            mat.SetColor("_BaseColor", Color.white);

        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.EnableKeyword("_SOFTPARTICLES_ON");
        mat.DisableKeyword("_ALPHATEST_ON");
        mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        mat.SetOverrideTag("RenderType", "Transparent");
        mat.renderQueue = (int)RenderQueue.Transparent;

        EditorUtility.SetDirty(mat);
        sb.AppendLine($"• URP Sis Materyali hazırlandı: {FogMaterialPath} (Shader='{sh.name}', Transparent Alpha, SoftParticles=ON)");
        return mat;
    }

    static ParticleSystem CreateFogLayer(
        Transform parent,
        string layerName,
        Vector3 localPos,
        Material fogMat,
        float rateOverTime,
        int maxParticles,
        float minLifetime,
        float maxLifetime,
        float minSize,
        float maxSize,
        float alphaWeight,
        ParticleSystemShapeType shapeType,
        float radius,
        float donutRadius,
        Vector3 boxSize,
        Vector3 driftVelocity)
    {
        GameObject go = new GameObject(layerName);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.layer = LayerMask.NameToLayer("Ignore Raycast");

        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.duration = 20f;
        main.loop = true;
        main.prewarm = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(minLifetime, maxLifetime);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.25f);
        main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = new Color(1f, 1f, 1f, alphaWeight);
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.maxParticles = maxParticles;
        main.playOnAwake = true;

        var emission = ps.emission;
        emission.enabled = true;
        emission.rateOverTime = new ParticleSystem.MinMaxCurve(rateOverTime);

        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = shapeType;
        if (shapeType == ParticleSystemShapeType.Donut)
        {
            shape.radius = radius;
            shape.donutRadius = donutRadius;
            shape.rotation = new Vector3(90f, 0f, 0f); // Yatay halka (XZ düzlemi)
        }
        else if (shapeType == ParticleSystemShapeType.Box)
        {
            shape.scale = boxSize;
        }

        // Yumuşak sürüklenme (rüzgâr hissi)
        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.Local;
        vel.x = new ParticleSystem.MinMaxCurve(driftVelocity.x * 0.5f, driftVelocity.x);
        vel.y = new ParticleSystem.MinMaxCurve(-0.04f, driftVelocity.y);
        vel.z = new ParticleSystem.MinMaxCurve(driftVelocity.z * 0.5f, driftVelocity.z);

        // Çok yavaş organik dönüş
        var rot = ps.rotationOverLifetime;
        rot.enabled = true;
        rot.z = new ParticleSystem.MinMaxCurve(-0.08f, 0.08f);

        // Yumuşak belirme ve sönme (patlama/ani yok olma yok)
        var col = ps.colorOverLifetime;
        col.enabled = true;
        Gradient grad = new Gradient();
        grad.SetKeys(
            new GradientColorKey[] {
                new GradientColorKey(Color.white, 0f),
                new GradientColorKey(Color.white, 1f)
            },
            new GradientAlphaKey[] {
                new GradientAlphaKey(0f, 0f),
                new GradientAlphaKey(0.85f, 0.22f),
                new GradientAlphaKey(0.85f, 0.78f),
                new GradientAlphaKey(0f, 1f)
            }
        );
        col.color = new ParticleSystem.MinMaxGradient(grad);

        var sizeOverLife = ps.sizeOverLifetime;
        sizeOverLife.enabled = true;
        AnimationCurve sizeCurve = new AnimationCurve(
            new Keyframe(0f, 0.85f),
            new Keyframe(0.5f, 1.05f),
            new Keyframe(1f, 1.15f)
        );
        sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, sizeCurve);

        // Renderer: gölge kapalı, URP soft particle materyali
        ParticleSystemRenderer psr = go.GetComponent<ParticleSystemRenderer>();
        psr.sharedMaterial = fogMat;
        psr.renderMode = ParticleSystemRenderMode.Billboard;
        psr.sortMode = ParticleSystemSortMode.Distance;
        psr.shadowCastingMode = ShadowCastingMode.Off;
        psr.receiveShadows = false;
        psr.maxParticleSize = 1.6f;

        return ps;
    }
}
