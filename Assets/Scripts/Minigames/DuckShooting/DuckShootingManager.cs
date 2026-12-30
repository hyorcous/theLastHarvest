using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

public class DuckShootingManager : MonoBehaviour
{
    public static event Action OnRequestExitMinigame;
    private static readonly System.Collections.Generic.HashSet<DuckShootingManager> ActiveInstances = new System.Collections.Generic.HashSet<DuckShootingManager>();

    public static bool IsAnyActive
    {
        get
        {
            foreach (DuckShootingManager m in ActiveInstances)
            {
                if (m != null && (m.IsPlaying || m.IsResultOpen)) return true;
            }
            return false;
        }
    }

    public static bool IsAnyPlaying
    {
        get
        {
            foreach (DuckShootingManager m in ActiveInstances)
            {
                if (m != null && m.IsPlaying) return true;
            }
            return false;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        OnRequestExitMinigame = null;
        ActiveInstances.Clear();
    }

    [Header("Gallery Rules")]
    public int maxAmmo = 12;
    public float roundDuration = 60f;
    public float endRoundDelay = 0.75f;
    [Tooltip("Ayrı sahnede (DuckShootingScene) true, prefab içinde false olmalıdır.")]
    public bool autoStartOnPlay = false;
    [Tooltip("Tek başına açıldığında 'Tezgâhtan Ayrıl' butonunun döneceği ana sahne adı.")]
    public string standaloneExitSceneName = "IslandScene";

    [Header("References")]
    public Camera boothCamera;
    public DuckShootingUI ui;
    public Transform targetsRoot;
    public AirRifleController airRifle;
    public GameObject counterRifleVisual;

    [Header("Shooting")]
    public LayerMask shootableLayers = ~0;
    public float maxShootDistance = 20f;

    [Header("Optional Audio Fallback (airRifle atanmamışsa)")]
    public AudioSource audioSource;
    public AudioClip shootClip;
    public AudioClip hitClip;
    public AudioClip penaltyClip;
    [Range(0f, 1f)] public float soundVolume = 0.85f;

    public event Action OnMinigameClosed;

    public bool IsPlaying { get; private set; }
    public bool IsResultOpen { get; private set; }
    public int CurrentAmmo { get; private set; }
    public int CurrentScore { get; private set; }
    public float TimeRemaining { get; private set; }
    public int ShotsFired { get; private set; }
    public int DucksHit { get; private set; }
    public int PenaltyHits { get; private set; }
    public int ShotsMissed { get; private set; }

    private DuckTarget[] targets;
    private bool consumedEscapeThisFrame;
    private bool waitingForRoundEnd;
    private Coroutine delayedEndCoroutine;
    private bool hidCozyHUD;
    private GameObject hiddenCozyHUDObject;

    void Awake()
    {
        if (audioSource == null)
        {
            audioSource = GetComponent<AudioSource>();
        }

        if (airRifle == null && boothCamera != null)
        {
            airRifle = boothCamera.GetComponentInChildren<AirRifleController>(true);
        }

        CacheTargets();

        if (ui != null)
        {
            ui.BindCallbacks(RestartRound, ExitMinigame);
        }
    }

    void Start()
    {
        if (autoStartOnPlay)
        {
            StartMinigame();
        }
        else if (ui != null)
        {
            ui.SetVisible(false);
        }
    }

    void CacheTargets()
    {
        if (targetsRoot != null)
        {
            targets = targetsRoot.GetComponentsInChildren<DuckTarget>(true);
        }
        else
        {
            targets = GetComponentsInChildren<DuckTarget>(true);
        }
    }

    void EnsureMinigameEventSystemActive()
    {
        Scene myScene = gameObject.scene;
        EventSystem myES = null;

        if (myScene.IsValid() && myScene.isLoaded)
        {
            GameObject[] roots = myScene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                EventSystem found = roots[i].GetComponentInChildren<EventSystem>(true);
                if (found != null)
                {
                    myES = found;
                    break;
                }
            }
        }

        if (myES != null)
        {
            if (!myES.gameObject.activeSelf) myES.gameObject.SetActive(true);
            myES.enabled = true;
            BaseInputModule mod = myES.GetComponent<BaseInputModule>();
            if (mod != null) mod.enabled = true;
            EventSystem.current = myES;
        }
    }

    public void RestartRound()
    {
        Time.timeScale = 1f;
        StartMinigame();
    }

