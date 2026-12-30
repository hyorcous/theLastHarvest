using UnityEngine;

public class CarnivalConstructionManager : MonoBehaviour
{
    public static CarnivalConstructionManager Instance { get; private set; }
    public static bool RequireForSleep => Instance != null && Instance.requireForSleep;

    [Header("Uyku Kilidi (Soft-Lock Koruması)")]
    [Tooltip("Kapalıyken (varsayılan) karnaval kurulumu uyku kilidini engellemez.")]
    public bool requireForSleep = false;

    [Header("Kurulum Noktaları (Gün 1-3, toplam 9 nokta)")]
    public CarnivalSetupSpot[] spots;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        Instance = null;
    }

    public static void RefreshActiveInstance(bool snapLights = true)
    {
        CarnivalConstructionManager mgr = Instance != null
            ? Instance
            : FindAnyObjectByType<CarnivalConstructionManager>();
        if (mgr != null)
            mgr.ApplyCurrentState(snapLights);
    }

    void Awake()
    {
        Instance = this;
    }

    void OnEnable()
    {
        Instance = this;
        WorldProgressionManager.OnDayAtmosphereApplied -= HandleDayApplied;
        WorldProgressionManager.OnDayAtmosphereApplied += HandleDayApplied;
        ApplyCurrentState(snapLights: true);
    }

    void Start()
    {
        Instance = this;
        ApplyCurrentState(snapLights: true);
    }

    void OnDisable()
    {
        WorldProgressionManager.OnDayAtmosphereApplied -= HandleDayApplied;
    }

    void OnDestroy()
    {
        WorldProgressionManager.OnDayAtmosphereApplied -= HandleDayApplied;
        if (Instance == this)
            Instance = null;
    }

    void HandleDayApplied(int day)
    {
        ApplyCurrentState(snapLights: true);
    }

    public void ApplyCurrentState(bool snapLights = true)
    {
        if (spots == null || spots.Length == 0)
            spots = GetComponentsInChildren<CarnivalSetupSpot>(true);

        GameManager gm = GameManager.Instance;
        int day = gm != null ? gm.currentDay : 1;
        bool cleanupDone = day >= 3 || (gm != null && gm.GetCarnivalConstructionCountForDay(1) >= 3);

        for (int i = 0; i < spots.Length; i++)
        {
            CarnivalSetupSpot spot = spots[i];
            if (spot == null) continue;

            bool completed = spot.IsCompletedForCurrentState(gm, day);
            bool superseded = false;
            if (!string.IsNullOrEmpty(spot.supersededBySpotId))
            {
                if (spot.requiredDay == 1)
                {
                    if (day >= 3) superseded = true;
                    else if (day == 2 && gm != null && gm.IsCarnivalSpotDone(spot.supersededBySpotId)) superseded = true;
                }
                else if (spot.requiredDay == 2)
                {
                    if (day >= 4) superseded = true;
                    else if (day == 3 && gm != null && gm.IsCarnivalSpotDone(spot.supersededBySpotId)) superseded = true;
                }
                else
                {
                    if (day > spot.requiredDay + 1) superseded = true;
                    else if (day == spot.requiredDay + 1 && gm != null && gm.IsCarnivalSpotDone(spot.supersededBySpotId)) superseded = true;
                }
            }

            bool showBefore;
            bool showBeacon;
            if (day <= 1)
            {
                // 1. günde köprü kapalı: yalnızca Aşama 1 kırık/dağınık görseli pasif durur; işaretçi ve etkileşim KAPALI.
                showBefore = (spot.requiredDay == 1);
                showBeacon = false;
            }
            else if (day == 2)
            {
                // 2. günde sıralı akış: önce Aşama 1 temizlik (3/3), bitince Aşama 2 stant iskeletleri.
                if (spot.requiredDay == 1)
                {
                    showBefore = !completed;
                    showBeacon = !completed;
                }
                else if (spot.requiredDay == 2)
                {
                    showBefore = cleanupDone && !completed;
                    showBeacon = cleanupDone && !completed;
                }
                else
                {
                    showBefore = false;
                    showBeacon = false;
                }
            }
            else
            {
                showBefore = (day == spot.requiredDay) && !completed;
                showBeacon = showBefore;
            }

            bool showAfter = (day >= 2) && completed && !superseded && !(day >= 4 && spot.hideAfterOnDay4);

            spot.ApplyVisualState(showBefore, showAfter, showBeacon);
        }

        if (snapLights)
        {
            IslandNightLightingController nightCtrl = IslandNightLightingController.Instance != null
                ? IslandNightLightingController.Instance
                : FindAnyObjectByType<IslandNightLightingController>();
            if (nightCtrl != null)
            {
                nightCtrl.RefreshNodeList();
                nightCtrl.ApplyAllNow(snapImmediate: true);
            }
        }
    }
}
