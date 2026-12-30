using UnityEngine;

public class NightTownGuideController : MonoBehaviour
{
    public static NightTownGuideController Instance { get; private set; }
    public static bool IsGuideActive => Instance != null && Instance.isGuideActive;
    public static Transform ActiveGuideTarget => IsGuideActive ? Instance.townDestinationTransform : null;

    public const string OptionalObjectiveText = "İsteğe bağlı: Akşam ışığında kasabayı gez";

    private static int visitedTownEveningDay = -1;
    private static int notifiedEveningDay = -1;

    [Header("Aktivasyon Koşulları")]
    public int minDay = 2;
    [Tooltip("17:30 = 17.5")]
    public float startHour = 17.5f;
    [Tooltip("23:00 = 23.0")]
    public float endHour = 23.0f;
    [Tooltip("Ertesi sabah sıfırlama saati (05:30 = 5.5)")]
    public float morningResetHour = 5.5f;

    [Header("Görsel Rota & Varış Trigger'ı")]
    public ParticleSystem[] wispEmitters;
    public Transform townDestinationTransform;
    public BoxCollider townArrivalTrigger;

    [Header("Bildirim Metinleri")]
    [TextArea(1, 3)]
    public string day2Notify = "Kasabanın fenerleri yandı… Uyumadan önce köprüden geçip akşam ışığında çevreyi gezebilirsin.";
    [TextArea(1, 3)]
    public string day3Notify = "Akşam ışıkları kasabayı sardı. Karnaval öncesi kasabada kısa bir yürüyüş yapabilirsin.";
    [TextArea(1, 3)]
    public string day4Notify = "Hasat Karnavalı gece ışıklarıyla parlıyor. Kasaba meydanına göz atabilirsin.";
    [TextArea(1, 3)]
    public string arrivalNotify = "Sıcak camlar, fenerler ve tüten bacalar… Ada gece bambaşka bir huzura bürünüyor.";

    private bool isGuideActive = false;
    private bool initialized = false;
    private Transform cachedPlayer;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        Instance = null;
        visitedTownEveningDay = -1;
        notifiedEveningDay = -1;
    }

    public static void ResetProgress()
    {
        visitedTownEveningDay = -1;
        notifiedEveningDay = -1;
    }

    public static void RefreshActiveInstance(bool snapImmediate)
    {
        NightTownGuideController ctrl = Instance != null
            ? Instance
            : FindAnyObjectByType<NightTownGuideController>();
        if (ctrl != null)
            ctrl.EvaluateState(snapImmediate);
    }

    void Awake()
    {
        Instance = this;
        EnsureArrivalRelay();
    }

    void Start()
    {
        Instance = this;
        EnsureArrivalRelay();
        EvaluateState(snapImmediate: true);
    }

    void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    void EnsureArrivalRelay()
    {
        if (townArrivalTrigger == null) return;
        townArrivalTrigger.isTrigger = true;
        NightTownGuideArrivalRelay relay = townArrivalTrigger.GetComponent<NightTownGuideArrivalRelay>();
        if (relay == null)
            relay = townArrivalTrigger.gameObject.AddComponent<NightTownGuideArrivalRelay>();
        relay.controller = this;
    }

    void Update()
    {
        EvaluateState(snapImmediate: false);

        if (isGuideActive)
        {
            TrySendEveningNotification();
            CheckPlayerInsideArrivalBounds();
        }
    }

    public void EvaluateState(bool snapImmediate)
    {
        GameManager gm = GameManager.Instance;
        int day = gm != null ? gm.currentDay : 1;
        float hour = gm != null ? Mathf.Repeat(gm.timeOfDay, 1f) * 24f : 6f;

        if (hour < morningResetHour)
        {
            if (visitedTownEveningDay == day) visitedTownEveningDay = -1;
            if (notifiedEveningDay == day) notifiedEveningDay = -1;
        }

        bool shouldBeActive = gm != null
            && day >= minDay
            && hour >= startHour
            && hour < endHour
            && visitedTownEveningDay != day
            && !EndingManager.isEndingActive;

        if (!initialized || shouldBeActive != isGuideActive || snapImmediate)
        {
            initialized = true;
            isGuideActive = shouldBeActive;
            ApplyEmittersState(shouldBeActive, snapImmediate);
        }
    }

    void ApplyEmittersState(bool active, bool snapImmediate)
    {
        if (wispEmitters == null) return;

        for (int i = 0; i < wispEmitters.Length; i++)
        {
            ParticleSystem ps = wispEmitters[i];
            if (ps == null) continue;

            if (active)
            {
                if (!ps.gameObject.activeSelf)
                    ps.gameObject.SetActive(true);

                var emission = ps.emission;
                emission.enabled = true;

                if (snapImmediate)
                {
                    ps.Clear(true);
                    ps.Simulate(2.5f, true, true);
                    ps.Play(true);
                }
                else if (!ps.isPlaying)
                {
                    ps.Play(true);
                }
            }
            else
            {
                var emission = ps.emission;
                emission.enabled = false;

                if (snapImmediate)
                {
                    ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    if (ps.gameObject.activeSelf)
                        ps.gameObject.SetActive(false);
                }
                else
                {
                    ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                }
            }
        }
    }

    void TrySendEveningNotification()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null) return;

        int day = gm.currentDay;
        if (notifiedEveningDay == day) return;

        if (PauseMenuManager.isPaused) return;
        if (NPCDialogue.isDialogueActive || CozyDialogueUI.IsOpen) return;
        if (FlowerBloomCinematic.isCinematicActive) return;
        if (EndingManager.isEndingActive) return;
        if (SceneFader.IsFading) return;
        if (SleepDreamManager.Instance != null && SleepDreamManager.Instance.IsSleeping) return;

        notifiedEveningDay = day;
        string msg = day == 2 ? day2Notify : (day == 3 ? day3Notify : day4Notify);
        CozyHUDManager.Notify(msg, 4.5f);
    }

    void CheckPlayerInsideArrivalBounds()
    {
        if (townArrivalTrigger == null || !isGuideActive) return;

        if (cachedPlayer == null || !cachedPlayer.gameObject.activeInHierarchy)
        {
            GameObject player = GameObject.FindWithTag("Player");
            if (player == null) player = GameObject.Find("Mobile_FreeSample_male_1");
            if (player != null) cachedPlayer = player.transform;
        }

        if (cachedPlayer == null) return;

        Vector3 probePos = cachedPlayer.position + Vector3.up * 0.9f;
        if (townArrivalTrigger.bounds.Contains(probePos))
        {
            NotifyTownArrived();
        }
    }

    public void NotifyTownArrived()
    {
        if (!isGuideActive) return;

        GameManager gm = GameManager.Instance;
        int day = gm != null ? gm.currentDay : minDay;
        if (visitedTownEveningDay == day) return;

        visitedTownEveningDay = day;
        isGuideActive = false;
        ApplyEmittersState(false, snapImmediate: false);

        if (!string.IsNullOrEmpty(arrivalNotify))
            CozyHUDManager.Notify(arrivalNotify, 4.2f);
    }
}

public class NightTownGuideArrivalRelay : MonoBehaviour
{
    public NightTownGuideController controller;

    void OnTriggerEnter(Collider other)
    {
        if (controller == null || other == null) return;
        if (other.CompareTag("Player") || other.gameObject.name == "Mobile_FreeSample_male_1" || other.GetComponentInParent<CharacterMovement>() != null)
        {
            controller.NotifyTownArrived();
        }
    }
}