    public void StartMinigame()
    {
        Time.timeScale = 1f;

        if (delayedEndCoroutine != null)
        {
            StopCoroutine(delayedEndCoroutine);
            delayedEndCoroutine = null;
        }

        if (targets == null || targets.Length == 0)
        {
            CacheTargets();
        }

        CurrentAmmo = maxAmmo;
        CurrentScore = 0;
        TimeRemaining = roundDuration;
        ShotsFired = 0;
        DucksHit = 0;
        PenaltyHits = 0;
        ShotsMissed = 0;
        IsPlaying = true;
        IsResultOpen = false;
        waitingForRoundEnd = false;
        consumedEscapeThisFrame = false;

        HideFarmHUDIfPresent();
        EnsureMinigameEventSystemActive();

        if (counterRifleVisual != null)
        {
            counterRifleVisual.SetActive(false);
        }

        if (targets != null)
        {
            for (int i = 0; i < targets.Length; i++)
            {
                if (targets[i] != null)
                {
                    targets[i].ResetTarget();
                }
            }
        }

        if (boothCamera != null)
        {
            boothCamera.gameObject.SetActive(true);
            boothCamera.enabled = true;
        }

        if (airRifle != null)
        {
            airRifle.gameObject.SetActive(true);
            airRifle.CaptureRestingPose();
            airRifle.BeginSession();
        }

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = false;

        if (ui != null)
        {
            ui.BindCallbacks(RestartRound, ExitMinigame);
            ui.ShowGameplayHUD();
            ui.UpdateCrosshairPosition(Input.mousePosition);
            ui.UpdateHUD(CurrentScore, TimeRemaining, CurrentAmmo, maxAmmo);
        }
    }

