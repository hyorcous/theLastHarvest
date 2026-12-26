using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

public class DuckBoothInteractable : MonoBehaviour
{
    [Header("Mini-Oyun Sahnesi ve Etkileşim")]
    public string minigameSceneName = "DuckShootingScene";
    public string promptText = "[E] Ördek Vurma Oyna";
    public float interactionRange = 3.5f;
    public float verticalTolerance = 3.0f;
    [Tooltip("Gişenin ön cephesindeki etkileşim merkezinin yerel ofseti.")]
    public Vector3 interactionOffset = new Vector3(0f, 1.0f, 0.7f);

    private Transform playerTransform;
    private bool isPlayerNear;
    private bool isMinigameOpen;
    private bool isTransitioning;
    private bool isShowingPrompt;

    private Scene originScene;

    private CharacterMovement cachedMovement;
    private bool previousMovementEnabled;
    private PlayerToolController cachedToolController;
    private bool previousToolControllerEnabled;
    private CursorLockMode previousCursorLockState;
    private bool previousCursorVisible;

    private readonly List<Behaviour> disabledBehaviours = new List<Behaviour>();
    private readonly List<Canvas> disabledCanvases = new List<Canvas>();
    private GameObject hiddenCozyHUDObject;

    void Start()
    {
        EnsurePlayerReference();
    }

    void EnsurePlayerReference()
    {
        if (playerTransform == null || !playerTransform.gameObject.activeInHierarchy)
        {
            GameObject player = GameObject.FindWithTag("Player");
            if (player == null) player = GameObject.Find("Mobile_FreeSample_male_1");
            if (player != null) playerTransform = player.transform;
        }
    }

    Vector3 GetInteractionAnchor()
    {
        return transform.TransformPoint(interactionOffset);
    }

    bool IsPlayerInRange()
    {
        if (playerTransform == null) return false;

        Vector3 playerPos = playerTransform.position;
        if (Mathf.Abs(playerPos.y - transform.position.y) > verticalTolerance)
        {
            return false;
        }

        Vector2 pXZ = new Vector2(playerPos.x, playerPos.z);
        Vector3 centerWorld = transform.position;
        Vector3 frontWorld = GetInteractionAnchor();

        float distCenter = Vector2.Distance(pXZ, new Vector2(centerWorld.x, centerWorld.z));
        float distFront = Vector2.Distance(pXZ, new Vector2(frontWorld.x, frontWorld.z));

        return Mathf.Min(distCenter, distFront) <= interactionRange;
    }

    bool IsInteractionBlocked()
    {
        if (PauseMenuManager.isPaused) return true;
        if (NPCDialogue.isDialogueActive) return true;
        if (PlayerToolController.isInventoryOpen) return true;
        if (SleepDreamManager.Instance != null && SleepDreamManager.Instance.IsSleeping) return true;
        if (FlowerBloomCinematic.isCinematicActive) return true;
        if (EndingManager.isEndingActive) return true;
        if (SceneFader.IsFading) return true;
        return false;
    }

    void Update()
    {
        if (isMinigameOpen || isTransitioning || IsInteractionBlocked())
        {
            isPlayerNear = false;
            HidePrompt();
            return;
        }

        EnsurePlayerReference();
        if (playerTransform == null)
        {
            isPlayerNear = false;
            HidePrompt();
            return;
        }

        Vector3 anchor = GetInteractionAnchor();
        isPlayerNear = IsPlayerInRange() && InteractionFocus.Offer(this, anchor, playerTransform);

        if (isPlayerNear)
        {
            ShowPrompt();

            if (Input.GetKeyDown(KeyCode.E))
            {
                StartCoroutine(OpenMinigameSceneRoutine());
            }
        }
        else
        {
            HidePrompt();
        }
    }

