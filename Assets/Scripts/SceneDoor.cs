using UnityEngine;
using UnityEngine.SceneManagement;

public class SceneDoor : MonoBehaviour
{
    public static string lastUsedDoorID = "";

    [Header("Sahne ve Kapý Ayarlarý")]
    public string doorID = "MotherHouseDoor";
    public string targetSceneName = "HouseInteriorScene";
    public string promptText = "[E] Eve Gir";
    public float interactDistance = 3f;

    [Header("Dönüþ Konumu")]
    [Tooltip("Bu kapýdan geri çýkýldýðýnda oyuncunun doðacaðý boþ obje (kapý önü)")]
    public Transform arrivalSpawnPoint;

    [Header("1. Gün Kilit Ayarý")]
    public bool lockOnDay1 = true;
    public string lockedMessage = "Kapý kilitli. Ýçeriden zayýf bir öksürük sesi geliyor...";

    private Transform playerTransform;
    private bool isPlayerNear = false;
    private string infoMessage = "";
    private float infoTimer = 0f;

    void Start()
    {
        GameObject player = GameObject.FindWithTag("Player");
        if (player == null) player = GameObject.Find("Mobile_FreeSample_male_1");

        if (player != null)
        {
            playerTransform = player.transform;

            // Eðer oyuncu baþka sahneden bu kapýyý kullanarak geri döndüyse kapý önüne ýþýnla
            if (!string.IsNullOrEmpty(lastUsedDoorID) && lastUsedDoorID == doorID && arrivalSpawnPoint != null)
            {
                CharacterController cc = player.GetComponent<CharacterController>();
                if (cc != null) cc.enabled = false;

                playerTransform.position = arrivalSpawnPoint.position;
                playerTransform.rotation = arrivalSpawnPoint.rotation;

                if (cc != null) cc.enabled = true;
                lastUsedDoorID = "";
            }
        }
    }

    void Update()
    {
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

            lastUsedDoorID = doorID;
            SceneManager.LoadScene(targetSceneName);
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
        else if (isPlayerNear && !NPCDialogue.isDialogueActive)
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