    void Update()
    {
        if (IsPlaying)
        {
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                consumedEscapeThisFrame = true;
                EndRound(true);
                return;
            }

            if (airRifle != null)
            {
                airRifle.UpdateAim(Input.mousePosition);
            }

            if (ui != null)
            {
                ui.UpdateCrosshairPosition(Input.mousePosition);
            }

            if (waitingForRoundEnd)
            {
                return;
            }

            TimeRemaining -= Time.deltaTime;
            if (TimeRemaining <= 0f)
            {
                TimeRemaining = 0f;
                UpdateHUD();
                EndRound(false);
                return;
            }

            UpdateHUD();

            if (Input.GetMouseButtonDown(0))
            {
                HandleShot();
            }
        }
        else if (IsResultOpen)
        {
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                consumedEscapeThisFrame = true;
                ExitMinigame();
            }
        }
    }

    void LateUpdate()
    {
        if (consumedEscapeThisFrame)
        {
            consumedEscapeThisFrame = false;
            if (PauseMenuManager.Instance != null && PauseMenuManager.isPaused)
            {
                PauseMenuManager.Instance.ResumeGame();
            }
        }
    }

    void HandleShot()
    {
        if (boothCamera == null) return;

        if (airRifle != null && !airRifle.CanFire)
        {
            return;
        }

        if (CurrentAmmo <= 0)
        {
            if (airRifle != null) airRifle.TriggerEmptyClick();
            return;
        }

        CurrentAmmo--;
        ShotsFired++;

        Vector2 mousePos = Input.mousePosition;
        Ray ray = boothCamera.ScreenPointToRay(mousePos);
        Vector3 impactPoint = ray.GetPoint(10f);
        bool hitAnyTarget = false;
        bool hitPenalty = false;

        if (Physics.Raycast(ray, out RaycastHit hit, maxShootDistance, shootableLayers, QueryTriggerInteraction.Ignore))
        {
            impactPoint = hit.point;
            DuckTarget target = hit.collider.GetComponentInParent<DuckTarget>();
            if (target != null && target.CanBeHit)
            {
                int points = target.OnHit(hit.point);
                if (points > 0)
                {
                    hitAnyTarget = true;
                    DucksHit++;
                    CurrentScore += points;

                    if (airRifle == null) PlayOptionalClip(hitClip);

                    if (ui != null)
                    {
                        ui.PulseCrosshair(true, false);
                        Color labelColor = target.targetType == DuckTargetType.BonusGold
                            ? new Color(1f, 0.90f, 0.25f, 1f)
                            : (target.targetType == DuckTargetType.FastRed
                                ? new Color(1f, 0.52f, 0.28f, 1f)
                                : new Color(1f, 0.96f, 0.45f, 1f));
                        ui.SpawnFloatingScore("+" + points, mousePos, labelColor);
                    }
                }
                else if (points < 0)
                {
                    hitAnyTarget = true;
                    hitPenalty = true;
                    PenaltyHits++;
                    CurrentScore += points;

                    if (airRifle == null) PlayOptionalClip(penaltyClip);

                    if (ui != null)
                    {
                        ui.PulseCrosshair(false, true);
                        ui.SpawnFloatingScore(points.ToString(), mousePos, new Color(1f, 0.30f, 0.28f, 1f));
                    }
                }
                else
                {
                    RegisterMiss(mousePos);
                }
            }
            else
            {
                RegisterMiss(mousePos);
            }
        }
        else
        {
            RegisterMiss(mousePos);
        }

        if (airRifle != null)
        {
            airRifle.TriggerFire(impactPoint, hitAnyTarget, hitPenalty);
        }
        else
        {
            PlayOptionalClip(shootClip);
        }

        UpdateHUD();

        if (CurrentAmmo <= 0)
        {
            waitingForRoundEnd = true;
            delayedEndCoroutine = StartCoroutine(DelayedEndRound());
        }
    }

    void RegisterMiss(Vector2 mousePos)
    {
        ShotsMissed++;
        if (ui != null)
        {
            ui.PulseCrosshair(false, false);
            ui.SpawnFloatingScore("ISKA", mousePos, new Color(0.86f, 0.88f, 0.92f, 0.95f));
        }
    }

    IEnumerator DelayedEndRound()
    {
        yield return new WaitForSeconds(Mathf.Max(0.15f, endRoundDelay));
        delayedEndCoroutine = null;
        if (IsPlaying)
        {
            EndRound(false);
        }
    }

    void UpdateHUD()
    {
        if (ui != null)
        {
            ui.UpdateHUD(CurrentScore, TimeRemaining, CurrentAmmo, maxAmmo);
        }
    }

    void EndRound(bool endedByEscape)
    {
        if (delayedEndCoroutine != null)
        {
            StopCoroutine(delayedEndCoroutine);
            delayedEndCoroutine = null;
        }

        waitingForRoundEnd = false;
        IsPlaying = false;
        IsResultOpen = true;

        EnsureMinigameEventSystemActive();
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        int totalPositive = DucksHit;
        float accuracy = ShotsFired > 0 ? (totalPositive / (float)ShotsFired) * 100f : 0f;

        string prizeTitle;
        Color prizeColor;
        if (endedByEscape)
        {
            prizeTitle = "POLİGONDAN ÇIKILDI";
            prizeColor = new Color(0.95f, 0.90f, 0.80f, 1f);
        }
        else if (CurrentScore >= 180)
        {
            prizeTitle = "Büyük Ödül! (Usta Nişancı)";
            prizeColor = new Color(1f, 0.86f, 0.25f, 1f);
        }
        else if (CurrentScore >= 100)
        {
            prizeTitle = "Orta Ödül! (İyi Atış)";
            prizeColor = new Color(0.62f, 0.95f, 0.62f, 1f);
        }
        else
        {
            prizeTitle = "Teselli Ödülü (Tekrar Dene)";
            prizeColor = new Color(1f, 0.68f, 0.45f, 1f);
        }

        if (!endedByEscape && CurrentScore >= 100)
        {
            CarnivalRewardManager.TryAwardMinigameReward(CarnivalRewardManager.DuckShootingId);
        }

        if (ui != null)
        {
            ui.ShowResultPanel(prizeTitle, prizeColor, CurrentScore, accuracy, DucksHit, CurrentAmmo, maxAmmo);
        }
    }

    public void ExitMinigame()
    {
        if (delayedEndCoroutine != null)
        {
            StopCoroutine(delayedEndCoroutine);
            delayedEndCoroutine = null;
        }

        Time.timeScale = 1f;
        waitingForRoundEnd = false;
        IsPlaying = false;
        IsResultOpen = false;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (airRifle != null)
        {
            airRifle.RestoreCameraPose();
        }

        RestoreFarmHUDIfHidden();

        if (OnMinigameClosed != null)
        {
            if (ui != null) ui.SetVisible(false);
            OnMinigameClosed.Invoke();
        }
        else if (OnRequestExitMinigame != null)
        {
            if (ui != null) ui.SetVisible(false);
            OnRequestExitMinigame.Invoke();
        }
        else if (!string.IsNullOrEmpty(standaloneExitSceneName))
        {
            Debug.Log("[DuckShootingManager] Bağımsız moddan ana sahneye dönülüyor: " + standaloneExitSceneName);
            SceneManager.LoadScene(standaloneExitSceneName);
        }
    }

    void HideFarmHUDIfPresent()
    {
        if (hidCozyHUD) return;

        if (CozyHUDManager.Instance != null && CozyHUDManager.Instance.gameObject.activeSelf)
        {
            hiddenCozyHUDObject = CozyHUDManager.Instance.gameObject;
            hiddenCozyHUDObject.SetActive(false);
            hidCozyHUD = true;
        }
    }

    void RestoreFarmHUDIfHidden()
    {
        if (!hidCozyHUD) return;

        if (hiddenCozyHUDObject != null)
        {
            hiddenCozyHUDObject.SetActive(true);
        }

        hiddenCozyHUDObject = null;
        hidCozyHUD = false;
    }

    void PlayOptionalClip(AudioClip clip)
    {
        if (audioSource != null && clip != null)
        {
            audioSource.PlayOneShot(clip, soundVolume);
        }
    }

    void OnEnable()
    {
        ActiveInstances.Add(this);
    }

    void OnDisable()
    {
        ActiveInstances.Remove(this);
    }

    void OnDestroy()
    {
        ActiveInstances.Remove(this);
        RestoreFarmHUDIfHidden();
    }
}