    IEnumerator OpenMinigameSceneRoutine()
    {
        isTransitioning = true;
        isMinigameOpen = true;
        HidePrompt();

        originScene = gameObject.scene;

        // Lock player movement and orbit camera controller
        cachedMovement = null;
        previousMovementEnabled = false;
        if (playerTransform != null)
        {
            cachedMovement = playerTransform.GetComponent<CharacterMovement>();
            if (cachedMovement == null) cachedMovement = playerTransform.GetComponentInParent<CharacterMovement>();
            if (cachedMovement != null)
            {
                previousMovementEnabled = cachedMovement.enabled;
                cachedMovement.enabled = false;
            }
        }

        cachedToolController = PlayerToolController.Instance;
        if (cachedToolController == null && playerTransform != null)
        {
            cachedToolController = playerTransform.GetComponent<PlayerToolController>();
        }
        if (cachedToolController != null)
        {
            previousToolControllerEnabled = cachedToolController.enabled;
            cachedToolController.enabled = false;
        }

        previousCursorLockState = Cursor.lockState;
        previousCursorVisible = Cursor.visible;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        // Load minigame scene additively if not already loaded
        Scene minigameScene = SceneManager.GetSceneByName(minigameSceneName);
        if (!minigameScene.isLoaded)
        {
            AsyncOperation loadOp = SceneManager.LoadSceneAsync(minigameSceneName, LoadSceneMode.Additive);
            if (loadOp == null)
            {
                Debug.LogError("[DuckBoothInteractable] Sahne yüklenemedi: " + minigameSceneName + " (Build Settings'e eklendiğinden emin olun.)");
                RestoreOriginStateImmediate();
                yield break;
            }

            while (!loadOp.isDone)
            {
                yield return null;
            }

            minigameScene = SceneManager.GetSceneByName(minigameSceneName);
        }

        if (minigameScene.IsValid() && minigameScene.isLoaded)
        {
            SceneManager.SetActiveScene(minigameScene);
            DisableExternalConflicts(minigameScene);

            DuckShootingManager.OnRequestExitMinigame -= HandleExitRequested;
            DuckShootingManager.OnRequestExitMinigame += HandleExitRequested;

            DuckShootingManager mgr = FindManagerInScene(minigameScene);
            if (mgr != null && !mgr.IsPlaying)
            {
                mgr.StartMinigame();
            }
        }
        else
        {
            RestoreOriginStateImmediate();
        }

        isTransitioning = false;
    }

    void DisableExternalConflicts(Scene minigameScene)
    {
        disabledBehaviours.Clear();
        disabledCanvases.Clear();
        hiddenCozyHUDObject = null;

        if (CozyHUDManager.Instance != null && CozyHUDManager.Instance.gameObject.activeSelf)
        {
            hiddenCozyHUDObject = CozyHUDManager.Instance.gameObject;
            hiddenCozyHUDObject.SetActive(false);
        }

        Camera[] cameras = FindObjectsByType<Camera>(FindObjectsInactive.Exclude);
        for (int i = 0; i < cameras.Length; i++)
        {
            Camera cam = cameras[i];
            if (cam == null || !cam.enabled || cam.gameObject.scene == minigameScene) continue;
            cam.enabled = false;
            disabledBehaviours.Add(cam);
        }

        AudioListener[] listeners = FindObjectsByType<AudioListener>(FindObjectsInactive.Exclude);
        for (int i = 0; i < listeners.Length; i++)
        {
            AudioListener al = listeners[i];
            if (al == null || !al.enabled || al.gameObject.scene == minigameScene) continue;
            al.enabled = false;
            disabledBehaviours.Add(al);
        }

        Light[] lights = FindObjectsByType<Light>(FindObjectsInactive.Exclude);
        for (int i = 0; i < lights.Length; i++)
        {
            Light l = lights[i];
            if (l == null || !l.enabled || l.type != LightType.Directional || l.gameObject.scene == minigameScene) continue;
            l.enabled = false;
            disabledBehaviours.Add(l);
        }

        // Disable external EventSystems (outside minigameScene)
        EventSystem[] eventSystems = FindObjectsByType<EventSystem>(FindObjectsInactive.Include);
        EventSystem minigameES = null;
        for (int i = 0; i < eventSystems.Length; i++)
        {
            EventSystem es = eventSystems[i];
            if (es == null) continue;
            if (es.gameObject.scene == minigameScene)
            {
                minigameES = es;
                continue;
            }
            if (es.enabled)
            {
                es.enabled = false;
                disabledBehaviours.Add(es);
            }
        }

        // Explicitly re-activate minigame EventSystem (CozyHUDManager.EnsureSceneEventSystem deactivates it on sceneLoaded!)
        if (minigameES != null)
        {
            minigameES.gameObject.SetActive(true);
            minigameES.enabled = true;
            BaseInputModule inputModule = minigameES.GetComponent<BaseInputModule>();
            if (inputModule != null) inputModule.enabled = true;
            EventSystem.current = minigameES;
        }

        GameObject pauseHost = PauseMenuManager.Instance != null ? PauseMenuManager.Instance.gameObject : null;
        Canvas[] canvases = FindObjectsByType<Canvas>(FindObjectsInactive.Exclude);
        for (int i = 0; i < canvases.Length; i++)
        {
            Canvas c = canvases[i];
            if (c == null || !c.enabled || c.gameObject.scene == minigameScene) continue;
            if (pauseHost != null && c.transform.IsChildOf(pauseHost.transform)) continue;
            c.enabled = false;
            disabledCanvases.Add(c);
        }
    }

