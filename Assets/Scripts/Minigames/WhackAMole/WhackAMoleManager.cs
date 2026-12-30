using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

public class WhackAMoleManager : MonoBehaviour
{
    public static event Action OnRequestExitMinigame;
    private static readonly HashSet<WhackAMoleManager> ActiveInstances = new HashSet<WhackAMoleManager>();

    public static bool IsAnyActive
    {
        get
        {
            foreach (WhackAMoleManager m in ActiveInstances)
            {
                if (m != null && (m.IsPlaying || m.IsResultOpen)) return true;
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

    [Header("Round Settings")]
    public float roundDuration = 35f;
    public float startSpawnInterval = 0.85f;
    public float endSpawnInterval = 0.38f;
    public float normalStayDuration = 1.25f;
    public float goldStayDuration = 0.78f;
    public float penaltyStayDuration = 1.15f;
    public bool autoStartOnPlay = true;
    public string standaloneExitSceneName = "IslandScene";

    [Header("References")]
    public Camera boothCamera;
    public WhackAMoleUI ui;
    public Transform holesRoot;
    public MalletController mallet;
    public Transform playfieldPlaneTransform;
    public LayerMask shootableLayers = ~0;

    [Header("Optional Audio")]
    public AudioSource audioSource;
    public AudioClip popUpClip;
    public AudioClip whackHitClip;
    public AudioClip whackGoldClip;
    public AudioClip whackPenaltyClip;
    public AudioClip whackMissClip;
    public AudioClip winClip;
    [Range(0f, 1f)] public float soundVolume = 0.85f;

    public bool IsPlaying { get; private set; }
    public bool IsResultOpen { get; private set; }
    public int CurrentScore { get; private set; }
    public float TimeRemaining { get; private set; }
    public int HitsCount { get; private set; }
    public int SwingsCount { get; private set; }
    public int CurrentStreak { get; private set; }
    public int BestStreak { get; private set; }

    public int ComboMultiplier => CurrentStreak >= 5 ? 2 : 1;

    private MoleHole[] holes;
    private float spawnTimer;
    private bool consumedEscapeThisFrame;
    private GameObject hiddenCozyHUDObject;
    private bool hidCozyHUD;

    void Awake()
    {
        if (audioSource == null) audioSource = GetComponent<AudioSource>();
        if (holesRoot != null) holes = holesRoot.GetComponentsInChildren<MoleHole>(true);
        else holes = GetComponentsInChildren<MoleHole>(true);

        if (ui != null) ui.BindCallbacks(RestartRound, ExitMinigame);
    }

    void Start()
    {
        if (autoStartOnPlay) StartMinigame();
        else if (ui != null) ui.SetVisible(false);
    }

    void EnsureMinigameEventSystemActive()
    {
        Scene myScene = gameObject.scene;
        if (!myScene.IsValid() || !myScene.isLoaded) return;

        GameObject[] roots = myScene.GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++)
        {
            EventSystem es = roots[i].GetComponentInChildren<EventSystem>(true);
            if (es != null)
            {
                if (!es.gameObject.activeSelf) es.gameObject.SetActive(true);
                es.enabled = true;
                BaseInputModule mod = es.GetComponent<BaseInputModule>();
                if (mod != null) mod.enabled = true;
                EventSystem.current = es;
                break;
            }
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

        if (holes == null || holes.Length == 0)
        {
            holes = holesRoot != null
                ? holesRoot.GetComponentsInChildren<MoleHole>(true)
                : GetComponentsInChildren<MoleHole>(true);
        }

        if (holes != null)
        {
            for (int i = 0; i < holes.Length; i++)
            {
                if (holes[i] != null) holes[i].ResetHole();
            }
        }

        CurrentScore = 0;
        TimeRemaining = roundDuration;
        HitsCount = 0;
        SwingsCount = 0;
        CurrentStreak = 0;
        BestStreak = 0;
        spawnTimer = 0.25f;
        IsPlaying = true;
        IsResultOpen = false;
        consumedEscapeThisFrame = false;

        HideFarmHUDIfPresent();
        EnsureMinigameEventSystemActive();

        if (mallet != null)
        {
            mallet.gameObject.SetActive(true);
            mallet.ResetMallet();
        }

        if (boothCamera != null)
        {
            boothCamera.gameObject.SetActive(true);
            boothCamera.enabled = true;
        }

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (ui != null)
        {
            ui.BindCallbacks(RestartRound, ExitMinigame);
            ui.ShowGameplayHUD();
            ui.UpdateHUD(CurrentScore, TimeRemaining, CurrentStreak, ComboMultiplier);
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

            TimeRemaining -= Time.deltaTime;
            if (TimeRemaining <= 0f)
            {
                TimeRemaining = 0f;
                UpdateHUD();
                EndRound(false);
                return;
            }

            if (mallet != null) mallet.UpdateTracking(Input.mousePosition);

            UpdateSpawning();

            if (Input.GetMouseButtonDown(0))
            {
                HandleSwingClick();
            }

            UpdateHUD();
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

    void UpdateSpawning()
    {
        if (holes == null || holes.Length == 0) return;

        spawnTimer -= Time.deltaTime;
        if (spawnTimer > 0f) return;

        float progress = 1f - Mathf.Clamp01(TimeRemaining / Mathf.Max(1f, roundDuration));
        float currentInterval = Mathf.Lerp(startSpawnInterval, endSpawnInterval, progress);
        spawnTimer = currentInterval;

        int maxConcurrent = TimeRemaining <= 12f ? 3 : 2;
        int activeCount = 0;
        List<MoleHole> freeHoles = new List<MoleHole>();

        for (int i = 0; i < holes.Length; i++)
        {
            MoleHole h = holes[i];
            if (h == null) continue;
            if (h.IsBusy) activeCount++;
            else freeHoles.Add(h);
        }

        if (activeCount >= maxConcurrent || freeHoles.Count == 0) return;

        MoleHole chosen = freeHoles[UnityEngine.Random.Range(0, freeHoles.Count)];
        float roll = UnityEngine.Random.value;
        MoleType chosenType;
        float stay;
        if (roll < 0.65f)
        {
            chosenType = MoleType.Normal;
            stay = Mathf.Lerp(normalStayDuration, normalStayDuration * 0.72f, progress);
        }
        else if (roll < 0.83f)
        {
            chosenType = MoleType.Gold;
            stay = goldStayDuration;
        }
        else
        {
            chosenType = MoleType.Penalty;
            stay = penaltyStayDuration;
        }

        chosen.Popup(chosenType, stay);
        PlayOptionalClip(popUpClip);
    }

    void HandleSwingClick()
    {
        if (boothCamera == null) return;
        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;

        SwingsCount++;
        Vector2 mousePos = Input.mousePosition;
        Ray ray = boothCamera.ScreenPointToRay(mousePos);
        Vector3 impactPos = ray.GetPoint(2.2f);
        bool hitPositive = false;
        bool hitPenalty = false;

        if (Physics.Raycast(ray, out RaycastHit hit, 12f, shootableLayers, QueryTriggerInteraction.Ignore))
        {
            impactPos = hit.point;
            MoleHole hole = hit.collider.GetComponentInParent<MoleHole>();
            if (hole != null && hole.Whack(out int basePoints))
            {
                if (basePoints > 0)
                {
                    hitPositive = true;
                    HitsCount++;
                    CurrentStreak++;
                    if (CurrentStreak > BestStreak) BestStreak = CurrentStreak;
                    int awarded = basePoints * ComboMultiplier;
                    CurrentScore += awarded;

                    PlayOptionalClip(basePoints >= 30 ? whackGoldClip : whackHitClip);

                    if (ui != null)
                    {
                        Color col = basePoints >= 30
                            ? new Color(1f, 0.88f, 0.25f, 1f)
                            : new Color(0.68f, 1f, 0.62f, 1f);
                        string lbl = ComboMultiplier > 1 ? $"+{awarded} (x{ComboMultiplier})" : $"+{awarded}";
                        ui.SpawnFloatingScore(lbl, mousePos, col);
                    }
                }
                else
                {
                    hitPenalty = true;
                    CurrentStreak = 0;
                    CurrentScore += basePoints;
                    PlayOptionalClip(whackPenaltyClip);

                    if (ui != null)
                    {
                        ui.SpawnFloatingScore(basePoints.ToString(), mousePos, new Color(1f, 0.30f, 0.28f, 1f));
                    }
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

        if (mallet != null) mallet.TriggerSwing(impactPos, hitPositive, hitPenalty);
        UpdateHUD();
    }

    void RegisterMiss(Vector2 mousePos)
    {
        CurrentStreak = 0;
        PlayOptionalClip(whackMissClip);
        if (ui != null)
        {
            ui.SpawnFloatingScore("ISKA", mousePos, new Color(0.86f, 0.88f, 0.92f, 0.92f));
        }
    }

    void UpdateHUD()
    {
        if (ui != null)
        {
            ui.UpdateHUD(CurrentScore, TimeRemaining, CurrentStreak, ComboMultiplier);
        }
    }

    void EndRound(bool endedByEscape)
    {
        IsPlaying = false;
        IsResultOpen = true;

        if (holes != null)
        {
            for (int i = 0; i < holes.Length; i++)
            {
                if (holes[i] != null) holes[i].ResetHole();
            }
        }

        if (mallet != null) mallet.ResetMallet();

        EnsureMinigameEventSystemActive();
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        float accuracy = SwingsCount > 0 ? (HitsCount / (float)SwingsCount) * 100f : 0f;
        string title;
        Color col;
        if (endedByEscape)
        {
            title = "TEZGÂHTAN ÇIKILDI";
            col = new Color(0.95f, 0.90f, 0.80f, 1f);
        }
        else if (CurrentScore >= 220)
        {
            title = "Büyük Ödül! (Şimşek Tokmak)";
            col = new Color(1f, 0.86f, 0.25f, 1f);
            PlayOptionalClip(winClip);
        }
        else if (CurrentScore >= 120)
        {
            title = "Orta Ödül! (Hızlı Refleks)";
            col = new Color(0.62f, 0.95f, 0.62f, 1f);
        }
        else
        {
            title = "Tekrar Dene";
            col = new Color(1f, 0.68f, 0.45f, 1f);
        }

        if (!endedByEscape && CurrentScore >= 120)
        {
            CarnivalRewardManager.TryAwardMinigameReward(CarnivalRewardManager.WhackAMoleId);
        }

        if (ui != null)
        {
            ui.ShowResultPanel(title, col, CurrentScore, HitsCount, accuracy, BestStreak);
        }
    }

    public void ExitMinigame()
    {
        Time.timeScale = 1f;
        IsPlaying = false;
        IsResultOpen = false;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        RestoreFarmHUDIfHidden();

        if (OnRequestExitMinigame != null)
        {
            if (ui != null) ui.SetVisible(false);
            OnRequestExitMinigame.Invoke();
        }
        else if (!string.IsNullOrEmpty(standaloneExitSceneName))
        {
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
        if (hiddenCozyHUDObject != null) hiddenCozyHUDObject.SetActive(true);
        hiddenCozyHUDObject = null;
        hidCozyHUD = false;
    }

    void PlayOptionalClip(AudioClip clip)
    {
        if (audioSource != null && clip != null) audioSource.PlayOneShot(clip, soundVolume);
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
