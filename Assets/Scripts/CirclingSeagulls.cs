using System;
using System.Collections.Generic;
using UnityEngine;

[ExecuteAlways]
public class CirclingSeagulls : MonoBehaviour
{
    [Serializable]
    public class SeagullOrbit
    {
        public Transform root;
        public Transform leftWing;
        public Transform rightWing;
        public Vector3 center;
        public float radiusX = 24f;
        public float radiusZ = 18f;
        public float altitude = 21f;
        public float angularSpeed = 0.22f;
        public float phaseOffset = 0f;
        public float flapSpeed = 3.6f;
        public float flapAngle = 24f;
    }

    public List<SeagullOrbit> gulls = new List<SeagullOrbit>();

    [Header("Gün Progresyonu")]
    [Tooltip("Martılar bu günden itibaren (Gün 3-4) gökyüzünde görünür; Gün 1-2 kapalıdır.")]
    [Range(2, 4)] public int minActiveDay = 3;

    [Header("Editör Önizleme")]
    [Range(1, 4)] public int editorPreviewDay = 1;

    private float simTime = 0f;
    private int lastDay = -1;

    void OnEnable()
    {
        lastDay = -1;
        ApplyDayVisibility();
        UpdateOrbits(simTime);
    }

    void OnValidate()
    {
        editorPreviewDay = Mathf.Clamp(editorPreviewDay, 1, 4);
        lastDay = -1;
        if (!Application.isPlaying && gameObject.scene.IsValid() && gameObject.scene.isLoaded)
        {
            ApplyDayVisibility();
            UpdateOrbits(simTime);
        }
    }

    int ResolveDay()
    {
        if (Application.isPlaying && GameManager.Instance != null)
            return Mathf.Clamp(GameManager.Instance.currentDay, 1, 4);
        if (Application.isPlaying && WorldProgressionManager.Instance != null)
            return Mathf.Clamp(WorldProgressionManager.Instance.CurrentAppliedDay, 1, 4);
        return Mathf.Clamp(editorPreviewDay, 1, 4);
    }

    public void ApplyDayVisibility()
    {
        int day = ResolveDay();
        lastDay = day;
        bool visible = day >= minActiveDay;

        for (int i = 0; i < gulls.Count; i++)
        {
            if (gulls[i] != null && gulls[i].root != null && gulls[i].root.gameObject.activeSelf != visible)
                gulls[i].root.gameObject.SetActive(visible);
        }
    }

    void Update()
    {
        int day = ResolveDay();
        if (day != lastDay) ApplyDayVisibility();
        if (day < minActiveDay) return;

        if (!Application.isPlaying) return;
        simTime += Time.deltaTime;
        UpdateOrbits(simTime);
    }

    public void UpdateOrbits(float t)
    {
        for (int i = 0; i < gulls.Count; i++)
        {
            SeagullOrbit g = gulls[i];
            if (g == null || g.root == null) continue;

            float ang = t * g.angularSpeed + g.phaseOffset;
            float x = g.center.x + Mathf.Cos(ang) * g.radiusX;
            float z = g.center.z + Mathf.Sin(ang) * g.radiusZ;
            float bob = Mathf.Sin(ang * 2.0f + g.phaseOffset) * 0.85f;
            Vector3 pos = new Vector3(x, g.altitude + bob, z);

            float dx = -Mathf.Sin(ang) * g.radiusX * g.angularSpeed;
            float dz = Mathf.Cos(ang) * g.radiusZ * g.angularSpeed;
            Vector3 dir = new Vector3(dx, 0f, dz);
            if (dir.sqrMagnitude > 0.0001f)
            {
                Quaternion heading = Quaternion.LookRotation(dir.normalized, Vector3.up);
                g.root.rotation = heading * Quaternion.Euler(0f, 0f, 12f); // hafif içe yatma
            }
            g.root.position = pos;

            // Süzülme ve hafif kanat çırpma döngüsü
            float cycle = Mathf.Sin(t * 0.55f + g.phaseOffset * 1.7f);
            float flapWeight = Mathf.SmoothStep(0f, 1f, (cycle + 0.15f) * 2.2f);
            float wingDeg = Mathf.Sin(t * g.flapSpeed + g.phaseOffset * 3f) * g.flapAngle * flapWeight + 6f * (1f - flapWeight);

            if (g.leftWing != null) g.leftWing.localRotation = Quaternion.Euler(0f, 0f, -wingDeg);
            if (g.rightWing != null) g.rightWing.localRotation = Quaternion.Euler(0f, 0f, wingDeg);
        }
    }
}
