using UnityEngine;
using UnityEngine.SceneManagement;

public class SceneDoor : MonoBehaviour
{
    public static string lastUsedDoorID = "";

    [Header("Sahne ve Kapı Ayarları")]
    public string doorID = "MotherHouseDoor";
    public string targetSceneName = "HouseInteriorScene";
    public string promptText = "[E] Eve Gir";
    public float interactDistance = 3f;

    [Header("Dönüş Konumu")]
    [Tooltip("Bu kapıdan geri çıkıldığında oyuncunun doğacağı boş obje (kapı önü)")]
    public Transform arrivalSpawnPoint;

    [Header("1. Gün Kilit Ayarı")]
    public bool lockOnDay1 = true;
    public string lockedMessage = "Kapı kilitli. İçeriden zayıf bir öksürük sesi geliyor...";

    [Header("Gece Ziyaret Saati Kilidi")]
    public bool enforceNightCurfew = false;
    [Tooltip("22:30 = 22.5")]
    public float curfewStartHour = 22.5f;
    [Tooltip("06:00 = 6.0")]
    public float curfewEndHour = 6.0f;
    public string nightLockedMessage = "Gece oldu, içeride uyuyorlar. Yarın sabah uğra.";

    private Transform playerTransform;
    private bool isPlayerNear = false;
    private bool isShowingPrompt = false;

    // İç mekânda kapı istemi odanın ortasında çıkmasın
    private const float IndoorRange = 1.9f;
    private const float VerticalTolerance = 2.6f;
    private Vector3 doorPoint;   // görünen kapının yeri (pivot bazı sahnelerde kapıdan 2 m içeride)
    private float doorRange;

    void Awake()
    {
        // Sahne açılışında (Start'lardan önce) takılı kalabilecek hareket/diyalog kilitlerini temizle
        bool sleeping = SleepDreamManager.Instance != null && SleepDreamManager.Instance.IsSleeping;
        if (!sleeping && !PauseMenuManager.isPaused)
        {
            NPCDialogue.isDialogueActive = false;
            PlayerToolController.isInventoryOpen = false;
            Time.timeScale = 1f;
        }
    }

    void Start()
    {
        EnsurePlayerReference();
        ResolveDoorPoint();

        if (playerTransform != null)
        {
            GameObject player = playerTransform.gameObject;

            // Eğer oyuncu başka sahneden bu kapıyı kullanarak geri döndüyse kapı önüne ışınla
            if (!string.IsNullOrEmpty(lastUsedDoorID) && lastUsedDoorID == doorID && arrivalSpawnPoint != null)
            {
                CharacterController cc = player.GetComponent<CharacterController>();
                if (cc != null) cc.enabled = false;

                ResetPlayerVelocity(player);

                playerTransform.position = arrivalSpawnPoint.position;
                playerTransform.rotation = Quaternion.Euler(0f, arrivalSpawnPoint.eulerAngles.y, 0f);
                Physics.SyncTransforms();

                ResetPlayerVelocity(player);

                if (cc != null) cc.enabled = true;

                Animator anim = player.GetComponent<Animator>();
                if (anim != null) anim.SetBool("isWalking", false);

                if (PlayerToolController.Instance != null)
                {
                    PlayerToolController.Instance.RebindPlayerAndCamera(playerTransform);
                }

                lastUsedDoorID = "";
            }
        }
    }

    void ResolveDoorPoint()
    {
        bool indoor = gameObject.scene.name != "IslandScene";
        doorPoint = transform.position;
        doorRange = indoor ? Mathf.Min(interactDistance, IndoorRange) : interactDistance;

        if (TryGetVisualCenter(out Vector3 center))
        {
            doorPoint = center;
        }
        else if (indoor)
        {
            // Aynı kapının görünmez ikinci kopyası: görünen kapı varken kapat, iki istem çakışmasın
            foreach (SceneDoor other in FindObjectsByType<SceneDoor>(FindObjectsSortMode.None))
            {
                if (other == this || other.doorID != doorID || other.gameObject.scene != gameObject.scene) continue;
                if (other.TryGetVisualCenter(out _)) { enabled = false; return; }
            }
        }
    }

    bool TryGetVisualCenter(out Vector3 center)
    {
        center = transform.position;
        bool found = false;
        Bounds b = default;
        foreach (MeshRenderer r in GetComponentsInChildren<MeshRenderer>())
        {
            if (!r.enabled || r.bounds.size.sqrMagnitude < 0.01f) continue;
            if (found) b.Encapsulate(r.bounds);
            else { b = r.bounds; found = true; }
        }
        if (found) center = b.center;
        return found;
    }

    bool IsPlayerAtDoor()
    {
        return NPCInteractionProximity.IsWithinWorldRange(doorPoint, playerTransform.position, doorRange, out _, VerticalTolerance)
            && InteractionFocus.Offer(this, doorPoint, playerTransform);
    }

    void OnDisable()
    {
        HidePrompt();
    }

    void OnDestroy()
    {
        HidePrompt();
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

    bool IsInteractionBlocked()
    {
        if (PauseMenuManager.isPaused) return true;
        if (NPCDialogue.isDialogueActive) return true;
        if (PlayerToolController.isInventoryOpen) return true;
        if (SleepDreamManager.Instance != null && SleepDreamManager.Instance.IsSleeping) return true;
        if (FlowerBloomCinematic.isCinematicActive) return true;
        if (SceneFader.IsFading) return true;
        return false;
    }

    void Update()
    {
        if (IsInteractionBlocked())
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

        isPlayerNear = IsPlayerAtDoor();

        if (isPlayerNear)
        {
            ShowPrompt();

            if (Input.GetKeyDown(KeyCode.E))
            {
                int currentDay = GameManager.Instance != null ? GameManager.Instance.currentDay : 1;

                if (lockOnDay1 && currentDay <= 1)
                {
                    if (PlayerToolController.Instance != null)
                        PlayerToolController.Instance.ShowNotification(lockedMessage);
                    else
                        CozyHUDManager.Notify(lockedMessage);
                    return;
                }

                if (enforceNightCurfew && GameManager.Instance != null)
                {
                    float currentHour = Mathf.Repeat(GameManager.Instance.timeOfDay, 1f) * 24f;
                    if (InteriorCurfewController.IsCurfewHour(currentHour, curfewStartHour, curfewEndHour))
                    {
                        if (PlayerToolController.Instance != null)
                            PlayerToolController.Instance.ShowNotification(nightLockedMessage);
                        else
                            CozyHUDManager.Notify(nightLockedMessage);
                        return;
                    }
                }

                HidePrompt();
                ResetPlayerVelocity(playerTransform.gameObject);
                NPCDialogue.isDialogueActive = false;
                PauseMenuManager.isPaused = false;
                PlayerToolController.isInventoryOpen = false;
                Time.timeScale = 1f;
                lastUsedDoorID = doorID;
                SceneFader.FadeAndLoadScene(targetSceneName);
            }
        }
        else
        {
            HidePrompt();
        }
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
                CozyHUDManager.Instance.HideInteractionPrompt(this);
            isShowingPrompt = false;
        }
    }

    void ResetPlayerVelocity(GameObject player)
    {
        if (player == null) return;

        Rigidbody rb = player.GetComponent<Rigidbody>();
        if (rb != null && !rb.isKinematic)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }

        Rigidbody2D rb2d = player.GetComponent<Rigidbody2D>();
        if (rb2d != null && rb2d.bodyType != RigidbodyType2D.Static)
        {
            rb2d.linearVelocity = Vector2.zero;
            rb2d.angularVelocity = 0f;
        }
    }
}
