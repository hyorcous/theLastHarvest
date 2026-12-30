using UnityEngine;

[ExecuteAlways]
[DisallowMultipleComponent]
public class BedsideHealingProps : MonoBehaviour
{
    [Header("Güne Göre Açılıp Kapanan Başucu Objeleri")]
    [Tooltip("Gün 1-2: İlaç şişesi, çorba kâsesi, katlı bez")]
    public GameObject sickStageGroup;

    [Tooltip("Gün 3-4: Pencere pervazında çiçek vazosu, fincan")]
    public GameObject healedStageGroup;

    [Header("İyileşme Geçiş Günü")]
    [Range(2, 4)] public int healingStartDay = 3;

    [Header("Editör Önizleme")]
    [Range(1, 4)] public int editorPreviewDay = 1;

    private int lastAppliedDay = -1;

    void OnEnable()
    {
        lastAppliedDay = -1;
        ApplyNow();
    }

    void OnValidate()
    {
        editorPreviewDay = Mathf.Clamp(editorPreviewDay, 1, 4);
        healingStartDay = Mathf.Clamp(healingStartDay, 2, 4);
        lastAppliedDay = -1;
        if (!Application.isPlaying && gameObject.scene.IsValid() && gameObject.scene.isLoaded)
            ApplyNow();
    }

    void Update()
    {
        int day = ResolveDay();
        if (day != lastAppliedDay)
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

    public void ApplyNow()
    {
        int day = ResolveDay();
        lastAppliedDay = day;
        bool isHealed = day >= healingStartDay;

        if (sickStageGroup != null && sickStageGroup.activeSelf == isHealed)
            sickStageGroup.SetActive(!isHealed);

        if (healedStageGroup != null && healedStageGroup.activeSelf != isHealed)
            healedStageGroup.SetActive(isHealed);
    }
}
