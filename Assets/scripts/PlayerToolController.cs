using UnityEngine;
using UnityEngine.SceneManagement;

public class PlayerToolController : MonoBehaviour
{
    public static PlayerToolController Instance;

    // FarmScene referans kamera değerleri (tüm sahneler için tek standart)
    private const float DefaultCameraDistance = 3f;
    private const float DefaultMouseSensitivity = 3.5f;
    private const float DefaultCameraSmoothness = 5f;
    private const float DefaultTargetHeightOffset = 1.2f;
    private const float DefaultFieldOfView = 40f;
    private const float DefaultYaw = 0f;
    private const float DefaultPitch = 35f;

    private static bool hasReferenceProfile = false;
    private static float sharedCameraDistance = DefaultCameraDistance;
    private static float sharedMouseSensitivity = DefaultMouseSensitivity;
    private static float sharedCameraSmoothness = DefaultCameraSmoothness;
    private static float sharedTargetHeightOffset = DefaultTargetHeightOffset;
    private static float sharedFieldOfView = DefaultFieldOfView;
    private static float sharedYaw = DefaultYaw;
    private static float sharedPitch = DefaultPitch;
    private static bool hasSavedOrbitAngle = false;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetSharedCameraState()
    {
        hasReferenceProfile = false;
        sharedCameraDistance = DefaultCameraDistance;
        sharedMouseSensitivity = DefaultMouseSensitivity;
        sharedCameraSmoothness = DefaultCameraSmoothness;
        sharedTargetHeightOffset = DefaultTargetHeightOffset;
        sharedFieldOfView = DefaultFieldOfView;
        sharedYaw = DefaultYaw;
        sharedPitch = DefaultPitch;
        hasSavedOrbitAngle = false;
    }

    public static void SetSharedMouseSensitivity(float sensitivity)
    {
        float clamped = Mathf.Clamp(sensitivity, PauseMenuManager.MinMouseSensitivity, PauseMenuManager.MaxMouseSensitivity);
        sharedMouseSensitivity = clamped;
        if (Instance != null)
        {
            Instance.mouseSensitivity = clamped;
        }
    }

    public enum Tool { Hoe = 1, Seeds = 2, WateringCan = 3, Scythe = 4 }
    public Tool currentTool = Tool.Hoe;

    public int harvestedCrops = 0;

    [Header("Mouse Orbit Kamera Ayarları")]
    public Transform playerTransform;
    public float cameraDistance = 3f;
    public float mouseSensitivity = 3.5f;
    public float cameraSmoothness = 5f;
    public float targetHeightOffset = 1.2f;
    [Tooltip("Açıkken sahneye her girişte sabit FarmScene başlangıç açısı kullanılır; kapalıyken oyuncunun döndürdüğü açı korunur.")]
    public bool useFixedAngleOnSceneEnter = false;

    private float yaw = DefaultYaw;
    private float pitch = DefaultPitch;
    private Camera mainCam;
    private bool needsFirstFrameSnap = true;

    private string notificationText = "";
    private float notificationTimer = 0f;

    void Awake()
    {
        Instance = this;
    }

