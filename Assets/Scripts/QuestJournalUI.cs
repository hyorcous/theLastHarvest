using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// [J] Görev Günlüğü ekranı. Envanterle aynı "menü açık" durumunu (PlayerToolController.isInventoryOpen)
// paylaşır, böylece hareket/alet/etkileşim kilitleri aynen geçerli olur.
public class QuestJournalUI : MonoBehaviour
{
    public static bool ShowJournal;
    private const float CardHeight = 102f; // 5 yan görev kartı panele sığsın

    private static QuestJournalUI instance;

    private CanvasGroup screen;
    private RectTransform panel;
    private readonly List<GameObject> dynamicRows = new List<GameObject>();
    private float refreshTimer;
    private float checkTimer;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        instance = null;
        ShowJournal = false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoInitialize()
    {
        if (instance != null) return;
        GameObject host = new GameObject("QuestJournalUI");
        instance = host.AddComponent<QuestJournalUI>();
        DontDestroyOnLoad(host);
    }

    public static bool IsVisible => PlayerToolController.isInventoryOpen && ShowJournal;

    public static void Toggle()
    {
        if (PlayerToolController.isInventoryOpen && ShowJournal)
        {
            PlayerToolController.isInventoryOpen = false;
            ShowJournal = false;
        }
        else
        {
            PlayerToolController.isInventoryOpen = true;
            ShowJournal = true;
        }
    }

    void Awake()
    {
        screen = CozyMenuTheme.CreateScreen(transform, "QuestJournalScreen", 101);
        panel = CozyMenuTheme.CreatePanel(screen.transform, "GÖREV GÜNLÜĞÜ", 1240f, 800f);

        Text storyHeader = CozyMenuTheme.CreateText(panel, "Hikâye", 26, TextAnchor.MiddleLeft, CozyMenuTheme.TitleColor);
        CozyMenuTheme.Place(storyHeader.rectTransform, -290f, 104f, 580f, 36f);

        Text sideHeader = CozyMenuTheme.CreateText(panel, "Yan Görevler", 26, TextAnchor.MiddleLeft, CozyMenuTheme.TitleColor);
        CozyMenuTheme.Place(sideHeader.rectTransform, 310f, 104f, 520f, 36f);

        Image divider = CozyMenuTheme.CreateImage(panel, "Divider", null, CozyMenuTheme.InsetBorderColor);
        CozyMenuTheme.Place(divider.rectTransform, 22f, 104f, 2f, 570f);

        Button close = CozyMenuTheme.CreateButton(panel, "Kapat  [J]", 68f, () =>
        {
            PlayerToolController.isInventoryOpen = false;
            ShowJournal = false;
        });
        CozyMenuTheme.Place((RectTransform)close.transform, 0f, 700f, 320f, 68f);
    }

    void Update()
    {
        // Menü kapanınca bir sonraki [I/Tab] yine envanteri açsın
        if (!PlayerToolController.isInventoryOpen) ShowJournal = false;

        checkTimer -= Time.unscaledDeltaTime;
        if (checkTimer <= 0f)
        {
            checkTimer = 0.5f;
            QuestJournal.CheckSideQuests();
        }
    }

    void LateUpdate()
    {
        bool visible = IsVisible && !PauseMenuManager.isPaused && !NPCDialogue.isDialogueActive;
        if (visible)
        {
            refreshTimer -= Time.unscaledDeltaTime;
            if (refreshTimer <= 0f)
            {
                refreshTimer = 0.4f;
                Rebuild();
            }
        }
        else
        {
            refreshTimer = 0f;
        }
        CozyMenuTheme.UpdateScreen(screen, visible);
    }

    void Rebuild()
    {
        foreach (GameObject go in dynamicRows) if (go != null) Destroy(go);
        dynamicRows.Clear();

        GameManager gm = GameManager.Instance;
        int today = gm != null ? gm.currentDay : 1;

        // Sol sütun: ana hikâye, bugüne kadarki günler
        float top = 150f;
        int lastDay = 0;
        foreach (QuestJournal.Entry e in QuestJournal.GetMainEntries())
        {
            if (e.day > today) break;
            if (e.day != lastDay)
            {
                lastDay = e.day;
                string dayLabel = e.day == today ? $"Gün {e.day}  ·  bugün" : $"Gün {e.day}";
                Text dayText = Track(CozyMenuTheme.CreateText(panel, dayLabel, 21, TextAnchor.MiddleLeft,
                    e.day == today ? CozyMenuTheme.AccentColor : CozyMenuTheme.MutedTextColor));
                CozyMenuTheme.Place(dayText.rectTransform, -290f, top + 4f, 580f, 30f);
                top += 36f;
            }

            AddMainRow(e, top);
            top += 32f;
        }

        // Sağ sütun: yan görev kartları
        float cardTop = 148f;
        foreach (QuestJournal.SideQuest q in QuestJournal.GetSideQuests())
        {
            AddSideCard(q, cardTop);
            cardTop += CardHeight + 8f;
        }
    }

