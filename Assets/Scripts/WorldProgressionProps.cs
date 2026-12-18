using System;
using UnityEngine;

public class WorldProgressionProps : MonoBehaviour
{
    [Serializable]
    public class DayPropRule
    {
        public string ruleName = "Gün Kuralı";
        public GameObject[] objects;
        [Min(1)] public int minDay = 1;
        [Min(1)] public int maxDay = 4;
    }

    [Header("Güne Özel Görünürlük Kuralları")]
    public DayPropRule[] rules;

    void OnEnable()
    {
        WorldProgressionManager.OnDayAtmosphereApplied -= ApplyForDay;
        WorldProgressionManager.OnDayAtmosphereApplied += ApplyForDay;

        int currentDay = GameManager.Instance != null ? GameManager.Instance.currentDay : 1;
        ApplyForDay(currentDay);
    }

    void OnDisable()
    {
        WorldProgressionManager.OnDayAtmosphereApplied -= ApplyForDay;
    }

    public void ApplyForDay(int currentDay)
    {
        if (rules == null) return;

        for (int i = 0; i < rules.Length; i++)
        {
            DayPropRule rule = rules[i];
            if (rule == null || rule.objects == null) continue;

            bool shouldBeActive = currentDay >= rule.minDay && currentDay <= rule.maxDay;

            for (int j = 0; j < rule.objects.Length; j++)
            {
                GameObject obj = rule.objects[j];
                if (obj != null && obj.activeSelf != shouldBeActive)
                {
                    obj.SetActive(shouldBeActive);
                }
            }
        }
    }
}
