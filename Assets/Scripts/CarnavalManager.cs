using UnityEngine;

public class CarnivalManager : MonoBehaviour
{
    [Header("Gün ve Etkileşim Ayarları")]
    public int appearOnDay = 4;
    public string promptName = "Karnaval Hazırlıkları";
    public float interactDistance = 4f;
    public int requiredCornCount = 3;
    public string mainMenuSceneName = "MainMenu";

    [Header("Karnaval Başlayınca Açılacak Efektler (İsteğe Bağlı)")]
    [Tooltip("Mısırlar teslim edilince açılacak ışıklar, flamalar veya partiküller")]
    public GameObject celebrationEffects;

    [Header("Mısır Eksikken (Hazırlık Diyaloğu)")]
    [TextArea(2, 4)]
    public string[] needCornLines = new string[]
    {
        "<b>İyileşen Küçük Kız:</b>\n\n— Bak, artık tamamen iyileştim! Meydanda hasat karnavalı kuruyoruz!",
        "<b>Fırıncı:</b>\n\n— Masalar neredeyse hazır ama fırında közlemek için taze mısırlara ihtiyacımız var. Çiftlikten 3 mısır getirebilir misin?"
    };

    [Header("Mısır Teslimatı (Final Diyaloğu)")]
    [TextArea(2, 4)]
    public string[] finaleLines = new string[]
    {
        "<b>Fırıncı:</b>\n\n— İşte geldiler! Altın gibi taze mısırlar!",
        "<b>Anne:</b>\n\n— Kızım koşuyor, fırından ekmek kokusu geliyor... Kasaba yıllar sonra ilk kez yeniden yaşıyor.",
        "<b>İyileşen Küçük Kız:</b>\n\n— <i>(Elinde küçük bir çiçekle sana yaklaşır)</i> Her şey senin sayende! Bizimle karnavalda kalacak mısın?",
        "<b>Ölüm:</b>\n\n— <i>(İlk kez hafifçe gülümser)</i> Bir süreliğine... evet."
    };

    [Header("Karnaval Başladıktan Sonra")]
    [TextArea(2, 4)]
    public string[] afterCarnivalLines = new string[]
    {
        "<b>Kasabalılar:</b>\n\n— Hasat karnavalına hoş geldin! Bu masa senin için kuruldu."
    };

    private Transform playerTransform;
    private bool isPlayerNear = false;
    private bool isShowingPrompt = false;
    private bool showEndingScreen = false;
    private int celebrationOpenedFrame = -1;
    private bool isCurrentlyVisible = true;

    public static void HideAllCelebrationScreens()
    {
        CarnivalManager[] managers = FindObjectsByType<CarnivalManager>(FindObjectsInactive.Include);
        if (managers == null) return;

        for (int i = 0; i < managers.Length; i++)
        {
            if (managers[i] != null)
            {
                managers[i].HideCelebrationScreen();
            }
        }
    }

    public void HideCelebrationScreen()
    {
        showEndingScreen = false;
    }

    void Start()
    {
        EnsurePlayerReference();
        UpdateVisibility(true);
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
        if (EndingManager.isEndingActive) return true;
        return false;
    }

