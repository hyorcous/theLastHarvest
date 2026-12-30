using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

public class RingTossManager : MonoBehaviour
{
    public static event Action OnRequestExitMinigame;
    private static readonly HashSet<RingTossManager> ActiveInstances = new HashSet<RingTossManager>();

    public static bool IsAnyActive
    {
        get
        {
            foreach (RingTossManager m in ActiveInstances)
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
    public int maxRings = 8;
    public float nextRingDelay = 0.6f;
    public bool autoStartOnPlay = true;
    public string standaloneExitSceneName = "IslandScene";

    [Header("References")]
    public Camera boothCamera;
    public RingTossUI ui;
    public Transform boothSpace;
    public Transform targetsRoot;
    public Transform heldRingPivot;
    public GameObject[] stackRingVisuals;
    public GameObject tossRingPrefab;
    public Material[] ringMaterials;
    public LineRenderer trajectoryPreview;

    [Header("Throw Tuning")]
    public float minThrowSpeed = 2.45f;
    public float maxThrowSpeed = 4.65f;
    public float launchAngleDeg = 36f;
    public float maxAimYawDeg = 28f;
    public float chargeSpeed = 1.15f;
    public float gravity = 9.2f;
    public int previewPoints = 14;
    public float previewTimeSpan = 0.30f;

    [Header("Optional Audio")]
    public AudioSource audioSource;
    public AudioClip throwClip;
    public AudioClip ringLandWoodClip;
    public AudioClip ringScoreGlassClip;
    public AudioClip winClip;
    [Range(0f, 1f)] public float soundVolume = 0.85f;

    public bool IsPlaying { get; private set; }
    public bool IsResultOpen { get; private set; }
    public int RingsRemaining { get; private set; }
    public int CurrentScore { get; private set; }
    public int RingsScored { get; private set; }

    private RingTargetPeg[] pegs;
    private readonly List<GameObject> spawnedRings = new List<GameObject>();
    private int activeFlyingRings;

    private bool isRingReady;
    private bool isCharging;
    private float chargeElapsed;
    private float currentPower;
    private float currentAimYaw;
    private bool consumedEscapeThisFrame;

    private Vector3 heldBaseLocalPos;
    private Quaternion heldBaseLocalRot;
    private bool hasHeldBasePose;
    private Coroutine reloadCoroutine;
    private GameObject hiddenCozyHUDObject;
    private bool hidCozyHUD;

    void Awake()
    {
        if (audioSource == null) audioSource = GetComponent<AudioSource>();
        if (boothSpace == null) boothSpace = transform;
        if (targetsRoot != null) pegs = targetsRoot.GetComponentsInChildren<RingTargetPeg>(true);
        else pegs = GetComponentsInChildren<RingTargetPeg>(true);

        if (heldRingPivot != null)
        {
            heldBaseLocalPos = heldRingPivot.localPosition;
            heldBaseLocalRot = heldRingPivot.localRotation;
            hasHeldBasePose = true;
        }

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

        if (reloadCoroutine != null)
        {
            StopCoroutine(reloadCoroutine);
            reloadCoroutine = null;
        }

        ClearSpawnedRings();

        if (pegs != null)
        {
            for (int i = 0; i < pegs.Length; i++)
            {
                if (pegs[i] != null) pegs[i].ResetPeg();
            }
        }

        RingsRemaining = maxRings;
        CurrentScore = 0;
        RingsScored = 0;
        activeFlyingRings = 0;
        isRingReady = true;
        isCharging = false;
        chargeElapsed = 0f;
        currentPower = 0f;
        consumedEscapeThisFrame = false;
        IsPlaying = true;
        IsResultOpen = false;

        HideFarmHUDIfPresent();
        EnsureMinigameEventSystemActive();
        UpdateStackVisuals();
        ShowHeldRingForNextThrow();

        if (trajectoryPreview != null) trajectoryPreview.enabled = false;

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
            ui.UpdateHUD(CurrentScore, RingsRemaining, maxRings);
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

            if (isRingReady)
            {
                UpdateAimAndCharge();
            }
            else if (trajectoryPreview != null && trajectoryPreview.enabled)
            {
                trajectoryPreview.enabled = false;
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

    void UpdateAimAndCharge()
    {
        float normX = Mathf.Clamp01(Input.mousePosition.x / Mathf.Max(1f, Screen.width));
        float targetYaw = Mathf.Lerp(-maxAimYawDeg, maxAimYawDeg, normX);
        currentAimYaw = Mathf.Lerp(currentAimYaw, targetYaw, Mathf.Clamp01(14f * Time.deltaTime));

        bool pointerOverUI = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();

        if (Input.GetMouseButtonDown(0) && !pointerOverUI)
        {
            isCharging = true;
            chargeElapsed = 0f;
            currentPower = 0f;
        }

        if (isCharging && Input.GetMouseButton(0))
        {
            chargeElapsed += Time.deltaTime;
            currentPower = Mathf.PingPong(chargeElapsed * chargeSpeed, 1f);
            if (ui != null) ui.UpdatePowerBar(currentPower, true);
            UpdateTrajectoryPreview(currentPower);
        }
        else if (isCharging && Input.GetMouseButtonUp(0))
        {
            LaunchHeldRing(currentPower);
            isCharging = false;
            if (ui != null) ui.UpdatePowerBar(0f, false);
            if (trajectoryPreview != null) trajectoryPreview.enabled = false;
        }
        else
        {
            if (ui != null) ui.UpdatePowerBar(0f, false);
            if (trajectoryPreview != null) trajectoryPreview.enabled = false;
        }

        // Update held ring pose (rotates with aim, pulls slightly back while charging)
        if (heldRingPivot != null && hasHeldBasePose)
        {
            float pullBack = isCharging ? currentPower * 0.14f : 0f;
            float tiltUp = isCharging ? currentPower * 16f : 0f;
            Vector3 lateralShift = new Vector3((normX - 0.5f) * 0.24f, 0f, -pullBack);
            heldRingPivot.localPosition = heldBaseLocalPos + lateralShift;
            heldRingPivot.localRotation = heldBaseLocalRot * Quaternion.Euler(-tiltUp, currentAimYaw, 0f);
        }
    }

    Vector3 ComputeLaunchVelocity(float power01)
    {
        float speed = Mathf.Lerp(minThrowSpeed, maxThrowSpeed, Mathf.Clamp01(power01));
        Quaternion yawRot = boothSpace != null
            ? boothSpace.rotation * Quaternion.Euler(0f, currentAimYaw, 0f)
            : Quaternion.Euler(0f, currentAimYaw, 0f);

        Vector3 forward = yawRot * Vector3.forward;
        float pitchRad = launchAngleDeg * Mathf.Deg2Rad;
        Vector3 dir = (forward * Mathf.Cos(pitchRad) + Vector3.up * Mathf.Sin(pitchRad)).normalized;
        return dir * speed;
    }

    void UpdateTrajectoryPreview(float power01)
    {
        if (trajectoryPreview == null || heldRingPivot == null) return;
        trajectoryPreview.enabled = true;
        int pts = Mathf.Max(2, previewPoints);
        trajectoryPreview.positionCount = pts;

        Vector3 startPos = heldRingPivot.position;
        Vector3 v0 = ComputeLaunchVelocity(power01);

        for (int i = 0; i < pts; i++)
        {
            float t = (i / (float)(pts - 1)) * previewTimeSpan;
            Vector3 p = startPos + v0 * t + 0.5f * Vector3.down * gravity * t * t;
            trajectoryPreview.SetPosition(i, p);
        }
    }

    void LaunchHeldRing(float power01)
    {
        if (tossRingPrefab == null || heldRingPivot == null) return;

        int ringIndex = maxRings - RingsRemaining;
        RingsRemaining--;
        isRingReady = false;
        activeFlyingRings++;

        Material ringMat = (ringMaterials != null && ringMaterials.Length > 0)
            ? ringMaterials[ringIndex % ringMaterials.Length]
            : null;

        GameObject ringObj = Instantiate(tossRingPrefab, heldRingPivot.position, Quaternion.identity);
        spawnedRings.Add(ringObj);

        TossRing tr = ringObj.GetComponent<TossRing>();
        if (tr != null)
        {
            tr.gravity = gravity;
            tr.SetMaterial(ringMat);
            tr.Launch(
                heldRingPivot.position,
                ComputeLaunchVelocity(power01),
                boothSpace,
                pegs,
                HandleRingScored,
                HandleRingWoodBounce,
                HandleRingSettled
            );
        }

        if (heldRingPivot != null) heldRingPivot.gameObject.SetActive(false);
        UpdateStackVisuals();
        PlayOptionalClip(throwClip);

        if (ui != null) ui.UpdateHUD(CurrentScore, RingsRemaining, maxRings);

        if (RingsRemaining > 0)
        {
            reloadCoroutine = StartCoroutine(ReloadNextRingRoutine());
        }
    }

    IEnumerator ReloadNextRingRoutine()
    {
        yield return new WaitForSeconds(Mathf.Max(0.1f, nextRingDelay));
        reloadCoroutine = null;
        if (IsPlaying && RingsRemaining > 0)
        {
            ShowHeldRingForNextThrow();
            isRingReady = true;
        }
    }

    void ShowHeldRingForNextThrow()
    {
        if (heldRingPivot == null) return;
        heldRingPivot.gameObject.SetActive(true);
        if (ringMaterials != null && ringMaterials.Length > 0)
        {
            int nextIndex = maxRings - RingsRemaining;
            Material mat = ringMaterials[nextIndex % ringMaterials.Length];
            Renderer[] rends = heldRingPivot.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < rends.Length; i++)
            {
                if (rends[i] != null && mat != null) rends[i].sharedMaterial = mat;
            }
        }
    }

    void HandleRingScored(TossRing ring, RingTargetPeg peg)
    {
        CurrentScore += peg.pointValue;
        RingsScored++;
        PlayOptionalClip(ringScoreGlassClip);

        if (ui != null)
        {
            ui.UpdateHUD(CurrentScore, RingsRemaining, maxRings);
            Color col = peg.pointValue >= 40
                ? new Color(1f, 0.88f, 0.25f, 1f)
                : (peg.pointValue >= 20 ? new Color(0.55f, 0.86f, 1f, 1f) : new Color(0.68f, 1f, 0.62f, 1f));
            ui.SpawnFloatingScore("+" + peg.pointValue, peg.NeckWorldPosition, boothCamera, col);
        }
    }

    void HandleRingWoodBounce(TossRing ring)
    {
        PlayOptionalClip(ringLandWoodClip);
    }

    void HandleRingSettled(TossRing ring)
    {
        activeFlyingRings = Mathf.Max(0, activeFlyingRings - 1);
        if (IsPlaying && RingsRemaining <= 0 && activeFlyingRings == 0)
        {
            EndRound(false);
        }
    }

    void EndRound(bool endedByEscape)
    {
        if (reloadCoroutine != null)
        {
            StopCoroutine(reloadCoroutine);
            reloadCoroutine = null;
        }

        IsPlaying = false;
        IsResultOpen = true;
        isRingReady = false;
        isCharging = false;

        if (heldRingPivot != null) heldRingPivot.gameObject.SetActive(false);
        if (trajectoryPreview != null) trajectoryPreview.enabled = false;

        EnsureMinigameEventSystemActive();
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        string title;
        Color col;
        if (endedByEscape)
        {
            title = "TEZGÂHTAN ÇIKILDI";
            col = new Color(0.95f, 0.90f, 0.80f, 1f);
        }
        else if (CurrentScore >= 110)
        {
            title = "Büyük Ödül! (Halka Ustası)";
            col = new Color(1f, 0.86f, 0.25f, 1f);
            PlayOptionalClip(winClip);
        }
        else if (CurrentScore >= 60)
        {
            title = "Orta Ödül! (Güzel Atış)";
            col = new Color(0.62f, 0.95f, 0.62f, 1f);
        }
        else
        {
            title = "Tekrar Dene";
            col = new Color(1f, 0.68f, 0.45f, 1f);
        }

        if (!endedByEscape && CurrentScore >= 60)
        {
            CarnivalRewardManager.TryAwardMinigameReward(CarnivalRewardManager.RingTossId);
        }

        if (ui != null)
        {
            ui.ShowResultPanel(title, col, CurrentScore, RingsScored, maxRings);
        }
    }

    public void ExitMinigame()
    {
        if (reloadCoroutine != null)
        {
            StopCoroutine(reloadCoroutine);
            reloadCoroutine = null;
        }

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

    void UpdateStackVisuals()
    {
        if (stackRingVisuals == null) return;
        for (int i = 0; i < stackRingVisuals.Length; i++)
        {
            if (stackRingVisuals[i] != null)
            {
                stackRingVisuals[i].SetActive(i < RingsRemaining);
            }
        }
    }

    void ClearSpawnedRings()
    {
        for (int i = 0; i < spawnedRings.Count; i++)
        {
            if (spawnedRings[i] != null) Destroy(spawnedRings[i]);
        }
        spawnedRings.Clear();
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