    void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    void Start()
    {
        mainCam = Camera.main;
        if (playerTransform == null)
        {
            GameObject player = GameObject.FindWithTag("Player");
            if (player == null) player = GameObject.Find("Mobile_FreeSample_male_1");
            if (player != null) playerTransform = player.transform;
        }

        if (mainCam != null && mainCam.transform.parent != null)
        {
            mainCam.transform.SetParent(null);
        }

        // FarmScene açıldığında o sahnedeki kamera ayarlarını tek referans olarak kilitle
        if (!hasReferenceProfile && SceneManager.GetActiveScene().name == "FarmScene")
        {
            sharedCameraDistance = cameraDistance;
            sharedMouseSensitivity = mouseSensitivity;
            sharedCameraSmoothness = cameraSmoothness;
            sharedTargetHeightOffset = targetHeightOffset;
            if (mainCam != null)
            {
                sharedFieldOfView = mainCam.fieldOfView;
            }
            hasReferenceProfile = true;
        }

        // Diğer sahnelerdeki farklı Inspector değerlerini standart FarmScene değerleriyle ez
        cameraDistance = sharedCameraDistance;
        mouseSensitivity = sharedMouseSensitivity;
        cameraSmoothness = sharedCameraSmoothness;
        targetHeightOffset = sharedTargetHeightOffset;

        // PlayerPrefs'te kaydedilmiş kamera hassasiyeti varsa onu uygula
        if (PlayerPrefs.HasKey(PauseMenuManager.PrefMouseSensitivity))
        {
            float savedSensitivity = Mathf.Clamp(
                PlayerPrefs.GetFloat(PauseMenuManager.PrefMouseSensitivity, mouseSensitivity),
                PauseMenuManager.MinMouseSensitivity,
                PauseMenuManager.MaxMouseSensitivity
            );
            mouseSensitivity = savedSensitivity;
            sharedMouseSensitivity = savedSensitivity;
        }

        if (mainCam != null)
        {
            mainCam.orthographic = false;
            mainCam.fieldOfView = sharedFieldOfView;
        }

        if (useFixedAngleOnSceneEnter || !hasSavedOrbitAngle)
        {
            yaw = DefaultYaw;
            pitch = DefaultPitch;
            sharedYaw = yaw;
            sharedPitch = pitch;
            hasSavedOrbitAngle = true;
        }
        else
        {
            yaw = sharedYaw;
            pitch = sharedPitch;
        }

        // Sahne açılışında Lerp kayması olmaması için kamerayı anında hedefe oturt
        SnapCameraToTarget();
        needsFirstFrameSnap = true;

        if (GameManager.Instance != null)
        {
            harvestedCrops = GameManager.Instance.harvestedCrops;
        }
    }

    void Update()
    {
        if (PauseMenuManager.isPaused) return;
        if (notificationTimer > 0) notificationTimer -= Time.deltaTime;
        if (NPCDialogue.isDialogueActive) return;

        if (Input.GetMouseButton(1))
        {
            yaw += Input.GetAxis("Mouse X") * mouseSensitivity;
            pitch -= Input.GetAxis("Mouse Y") * mouseSensitivity;
            pitch = Mathf.Clamp(pitch, 15f, 65f);

            sharedYaw = yaw;
            sharedPitch = pitch;
            hasSavedOrbitAngle = true;
        }

        if (Input.GetKeyDown(KeyCode.Alpha1)) currentTool = Tool.Hoe;
        if (Input.GetKeyDown(KeyCode.Alpha2)) currentTool = Tool.Seeds;
        if (Input.GetKeyDown(KeyCode.Alpha3)) currentTool = Tool.WateringCan;
        if (Input.GetKeyDown(KeyCode.Alpha4)) currentTool = Tool.Scythe;

        float scroll = Input.GetAxis("Mouse ScrollWheel");
        if (scroll != 0f)
        {
            int toolIndex = (int)currentTool + (scroll > 0 ? -1 : 1);
            if (toolIndex < 1) toolIndex = 4;
            if (toolIndex > 4) toolIndex = 1;
            currentTool = (Tool)toolIndex;
        }
    }

    void LateUpdate()
    {
        if (PauseMenuManager.isPaused) return;
        if (playerTransform == null || mainCam == null) return;

        Vector3 lookTarget = GetCameraLookTarget();
        Vector3 targetPos = GetDesiredCameraPosition();

        if (needsFirstFrameSnap)
        {
            mainCam.transform.position = targetPos;
            needsFirstFrameSnap = false;
        }
        else
        {
            mainCam.transform.position = Vector3.Lerp(mainCam.transform.position, targetPos, Time.deltaTime * cameraSmoothness);
        }

        mainCam.transform.LookAt(lookTarget);
    }