    DuckShootingManager FindManagerInScene(Scene scene)
    {
        GameObject[] roots = scene.GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++)
        {
            DuckShootingManager mgr = roots[i].GetComponentInChildren<DuckShootingManager>(true);
            if (mgr != null) return mgr;
        }
        return null;
    }

    void HandleExitRequested()
    {
        DuckShootingManager.OnRequestExitMinigame -= HandleExitRequested;
        if (!isMinigameOpen) return;

        if (isActiveAndEnabled)
        {
            StartCoroutine(CloseMinigameSceneRoutine());
        }
        else
        {
            RestoreOriginStateImmediate();
        }
    }

    IEnumerator CloseMinigameSceneRoutine()
    {
        isTransitioning = true;

        Scene minigameScene = SceneManager.GetSceneByName(minigameSceneName);
        if (minigameScene.IsValid() && minigameScene.isLoaded)
        {
            AsyncOperation unloadOp = SceneManager.UnloadSceneAsync(minigameScene);
            if (unloadOp != null)
            {
                while (!unloadOp.isDone)
                {
                    yield return null;
                }
            }
        }

        RestoreOriginStateImmediate();

        if (PauseMenuManager.Instance != null && PauseMenuManager.isPaused)
        {
            PauseMenuManager.Instance.ResumeGame();
        }
    }

    void RestoreOriginStateImmediate()
    {
        DuckShootingManager.OnRequestExitMinigame -= HandleExitRequested;

        if (originScene.IsValid() && originScene.isLoaded)
        {
            SceneManager.SetActiveScene(originScene);
        }

        for (int i = 0; i < disabledBehaviours.Count; i++)
        {
            Behaviour b = disabledBehaviours[i];
            if (b == null) continue;
            if (b is EventSystem es)
            {
                if (!es.gameObject.activeSelf) es.gameObject.SetActive(true);
                es.enabled = true;
                BaseInputModule mod = es.GetComponent<BaseInputModule>();
                if (mod != null) mod.enabled = true;
                EventSystem.current = es;
            }
            else
            {
                b.enabled = true;
            }
        }
        disabledBehaviours.Clear();

        for (int i = 0; i < disabledCanvases.Count; i++)
        {
            if (disabledCanvases[i] != null) disabledCanvases[i].enabled = true;
        }
        disabledCanvases.Clear();

        if (hiddenCozyHUDObject != null)
        {
            hiddenCozyHUDObject.SetActive(true);
            hiddenCozyHUDObject = null;
        }

        if (cachedMovement != null) cachedMovement.enabled = previousMovementEnabled;
        if (cachedToolController != null) cachedToolController.enabled = previousToolControllerEnabled;

        Cursor.lockState = previousCursorLockState;
        Cursor.visible = previousCursorVisible;

        isMinigameOpen = false;
        isTransitioning = false;
    }

    void ShowPrompt()
    {
        if (CozyHUDManager.Instance != null)
        {
            CozyHUDManager.Instance.ShowInteractionPrompt(this, promptText);
            isShowingPrompt = true;
        }
    }

    void HidePrompt()
    {
        if (isShowingPrompt)
        {
            if (CozyHUDManager.Instance != null)
            {
                CozyHUDManager.Instance.HideInteractionPrompt(this);
            }
            isShowingPrompt = false;
        }
    }

    void OnDisable()
    {
        HidePrompt();
        DuckShootingManager.OnRequestExitMinigame -= HandleExitRequested;
        if (isMinigameOpen)
        {
            RestoreOriginStateImmediate();
        }
    }

    void OnDestroy()
    {
        DuckShootingManager.OnRequestExitMinigame -= HandleExitRequested;
    }
}
