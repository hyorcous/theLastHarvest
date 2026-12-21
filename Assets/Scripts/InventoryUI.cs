using UnityEngine;
using UnityEngine.UI;

// [I / Tab] envanter ekranı. Açık/kapalı durumu PlayerToolController.isInventoryOpen'dan okunur.
public class InventoryUI : MonoBehaviour
{
    private class ItemCard
    {
        public Image border;
        public Image dot;
        public Image icon;
        public Text count;
        public Text badge;
    }

    private static InventoryUI instance;

    private CanvasGroup screen;
    private Text materialText;
    private readonly ItemCard[] seedCards = new ItemCard[CropUtility.AllCrops.Length];
    private readonly ItemCard[] cropCards = new ItemCard[CropUtility.AllCrops.Length];

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        instance = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoInitialize()
    {
        if (instance != null) return;
        GameObject host = new GameObject("InventoryUI");
        instance = host.AddComponent<InventoryUI>();
        DontDestroyOnLoad(host);
    }

    void Awake()
    {
        BuildScreen();
    }

    void LateUpdate()
    {
        bool visible = PlayerToolController.isInventoryOpen && !QuestJournalUI.ShowJournal && !PauseMenuManager.isPaused && !NPCDialogue.isDialogueActive;
        if (visible) Refresh();
        CozyMenuTheme.UpdateScreen(screen, visible);
    }

    void BuildScreen()
    {
        screen = CozyMenuTheme.CreateScreen(transform, "InventoryScreen", 100);
        RectTransform panel = CozyMenuTheme.CreatePanel(screen.transform, "ENVANTER", 840f, 750f);

        AddSectionLabel(panel, "Tohumlar", "Ekmek istediğin tohumu seç", 104f);
        AddSectionLabel(panel, "Hasat Edilen Ekinler", "", 342f);

        for (int i = 0; i < CropUtility.AllCrops.Length; i++)
        {
            CropType type = CropUtility.AllCrops[i];
            float x = (i - 1) * 244f;

            seedCards[i] = CreateCard(panel, type, x, 148f, 170f);
            Button button = seedCards[i].border.gameObject.AddComponent<Button>();
            seedCards[i].border.raycastTarget = true;
            button.transition = Selectable.Transition.None;
            CozyMenuTheme.SetupClick(button, () => SelectSeed(type));
            button.gameObject.AddComponent<CozyMenuHover>();

            cropCards[i] = CreateCard(panel, type, x, 386f, 146f);
        }

        Image materialFill = CozyMenuTheme.CreateInset(panel, "RepairMaterials", out Image materialBorder);
        CozyMenuTheme.Place(materialBorder.rectTransform, 0f, 556f, 724f, 60f);

        Text materialLabel = CozyMenuTheme.CreateText(materialFill.transform, "Tamir Malzemesi", 22, TextAnchor.MiddleLeft, CozyMenuTheme.TextColor);
        CozyMenuTheme.Stretch(materialLabel.rectTransform, 0f);
        materialLabel.rectTransform.offsetMin = new Vector2(24f, 0f);

        materialText = CozyMenuTheme.CreateText(materialFill.transform, "0", 26, TextAnchor.MiddleRight, CozyMenuTheme.TitleColor);
        CozyMenuTheme.Stretch(materialText.rectTransform, 0f);
        materialText.rectTransform.offsetMax = new Vector2(-24f, 0f);

        Button close = CozyMenuTheme.CreateButton(panel, "Kapat  [I / Tab]", 72f, () => PlayerToolController.isInventoryOpen = false);
        CozyMenuTheme.Place((RectTransform)close.transform, 0f, 644f, 340f, 72f);
    }

    static void AddSectionLabel(RectTransform panel, string title, string hint, float top)
    {
        Text titleText = CozyMenuTheme.CreateText(panel, title, 24, TextAnchor.MiddleLeft, CozyMenuTheme.TextColor);
        CozyMenuTheme.Place(titleText.rectTransform, -181f, top, 362f, 36f);

        Text hintText = CozyMenuTheme.CreateText(panel, hint, 18, TextAnchor.MiddleRight, CozyMenuTheme.MutedTextColor, FontStyle.Normal);
        CozyMenuTheme.Place(hintText.rectTransform, 181f, top, 362f, 36f);
    }

    static ItemCard CreateCard(RectTransform panel, CropType type, float x, float top, float height)
    {
        ItemCard card = new ItemCard();
        Image fill = CozyMenuTheme.CreateInset(panel, "Card_" + type, out card.border);
        CozyMenuTheme.Place(card.border.rectTransform, x, top, 236f, height);

        card.dot = CozyMenuTheme.CreateImage(fill.transform, "Dot", CozyMenuTheme.CircleSprite, CropUtility.GetDefaultMatureColor(type));
        CozyMenuTheme.Place(card.dot.rectTransform, 0f, 20f, 26f, 26f);

        card.icon = CozyMenuTheme.CreateImage(fill.transform, "Icon", null, Color.white);
        card.icon.preserveAspect = true;
        CozyMenuTheme.Place(card.icon.rectTransform, 0f, 8f, 48f, 48f);

        Text nameText = CozyMenuTheme.CreateText(fill.transform, CropUtility.GetDefaultDisplayName(type), 20, TextAnchor.MiddleCenter, CozyMenuTheme.MutedTextColor);
        CozyMenuTheme.Place(nameText.rectTransform, 0f, 58f, 210f, 28f);

        card.count = CozyMenuTheme.CreateText(fill.transform, "0", 34, TextAnchor.MiddleCenter, CozyMenuTheme.TextColor);
        CozyMenuTheme.Place(card.count.rectTransform, 0f, 88f, 210f, 42f);

        card.badge = CozyMenuTheme.CreateText(fill.transform, "", 16, TextAnchor.MiddleCenter, CozyMenuTheme.AccentColor);
        CozyMenuTheme.Place(card.badge.rectTransform, 0f, 134f, 210f, 22f);
        return card;
    }

    static void SelectSeed(CropType type)
    {
        if (GameManager.Instance != null) GameManager.Instance.SetSelectedSeed(type);
    }

    void Refresh()
    {
        GameManager gm = GameManager.Instance;
        CropType selected = gm != null ? gm.selectedSeed : CropType.Pumpkin;

        for (int i = 0; i < CropUtility.AllCrops.Length; i++)
        {
            CropType type = CropUtility.AllCrops[i];
            bool isSelected = type == selected;

            RefreshCard(seedCards[i], type, gm != null ? gm.GetSeedCount(type) : 0, CozyMenuTheme.EmptyColor);
            seedCards[i].border.color = isSelected ? CozyMenuTheme.AccentColor : CozyMenuTheme.InsetBorderColor;
            seedCards[i].badge.text = isSelected ? "Seçili" : "";

            RefreshCard(cropCards[i], type, gm != null ? gm.GetCropCount(type) : 0, CozyMenuTheme.MutedTextColor);
        }

        materialText.text = gm != null ? gm.repairMaterials.ToString() : "0";
    }

    static void RefreshCard(ItemCard card, CropType type, int count, Color zeroColor)
    {
        card.count.text = count.ToString();
        card.count.color = count > 0 ? CozyMenuTheme.TextColor : zeroColor;

        Sprite icon = CozyHUDManager.Instance != null ? CozyHUDManager.Instance.GetCropIcon(type) : null;
        card.icon.sprite = icon;
        card.icon.enabled = icon != null;
        card.dot.enabled = icon == null;
    }
}