    Vector3 GetCameraLookTarget()
    {
        return playerTransform.position + Vector3.up * targetHeightOffset;
    }

    Vector3 GetDesiredCameraPosition()
    {
        Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
        return GetCameraLookTarget() - (rotation * Vector3.forward * cameraDistance);
    }

    public void SnapCameraToTarget()
    {
        if (playerTransform == null || mainCam == null) return;

        mainCam.transform.position = GetDesiredCameraPosition();
        mainCam.transform.LookAt(GetCameraLookTarget());
    }

    public void AddHarvestedCrop()
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.AddCrop(1);
            harvestedCrops = GameManager.Instance.harvestedCrops;
        }
        else
        {
            harvestedCrops++;
        }
        ShowNotification("+1 Ekin Hasat Edildi!");
    }

    public void ShowNotification(string message)
    {
        notificationText = message;
        notificationTimer = 2.5f;
    }

    void OnGUI()
    {
        if (NPCDialogue.isDialogueActive) return;

        int displayCrops = GameManager.Instance != null ? GameManager.Instance.harvestedCrops : harvestedCrops;
        int displayDay = GameManager.Instance != null ? GameManager.Instance.currentDay : 1;
        string displayTime = GameManager.Instance != null ? GameManager.Instance.GetTimeString() : "06:00";

        GUIStyle boxStyle = new GUIStyle(GUI.skin.box);
        boxStyle.fontSize = 15;
        boxStyle.richText = true;
        boxStyle.normal.textColor = Color.white;

        // Sol Üst Bilgi Paneli (Enerji satırı kaldırıldı, kutu daraltıldı)
        GUI.backgroundColor = new Color(0.1f, 0.1f, 0.15f, 0.9f);
        GUI.Box(new Rect(15, 15, 310, 115), "", boxStyle);
        GUI.Label(new Rect(25, 22, 290, 25), $"<b>Gün:</b> {displayDay}   |   <b>Saat:</b> {displayTime}", boxStyle);
        GUI.Label(new Rect(25, 47, 290, 25), $"<b>Toplanan Ekin:</b> <color=#90EE90>{displayCrops}</color>", boxStyle);
        GUI.Label(new Rect(25, 72, 290, 25), "<size=13><color=#CCCCCC><i>[U]: Uyu (Yeni Gün) | [Sağ Tık]: Kamera</i></color></size>", boxStyle);
        GUI.Label(new Rect(25, 93, 290, 25), "<size=13><color=#CCCCCC><i>[Sol Tık]: Seçili Aleti Kullan</i></color></size>", boxStyle);

        if (notificationTimer > 0)
        {
            GUIStyle notifStyle = new GUIStyle(GUI.skin.box);
            notifStyle.fontSize = 17;
            notifStyle.fontStyle = FontStyle.Bold;
            notifStyle.alignment = TextAnchor.MiddleCenter;
            notifStyle.normal.textColor = new Color(1f, 0.9f, 0.4f);

            GUI.backgroundColor = new Color(0f, 0f, 0f, 0.85f);
            GUI.Box(new Rect((Screen.width - 360) / 2f, 80, 360, 40), notificationText, notifStyle);
        }

        string[] toolNames = { "1: Çapa", "2: Tohum", "3: Sulama Kabı", "4: Orak (Hasat)" };
        float totalWidth = 520;
        float startX = (Screen.width - totalWidth) / 2f;
        float startY = Screen.height - 70;

        for (int i = 0; i < 4; i++)
        {
            bool isSelected = ((int)currentTool == i + 1);
            GUI.backgroundColor = isSelected ? new Color(1f, 0.85f, 0.2f, 1f) : new Color(0.2f, 0.2f, 0.2f, 0.85f);
            GUI.Box(new Rect(startX + (i * 130), startY, 120, 50), $"<b>{toolNames[i]}</b>", boxStyle);
        }
        GUI.backgroundColor = Color.white;
    }
}