    void Update()
    {
        if (showEndingScreen)
        {
            HidePrompt();

            if (EndingManager.isEndingActive)
            {
                showEndingScreen = false;
                return;
            }

            if (Time.frameCount <= celebrationOpenedFrame) return;

            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space))
            {
                showEndingScreen = false;
                NPCDialogue.isDialogueActive = false;
            }
            else if (Input.GetKeyDown(KeyCode.F))
            {
                showEndingScreen = false;
                NPCDialogue.isDialogueActive = false;
                EndingManager.TriggerEnding();
            }
            return;
        }

        if (!NPCDialogue.isDialogueActive)
        {
            UpdateVisibility(false);
        }

        if (!isCurrentlyVisible || IsInteractionBlocked())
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

        isPlayerNear = Vector3.Distance(transform.position, playerTransform.position) <= interactDistance;

        if (isPlayerNear)
        {
            if (CozyHUDManager.Instance != null)
            {
                CozyHUDManager.Instance.ShowInteractionPrompt(this, $"[E] {promptName}");
                isShowingPrompt = true;
            }

            if (Input.GetKeyDown(KeyCode.E))
            {
                HidePrompt();
                StartInteraction();
            }
        }
        else
        {
            HidePrompt();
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

    bool ShouldBeVisible()
    {
        if (GameManager.Instance == null) return true;
        return GameManager.Instance.currentDay >= appearOnDay;
    }

    void UpdateVisibility(bool force)
    {
        bool targetVisible = ShouldBeVisible();
        if (!force && isCurrentlyVisible == targetVisible) return;

        isCurrentlyVisible = targetVisible;

        foreach (Transform child in transform)
        {
            child.gameObject.SetActive(targetVisible);
        }

        UpdateCelebrationEffects();
    }

    void UpdateCelebrationEffects()
    {
        if (celebrationEffects != null)
        {
            bool started = GameManager.Instance != null && GameManager.Instance.hasStartedCarnival;
            celebrationEffects.SetActive(isCurrentlyVisible && started);
        }
    }

    void StartInteraction()
    {
        string[] chosenLines;
        bool startingCarnivalNow = false;

        if (GameManager.Instance != null && GameManager.Instance.hasStartedCarnival)
        {
            chosenLines = afterCarnivalLines;
        }
        else if (GameManager.Instance != null && GameManager.Instance.GetCropCount(CropType.Corn) >= requiredCornCount)
        {
            chosenLines = finaleLines;
            startingCarnivalNow = true;
        }
        else
        {
            chosenLines = needCornLines;
        }

        CozyDialogueUI.Show(chosenLines, onComplete: () =>
        {
            if (startingCarnivalNow && GameManager.Instance != null)
            {
                if (GameManager.Instance.UseCrop(CropType.Corn, requiredCornCount))
                {
                    GameManager.Instance.hasStartedCarnival = true;
                    UpdateCelebrationEffects();
                    celebrationOpenedFrame = Time.frameCount;
                    showEndingScreen = true;
                    NPCDialogue.isDialogueActive = true;
                }
            }
        });
    }

    void OnGUI()
    {
        if (!showEndingScreen || EndingManager.isEndingActive) return;

        GUI.backgroundColor = new Color(0.05f, 0.05f, 0.08f, 0.92f);
        GUI.Box(new Rect(0, 0, Screen.width, Screen.height), "");

        GUIStyle titleStyle = new GUIStyle(GUI.skin.label);
        titleStyle.font = CozyMenuTheme.Font;
        titleStyle.fontSize = 36;
        titleStyle.fontStyle = CozyMenuTheme.Style(FontStyle.Bold);
        titleStyle.alignment = TextAnchor.MiddleCenter;
        titleStyle.normal.textColor = new Color(1f, 0.88f, 0.45f);

        GUIStyle bodyStyle = new GUIStyle(GUI.skin.label);
        bodyStyle.font = CozyMenuTheme.Font;
        bodyStyle.fontSize = 20;
        bodyStyle.wordWrap = true;
        bodyStyle.richText = true;
        bodyStyle.alignment = TextAnchor.MiddleCenter;
        bodyStyle.normal.textColor = Color.white;

        GUI.Label(new Rect(0, Screen.height * 0.28f, Screen.width, 60), "THE LAST HARVEST", titleStyle);
        GUI.Label(new Rect(Screen.width * 0.15f, Screen.height * 0.40f, Screen.width * 0.70f, 120),
            "Kıtlık bitti. Kasaba yeniden nefes alıyor.\nÖlüm, ilk kez bir şeyleri almak yerine yaşatmanın tadını çıkardı.\n\n<size=15><color=#CCCCCC>[Boşluk / Enter]: Kasabada Gezmeye Devam Et   |   [F]: Finali ve Jeneriği İzle</color></size>",
            bodyStyle);
    }
}
