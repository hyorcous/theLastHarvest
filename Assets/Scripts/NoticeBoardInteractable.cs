using TMPro;
using UnityEngine;

// Town_NoticeBoard üzerine bağlanır:
// 1) Oyuncu yaklaşınca [E] İlan Panosunu Oku istemini gösterir ve NoticeBoardUI panelini açar.
// 2) Panodaki fiziksel kâğıt ve karnaval afişi üzerindeki World-Space TextMeshPro yazılarını
//    GameManager.currentDay (ve editörde DayProgressionPropGroup.editorPreviewDay) ile anlık senkron tutar.
[ExecuteAlways]
public class NoticeBoardInteractable : MonoBehaviour
{
    [Header("Etkileşim Ayarları")]
    public string promptLabel = "İlan Panosunu Oku";
    [Range(1.5f, 4.5f)] public float interactDistance = 3.1f;

    [Header("Fiziksel Pano Yazı Referansları")]
    public TextMeshPro note1TitleTmp;
    public TextMeshPro note1BodyTmp;
    public TextMeshPro note2TitleTmp;
    public TextMeshPro note2BodyTmp;
    public TextMeshPro posterHeaderTmp;
    public TextMeshPro posterBodyTmp;
    public TextMeshPro posterSubTmp;

    private Transform playerTransform;
    private bool isShowingPrompt;
    private int lastAppliedDay = -1;
    private DayProgressionPropGroup propGroup;

    void OnEnable()
    {
        propGroup = GetComponent<DayProgressionPropGroup>();
        AutoBindTextReferencesIfMissing();
        WorldProgressionManager.OnDayAtmosphereApplied -= HandleDayChanged;
        WorldProgressionManager.OnDayAtmosphereApplied += HandleDayChanged;
        lastAppliedDay = -1;
        SyncPhysicalBoardTexts();
    }

    void OnDisable()
    {
        WorldProgressionManager.OnDayAtmosphereApplied -= HandleDayChanged;
        HidePrompt();
    }

    void OnDestroy()
    {
        WorldProgressionManager.OnDayAtmosphereApplied -= HandleDayChanged;
        HidePrompt();
    }

    void HandleDayChanged(int day)
    {
        lastAppliedDay = -1;
        SyncPhysicalBoardTexts();
    }

    void AutoBindTextReferencesIfMissing()
    {
        if (note1TitleTmp == null) note1TitleTmp = FindTmp("Note1_Title_TMP");
        if (note1BodyTmp == null) note1BodyTmp = FindTmp("Note1_Body_TMP");
        if (note2TitleTmp == null) note2TitleTmp = FindTmp("Note2_Title_TMP");
        if (note2BodyTmp == null) note2BodyTmp = FindTmp("Note2_Body_TMP");
        if (posterHeaderTmp == null) posterHeaderTmp = FindTmp("Poster_Header_TMP");
        if (posterBodyTmp == null) posterBodyTmp = FindTmp("Poster_Body_TMP");
        if (posterSubTmp == null) posterSubTmp = FindTmp("Poster_Sub_TMP");
    }

