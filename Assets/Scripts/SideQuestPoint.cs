using System;
using UnityEngine;

// Yan görev noktası: yaklaşınca [E] istemi gösterir, basınca verilen işi yapar.
public class SideQuestPoint : MonoBehaviour
{
    public string prompt = "";
    public float range = 2.2f;
    public Func<bool> available;
    public Action onUse;

    private Transform player;
    private bool showing;

    public static SideQuestPoint Create(Transform parent, string name, Vector3 position, string prompt, float range, Func<bool> available, Action onUse)
    {
        SideQuestPoint p = new GameObject(name).AddComponent<SideQuestPoint>();
        p.transform.SetParent(parent, false);
        p.transform.position = position;
        p.prompt = prompt;
        p.range = range;
        p.available = available;
        p.onUse = onUse;
        return p;
    }

    static bool Blocked()
    {
        return PauseMenuManager.isPaused || NPCDialogue.isDialogueActive || CozyDialogueUI.IsOpen ||
               PlayerToolController.isInventoryOpen || FlowerBloomCinematic.isCinematicActive ||
               EndingManager.isEndingActive || SceneFader.IsFading || Time.timeScale <= 0f ||
               (SleepDreamManager.Instance != null && SleepDreamManager.Instance.IsSleeping) ||
               (PlayerToolController.Instance != null && PlayerToolController.Instance.IsMovementLocked);
    }

    void Update()
    {
        if (Blocked() || (available != null && !available())) { Hide(); return; }

        if (player == null || !player.gameObject.activeInHierarchy)
        {
            GameObject go = GameObject.FindWithTag("Player");
            player = go != null ? go.transform : null;
        }
        if (player == null) { Hide(); return; }

        Vector3 d = transform.position - player.position;
        d.y = 0f;
        if (d.magnitude > range || !InteractionFocus.Offer(this, transform.position, player)) { Hide(); return; }

        if (CozyHUDManager.Instance != null)
        {
            CozyHUDManager.Instance.ShowInteractionPrompt(this, $"[E] {prompt}");
            showing = true;
        }
        if (Input.GetKeyDown(KeyCode.E))
        {
            Hide();
            Use();
        }
    }

    public void Use() => onUse?.Invoke();

    void OnDisable() => Hide();

    void Hide()
    {
        if (!showing) return;
        showing = false;
        if (CozyHUDManager.Instance != null) CozyHUDManager.Instance.HideInteractionPrompt(this);
    }
}
