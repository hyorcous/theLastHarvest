using System;
using System.Collections.Generic;
using UnityEngine;

[ExecuteAlways]
[DisallowMultipleComponent]
public class InteriorWindowController : MonoBehaviour
{
    [Serializable]
    public class InteriorWindowEntry
    {
        public string label;
        public Renderer glassRenderer;
        public Renderer[] sunbeamRenderers;
        public Light fillLight;
        public ParticleSystem dustMotes;
        [Min(0.1f)] public float maxFillIntensity = 1.0f;
        [Min(0f)] public float dustRateOverTime = 6.0f;
    }

    public List<InteriorWindowEntry> windows = new List<InteriorWindowEntry>();

    [Header("Editör Önizleme")]
    [Range(1, 4)] public int editorPreviewDay = 1;
    [Range(0f, 24f)] public float editorPreviewHour = 12.0f;

    private MaterialPropertyBlock glassBlock;
    private MaterialPropertyBlock beamBlock;

    private static readonly int BaseColorPropId = Shader.PropertyToID("_BaseColor");
    private static readonly int EmissionColorPropId = Shader.PropertyToID("_EmissionColor");

    void OnEnable()
    {
        ApplyNow();
    }

    void OnValidate()
    {
        editorPreviewDay = Mathf.Clamp(editorPreviewDay, 1, 4);
        editorPreviewHour = Mathf.Clamp(editorPreviewHour, 0f, 24f);
        if (!Application.isPlaying && gameObject.scene.IsValid() && gameObject.scene.isLoaded)
            ApplyNow();
    }

    void Update()
    {
        if (!Application.isPlaying) return;
        ApplyNow();
    }

    int ResolveDay()
    {
        if (Application.isPlaying && GameManager.Instance != null)
            return Mathf.Clamp(GameManager.Instance.currentDay, 1, 4);
        if (Application.isPlaying && WorldProgressionManager.Instance != null)
            return Mathf.Clamp(WorldProgressionManager.Instance.CurrentAppliedDay, 1, 4);
        return Mathf.Clamp(editorPreviewDay, 1, 4);
    }

    float ResolveHour()
    {
        if (Application.isPlaying && GameManager.Instance != null)
            return Mathf.Repeat(GameManager.Instance.timeOfDay, 1f) * 24f;
        if (Application.isPlaying && DayNightCycle.Instance != null)
            return Mathf.Repeat(DayNightCycle.Instance.timeOfDay, 1f) * 24f;
        return Mathf.Repeat(editorPreviewHour, 24f);
    }

    float EvaluateDaylightFactor(float hour)
    {
        float h = Mathf.Repeat(hour, 24f);
        if (h >= 6.5f && h <= 18.0f) return 1f;
        if (h >= 19.5f || h <= 5.5f) return 0f;
        if (h > 18.0f && h < 19.5f) return 1f - Mathf.SmoothStep(0f, 1f, (h - 18.0f) / 1.5f);
        return Mathf.SmoothStep(0f, 1f, (h - 5.5f) / 1.0f);
    }

    public void ApplyNow()
    {
        int day = ResolveDay();
        float hour = ResolveHour();
        float daylight = EvaluateDaylightFactor(hour);

        if (glassBlock == null) glassBlock = new MaterialPropertyBlock();
        if (beamBlock == null) beamBlock = new MaterialPropertyBlock();

        // Güne göre gündüz cam, ışık hüzmesi ve dolgu rengi
        Color dayGlassBase;
        Color dayGlassEm;
        Color beamColor;
        float beamAlpha;
        Color fillColor;
        float fillInt;

        if (day <= 1)
        {
            dayGlassBase = new Color(0.62f, 0.72f, 0.84f, 1f);
            dayGlassEm = new Color(0.42f, 0.52f, 0.64f, 1f);
            beamColor = new Color(0.82f, 0.88f, 0.96f, 1f);
            beamAlpha = 0.115f;
            fillColor = new Color(0.82f, 0.88f, 0.95f, 1f);
            fillInt = 1.6f;
        }
        else if (day == 2)
        {
            dayGlassBase = new Color(0.82f, 0.84f, 0.78f, 1f);
            dayGlassEm = new Color(0.68f, 0.64f, 0.52f, 1f);
            beamColor = new Color(0.95f, 0.88f, 0.72f, 1f);
            beamAlpha = 0.135f;
            fillColor = new Color(0.94f, 0.89f, 0.76f, 1f);
            fillInt = 2.0f;
        }
        else
        {
            dayGlassBase = new Color(1.00f, 0.88f, 0.62f, 1f);
            dayGlassEm = new Color(0.98f, 0.76f, 0.42f, 1f);
            beamColor = new Color(1.00f, 0.86f, 0.52f, 1f);
            beamAlpha = 0.160f;
            fillColor = new Color(1.00f, 0.83f, 0.50f, 1f);
            fillInt = 2.6f;
        }

        Color nightGlassBase = new Color(0.09f, 0.14f, 0.25f, 1f);
        Color nightGlassEm = new Color(0.06f, 0.10f, 0.20f, 1f);

        Color finalGlassBase = Color.Lerp(nightGlassBase, dayGlassBase, daylight);
        Color finalGlassEm = Color.Lerp(nightGlassEm, dayGlassEm, daylight);
        Color finalBeamCol = new Color(beamColor.r, beamColor.g, beamColor.b, beamAlpha * daylight);

        for (int i = 0; i < windows.Count; i++)
        {
            InteriorWindowEntry w = windows[i];
            if (w == null) continue;

            if (w.glassRenderer != null)
            {
                w.glassRenderer.GetPropertyBlock(glassBlock);
                glassBlock.SetColor(BaseColorPropId, finalGlassBase);
                glassBlock.SetColor(EmissionColorPropId, finalGlassEm);
                w.glassRenderer.SetPropertyBlock(glassBlock);
            }

            if (w.sunbeamRenderers != null)
            {
                bool showBeam = daylight > 0.02f;
                for (int b = 0; b < w.sunbeamRenderers.Length; b++)
                {
                    Renderer br = w.sunbeamRenderers[b];
                    if (br == null) continue;
                    br.enabled = showBeam;
                    if (showBeam)
                    {
                        br.GetPropertyBlock(beamBlock);
                        beamBlock.SetColor(BaseColorPropId, finalBeamCol);
                        br.SetPropertyBlock(beamBlock);
                    }
                }
            }

            if (w.fillLight != null)
            {
                if (daylight <= 0.02f)
                {
                    w.fillLight.intensity = 0f;
                    w.fillLight.enabled = false;
                }
                else
                {
                    w.fillLight.enabled = true;
                    w.fillLight.color = fillColor;
                    w.fillLight.intensity = fillInt * w.maxFillIntensity * daylight;
                }
            }

            if (w.dustMotes != null)
            {
                var em = w.dustMotes.emission;
                em.rateOverTime = daylight > 0.05f ? (w.dustRateOverTime * daylight) : 0f;
            }
        }
    }
}
