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

    private Transform playerTransform;
    private bool isPlayerNear = false;
    private string infoMessage = "";
    private float infoTimer = 0f;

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
        GameObject player = GameObject.FindWithTag("Player");
        if (player == null) player = GameObject.Find("Mobile_FreeSample_male_1");

        if (player != null)
        {
            playerTransform = player.transform;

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

    void Update()
    {
        if (PauseMenuManager.isPaused) return;
        if (SleepDreamManager.Instance != null && SleepDreamManager.Instance.IsSleeping) return;

        if (infoTimer > 0f)
        {
            infoTimer -= Time.deltaTime;
            if (infoTimer <= 0f) infoMessage = "";
        }

        if (playerTransform == null || NPCDialogue.isDialogueActive) return;

        isPlayerNear = Vector3.Distance(transform.position, playerTransform.position) <= interactDistance;

        if (isPlayerNear && Input.GetKeyDown(KeyCode.E))
        {
            int currentDay = GameManager.Instance != null ? GameManager.Instance.currentDay : 1;

            if (lockOnDay1 && currentDay <= 1)
            {
                infoMessage = lockedMessage;
                infoTimer = 2.5f;
                return;
            }

            ResetPlayerVelocity(playerTransform.gameObject);
            NPCDialogue.isDialogueActive = false;
            PauseMenuManager.isPaused = false;
            PlayerToolController.isInventoryOpen = false;
            Time.timeScale = 1f;
            lastUsedDoorID = doorID;
            SceneManager.LoadScene(targetSceneName);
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

    void OnGUI()
    {
        if (!string.IsNullOrEmpty(infoMessage))
        {
            GUIStyle msgStyle = new GUIStyle(GUI.skin.box);
            msgStyle.fontSize = 16;
            msgStyle.wordWrap = true;
            msgStyle.alignment = TextAnchor.MiddleCenter;
            msgStyle.normal.textColor = Color.white;

            GUI.backgroundColor = new Color(0.08f, 0.08f, 0.12f, 0.92f);
            GUI.Box(new Rect((Screen.width - 440) / 2f, Screen.height - 150, 440, 45), infoMessage, msgStyle);
        }
        else if (isPlayerNear && !NPCDialogue.isDialogueActive && !PauseMenuManager.isPaused)
        {
            GUIStyle promptStyle = new GUIStyle(GUI.skin.box);
            promptStyle.fontSize = 15;
            promptStyle.alignment = TextAnchor.MiddleCenter;
            promptStyle.normal.textColor = Color.white;

            GUI.backgroundColor = new Color(0f, 0f, 0f, 0.85f);
            GUI.Box(new Rect((Screen.width - 240) / 2f, Screen.height - 130, 240, 35), $"<b>{promptText}</b>", promptStyle);
        }
    }
}