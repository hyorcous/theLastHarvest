using UnityEngine;

public class ScenePortal : MonoBehaviour
{
    public string targetSceneName = "TownScene";
    public float interactDistance = 3f;

    private Transform playerTransform;
    private bool isPlayerNear = false;
    private bool isShowingPrompt = false;

    void Start()
    {
        EnsurePlayerReference();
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

        float dist = Vector3.Distance(transform.position, playerTransform.position);
        isPlayerNear = dist <= interactDistance && InteractionFocus.Offer(this, transform.position, playerTransform);

        if (isPlayerNear)
        {
            if (CozyHUDManager.Instance != null)
            {
                CozyHUDManager.Instance.ShowInteractionPrompt(this, $"[E] {targetSceneName} Sahnesine Geç");
                isShowingPrompt = true;
            }

            if (Input.GetKeyDown(KeyCode.E))
            {
                HidePrompt();
                SceneFader.FadeAndLoadScene(targetSceneName);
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
}