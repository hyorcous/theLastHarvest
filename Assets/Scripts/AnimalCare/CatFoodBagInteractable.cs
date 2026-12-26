using UnityEngine;

public class CatFoodBagInteractable : MonoBehaviour
{
    public float interactDistance = 2.2f;
    private Transform playerTransform;

    void OnDisable()
    {
        if (CozyHUDManager.Instance != null)
            CozyHUDManager.Instance.HideInteractionPrompt(this);
    }

    void EnsurePlayer()
    {
        if (playerTransform != null && playerTransform.gameObject.activeInHierarchy) return;
        GameObject p = GameObject.FindWithTag("Player");
        if (p == null) p = GameObject.Find("Mobile_FreeSample_male_1");
        if (p != null) playerTransform = p.transform;
    }

    bool IsBlocked()
    {
        if (Time.timeScale <= 0.0001f) return true;
        if (PauseMenuManager.isPaused) return true;
        if (NPCDialogue.isDialogueActive || CozyDialogueUI.IsOpen) return true;
        if (PlayerToolController.isInventoryOpen) return true;
        if (AnimalCareManager.IsCareActionActive) return true;
        if (PlayerToolController.Instance != null && PlayerToolController.Instance.IsMovementLocked) return true;
        if (SleepDreamManager.Instance != null && SleepDreamManager.Instance.IsSleeping) return true;
        if (FlowerBloomCinematic.isCinematicActive) return true;
        if (EndingManager.isEndingActive) return true;
        if (SceneFader.IsFading) return true;
        return false;
    }

    void Update()
    {
        AnimalCareManager mgr = AnimalCareManager.Instance;
        if (IsBlocked() || mgr == null || mgr.hasCatFoodInHand)
        {
            if (CozyHUDManager.Instance != null)
                CozyHUDManager.Instance.HideInteractionPrompt(this);
            return;
        }

        EnsurePlayer();
        if (playerTransform == null) return;

        Vector3 diff = playerTransform.position - transform.position;
        diff.y = 0f;
        if (diff.magnitude > interactDistance)
        {
            if (CozyHUDManager.Instance != null)
                CozyHUDManager.Instance.HideInteractionPrompt(this);
            return;
        }

        bool focused = InteractionFocus.Offer(this, transform.position, playerTransform);
        if (!focused)
        {
            if (CozyHUDManager.Instance != null)
                CozyHUDManager.Instance.HideInteractionPrompt(this);
            return;
        }

        if (CozyHUDManager.Instance != null)
            CozyHUDManager.Instance.ShowInteractionPrompt(this, "[E] Torbadan Kedi Maması Al");

        if (Input.GetKeyDown(KeyCode.E))
        {
            if (CozyHUDManager.Instance != null)
                CozyHUDManager.Instance.HideInteractionPrompt(this);

            mgr.PerformCareAction(transform.position, false, () =>
            {
                mgr.SetCatFoodInHand(true);
                CozyHUDManager.Notify("Bir avuç kedi maması aldın.");
            }, spawnPourVfx: false, totalDurationOverride: 0.65f);
        }
    }
}