    TextMeshPro FindTmp(string childName)
    {
        TextMeshPro[] all = GetComponentsInChildren<TextMeshPro>(true);
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i] != null && all[i].name == childName)
                return all[i];
        }
        return null;
    }

    int ResolveCurrentDay()
    {
        if (Application.isPlaying && GameManager.Instance != null)
            return Mathf.Clamp(GameManager.Instance.currentDay, 1, 4);
        if (propGroup != null)
            return Mathf.Clamp(propGroup.editorPreviewDay, 1, 4);
        return 1;
    }

    public void SyncPhysicalBoardTexts()
    {
        int day = ResolveCurrentDay();
        if (day == lastAppliedDay) return;
        lastAppliedDay = day;

        if (propGroup != null)
        {
            propGroup.ApplyNow();
        }

        if (day == 1)
        {
            if (note1TitleTmp != null) note1TitleTmp.text = "DUYURU";
            if (note1BodyTmp != null) note1BodyTmp.text = "——————\nKuraklık\nuyarısı.\nKuyuyu\nidareli\nkullanalım.";
            if (note2TitleTmp != null) note2TitleTmp.text = "SU TASARRUFU";
            if (note2BodyTmp != null) note2BodyTmp.text = "——————\nKarnaval\nertelendi.\nSessiz\nolalım.";
        }
        else if (day == 2)
        {
            if (note1TitleTmp != null) note1TitleTmp.text = "DUYURU";
            if (note1BodyTmp != null) note1BodyTmp.text = "——————\nÇiftlikte\ntoprak\nyeniden\nyeşerdi!";
            if (note2TitleTmp != null) note2TitleTmp.text = "ADA CANLANIYOR";
            if (note2BodyTmp != null) note2BodyTmp.text = "——————\nAkşam\nfenerleri\nyanacak.";
        }
        else if (day == 3)
        {
            if (posterHeaderTmp != null) posterHeaderTmp.text = "HASAT KARNAVALI";
            if (posterBodyTmp != null) posterBodyTmp.text = "—  YARIN ŞENLİK VAR!  —\n————————————\nMeydanda fenerler asıldı,\nstantlar hazırlanıyor.";
            if (posterSubTmp != null) posterSubTmp.text = "GÜN 3  ·  TÜM KASABA DAVETLİ";
        }
        else
        {
            if (posterHeaderTmp != null) posterHeaderTmp.text = "HASAT KARNAVALI";
            if (posterBodyTmp != null) posterBodyTmp.text = "—  ŞENLİK BAŞLADI!  —\n————————————\nMeydandaki tüm oyun\nstantları açık!";
            if (posterSubTmp != null) posterSubTmp.text = "GÜN 4  ·  İYİ EĞLENCELER!";
        }
    }

    void Update()
    {
        SyncPhysicalBoardTexts();

        if (!Application.isPlaying) return;

        if (IsInteractionBlocked())
        {
            HidePrompt();
            return;
        }

        EnsurePlayerReference();
        if (playerTransform == null)
        {
            HidePrompt();
            return;
        }

        Vector3 boardAnchor = transform.position + Vector3.up * 1.1f;
        float dist = Vector3.Distance(
            new Vector3(playerTransform.position.x, 0f, playerTransform.position.z),
            new Vector3(boardAnchor.x, 0f, boardAnchor.z)
        );

        if (dist <= interactDistance)
        {
            if (CozyHUDManager.Instance != null)
            {
                CozyHUDManager.Instance.ShowInteractionPrompt(this, $"[E] {promptLabel}");
                isShowingPrompt = true;
            }

            if (Input.GetKeyDown(KeyCode.E) && !NoticeBoardUI.ConsumedInteractThisFrame)
            {
                HidePrompt();
                NoticeBoardUI.OpenForDay(ResolveCurrentDay());
            }
        }
        else
        {
            HidePrompt();
        }
    }

    bool IsInteractionBlocked()
    {
        if (NoticeBoardUI.IsOpen) return true;
        if (PauseMenuManager.isPaused) return true;
        if (NPCDialogue.isDialogueActive || CozyDialogueUI.IsOpen) return true;
        if (PlayerToolController.isInventoryOpen) return true;
        if (PlayerToolController.IsMinigameActive()) return true;
        if (SleepDreamManager.Instance != null && SleepDreamManager.Instance.IsSleeping) return true;
        if (FlowerBloomCinematic.isCinematicActive) return true;
        if (SceneFader.IsFading) return true;
        if (EndingManager.isEndingActive) return true;
        if (CarnivalManager.IsCelebrationScreenOpen) return true;
        return false;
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

    void HidePrompt()
    {
        if (!isShowingPrompt) return;
        if (CozyHUDManager.Instance != null)
            CozyHUDManager.Instance.HideInteractionPrompt(this);
        isShowingPrompt = false;
    }
}