    void AddMainRow(QuestJournal.Entry e, float top)
    {
        Color boxColor, textColor;
        string prefix = "";
        switch (e.state)
        {
            case QuestJournal.EntryState.Done:
                boxColor = CozyMenuTheme.SuccessColor; textColor = new Color(0.84f, 0.80f, 0.72f, 0.55f); break;
            case QuestJournal.EntryState.Current:
                boxColor = CozyMenuTheme.AccentColor; textColor = CozyMenuTheme.TextColor; prefix = "<b>"; break;
            case QuestJournal.EntryState.Missed:
                boxColor = new Color(0.85f, 0.45f, 0.40f, 0.7f); textColor = new Color(0.84f, 0.80f, 0.72f, 0.55f); break;
            default:
                boxColor = CozyMenuTheme.InsetBorderColor; textColor = CozyMenuTheme.MutedTextColor; break;
        }

        Image box = Track(CozyMenuTheme.CreateImage(panel, "Check", CozyMenuTheme.RoundedSprite, boxColor));
        box.type = Image.Type.Sliced;
        CozyMenuTheme.Place(box.rectTransform, -566f, top + 7f, 18f, 18f);
        if (e.state == QuestJournal.EntryState.Pending || e.state == QuestJournal.EntryState.Current)
        {
            // İçi boş kutu görünümü
            Image inner = CozyMenuTheme.CreateImage(box.transform, "Inner", CozyMenuTheme.RoundedSprite, CozyMenuTheme.PanelColor);
            inner.type = Image.Type.Sliced;
            CozyMenuTheme.Stretch(inner.rectTransform, 3f);
        }

        string suffix = e.state == QuestJournal.EntryState.Missed ? "  <i>(kaçırıldı)</i>" : "";
        string label = prefix + e.text + (prefix.Length > 0 ? "</b>" : "") + suffix;
        Text t = Track(CozyMenuTheme.CreateText(panel, label, 20, TextAnchor.MiddleLeft, textColor, FontStyle.Normal));
        CozyMenuTheme.Place(t.rectTransform, -268f, top, 536f, 32f);
    }

    void AddSideCard(QuestJournal.SideQuest q, float top)
    {
        Image fill = CozyMenuTheme.CreateInset(panel, "Side_" + q.id, out Image border);
        Track(border);
        CozyMenuTheme.Place(border.rectTransform, 310f, top, 520f, CardHeight);
        border.color = q.done ? CozyMenuTheme.SuccessColor : (q.unlocked ? CozyMenuTheme.InsetBorderColor : new Color(1f, 1f, 1f, 0.08f));

        if (!q.unlocked)
        {
            string hint = string.IsNullOrEmpty(q.lockedHint) ? "Önce Fener Bekçisi ile konuş." : q.lockedHint;
            Text locked = CozyMenuTheme.CreateText(fill.transform, $"???\n<size=18>{hint}</size>", 24, TextAnchor.MiddleCenter, CozyMenuTheme.MutedTextColor);
            CozyMenuTheme.Stretch(locked.rectTransform, 12f);
            return;
        }

        Text title = CozyMenuTheme.CreateText(fill.transform, q.title + (q.done ? "   <color=#A6F2A6>· Tamamlandı</color>" : ""), 22, TextAnchor.MiddleLeft, CozyMenuTheme.TextColor);
        CozyMenuTheme.Place(title.rectTransform, 0f, 7f, 484f, 26f);

        Text desc = CozyMenuTheme.CreateText(fill.transform, q.description, 16, TextAnchor.UpperLeft, CozyMenuTheme.MutedTextColor, FontStyle.Normal);
        desc.horizontalOverflow = HorizontalWrapMode.Wrap;
        CozyMenuTheme.Place(desc.rectTransform, 0f, 33f, 484f, 42f);

        // İlerleme çubuğu
        Image track = CozyMenuTheme.CreateImage(fill.transform, "Track", CozyMenuTheme.RoundedSprite, new Color(1f, 1f, 1f, 0.08f));
        track.type = Image.Type.Sliced;
        CozyMenuTheme.Place(track.rectTransform, -144f, 79f, 196f, 10f);
        float ratio = q.target > 0 ? Mathf.Clamp01((float)q.progress / q.target) : 0f;
        Image bar = CozyMenuTheme.CreateImage(track.transform, "Bar", CozyMenuTheme.RoundedSprite, q.done ? CozyMenuTheme.SuccessColor : CozyMenuTheme.AccentColor);
        bar.type = Image.Type.Sliced;
        RectTransform barRect = bar.rectTransform;
        barRect.anchorMin = new Vector2(0f, 0f);
        barRect.anchorMax = new Vector2(Mathf.Max(0.04f, ratio), 1f);
        barRect.offsetMin = Vector2.zero;
        barRect.offsetMax = Vector2.zero;
        bar.enabled = ratio > 0f;

        Text count = CozyMenuTheme.CreateText(fill.transform, $"{q.progress} / {q.target}", 17, TextAnchor.MiddleLeft, CozyMenuTheme.TextColor);
        CozyMenuTheme.Place(count.rectTransform, -4f, 72f, 64f, 24f);

        Text reward = CozyMenuTheme.CreateText(fill.transform, q.reward, 16, TextAnchor.MiddleRight, CozyMenuTheme.AccentColor, FontStyle.Normal);
        CozyMenuTheme.Place(reward.rectTransform, 134f, 72f, 216f, 24f);
    }

    T Track<T>(T c) where T : Component
    {
        dynamicRows.Add(c.gameObject);
        return c;
    }
}
