using UnityEngine;

[ExecuteAlways]
public class DayProgressionPropGroup : MonoBehaviour
{
    [Header("Gün 1–(bloomStartDay-1) Görünür Objeler")]
    public GameObject[] earlyDayObjects;

    [Header("Gün bloomStartDay–4 Görünür Objeler")]
    public GameObject[] bloomDayObjects;

    [Range(2, 4)] public int bloomStartDay = 3;

    [Header("Editör Önizleme")]
    [Range(1, 4)] public int editorPreviewDay = 1;

    private int lastDay = -1;

    void OnEnable()
    {
        lastDay = -1;
        WorldProgressionManager.OnDayAtmosphereApplied -= HandleDayChanged;
        WorldProgressionManager.OnDayAtmosphereApplied += HandleDayChanged;
        ApplyNow();
    }

    void OnDisable()
    {
        WorldProgressionManager.OnDayAtmosphereApplied -= HandleDayChanged;
    }

    void OnValidate()
    {
        editorPreviewDay = Mathf.Clamp(editorPreviewDay, 1, 4);
        bloomStartDay = Mathf.Clamp(bloomStartDay, 2, 4);
        lastDay = -1;
        if (!Application.isPlaying && gameObject.scene.IsValid() && gameObject.scene.isLoaded)
            ApplyNow();
    }

    void HandleDayChanged(int day)
    {
        if (!Application.isPlaying) editorPreviewDay = Mathf.Clamp(day, 1, 4);
        lastDay = -1;
        ApplyNow();
    }

    void Update()
    {
        int d = ResolveDay();
        if (d != lastDay) ApplyNow();
    }

    int ResolveDay()
    {
        if (Application.isPlaying && GameManager.Instance != null)
            return Mathf.Clamp(GameManager.Instance.currentDay, 1, 4);
        if (Application.isPlaying && WorldProgressionManager.Instance != null)
            return Mathf.Clamp(WorldProgressionManager.Instance.CurrentAppliedDay, 1, 4);
        return Mathf.Clamp(editorPreviewDay, 1, 4);
    }

    public void ApplyNow()
    {
        int day = ResolveDay();
        lastDay = day;
        bool isBloomed = day >= bloomStartDay;

        if (earlyDayObjects != null)
        {
            for (int i = 0; i < earlyDayObjects.Length; i++)
            {
                if (earlyDayObjects[i] != null && earlyDayObjects[i].activeSelf == isBloomed)
                    earlyDayObjects[i].SetActive(!isBloomed);
            }
        }

        if (bloomDayObjects != null)
        {
            for (int i = 0; i < bloomDayObjects.Length; i++)
            {
                if (bloomDayObjects[i] != null && bloomDayObjects[i].activeSelf != isBloomed)
                    bloomDayObjects[i].SetActive(isBloomed);
            }
        }
    }
}
