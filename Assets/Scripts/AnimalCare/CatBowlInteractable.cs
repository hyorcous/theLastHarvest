using System.Collections;
using UnityEngine;

public class CatBowlInteractable : MonoBehaviour
{
    public enum BowlMode { Food, Water }

    [Header("Kase Ayarları")]
    public BowlMode mode = BowlMode.Food;
    public float interactDistance = 2.2f;

    [Header("Kedi Duruş ve Dökme Noktaları")]
    public Transform catStandPoint;
    public Transform pourPoint;

    [Header("Dolgu Görseli (Visual Alt Objesi)")]
    public GameObject fillVisual;
    public Vector3 emptyLocalPos = new Vector3(0f, 0.03f, 0f);
    public Vector3 fullLocalPos = new Vector3(0f, 0.095f, 0f);

    public bool IsFilled => isFilled;

    private bool isFilled;
    private Transform playerTransform;
    private Coroutine fillRoutine;

    void OnDisable()
    {
        if (CozyHUDManager.Instance != null)
            CozyHUDManager.Instance.HideInteractionPrompt(this);
    }

    public void SetFilledImmediate(bool filled)
    {
        if (fillRoutine != null)
        {
            StopCoroutine(fillRoutine);
            fillRoutine = null;
        }
        isFilled = filled;
        if (fillVisual != null)
        {
            fillVisual.SetActive(filled);
            fillVisual.transform.localPosition = filled ? fullLocalPos : emptyLocalPos;
        }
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

    Vector3 GetPourPosition()
    {
        return pourPoint != null ? pourPoint.position : transform.position + Vector3.up * 0.14f;
    }

    void Update()
    {
        if (IsBlocked() || isFilled)
        {
            if (CozyHUDManager.Instance != null)
                CozyHUDManager.Instance.HideInteractionPrompt(this);
            return;
        }

        EnsurePlayer();
        AnimalCareManager mgr = AnimalCareManager.Instance;
        GameManager gm = GameManager.Instance;
        if (playerTransform == null || mgr == null) return;

        Vector3 diff = playerTransform.position - transform.position;
        diff.y = 0f;
        if (diff.magnitude > interactDistance)
        {
            if (CozyHUDManager.Instance != null)
                CozyHUDManager.Instance.HideInteractionPrompt(this);
            return;
        }

        string prompt;
        if (mode == BowlMode.Food)
        {
            prompt = mgr.hasCatFoodInHand ? "[E] Kaseye Mama Koy" : "[E] Önce Torbadan Mama Al";
        }
        else
        {
            prompt = (gm != null && gm.HasWater()) ? "[E] Kaseye Su Koy" : "[E] Su Kasesi Boş (Sulama Kabı Boş)";
        }

        bool focused = InteractionFocus.Offer(this, transform.position, playerTransform);
        if (!focused)
        {
            if (CozyHUDManager.Instance != null)
                CozyHUDManager.Instance.HideInteractionPrompt(this);
            return;
        }

        if (CozyHUDManager.Instance != null)
            CozyHUDManager.Instance.ShowInteractionPrompt(this, prompt);

        if (Input.GetKeyDown(KeyCode.E))
        {
            TryInteract(mgr, gm);
        }
    }

    void TryInteract(AnimalCareManager mgr, GameManager gm)
    {
        if (isFilled) return;

        if (mode == BowlMode.Food)
        {
            if (!mgr.hasCatFoodInHand)
            {
                CozyHUDManager.Notify("Önce yandaki torbadan bir avuç kedi maması al.");
                return;
            }

            if (CozyHUDManager.Instance != null) CozyHUDManager.Instance.HideInteractionPrompt(this);
            mgr.PerformCareAction(GetPourPosition(), false, () =>
            {
                mgr.SetCatFoodInHand(false);
                isFilled = true;
                StartFillAnimation();
                mgr.RecordCare("cat", false);
                mgr.CallCatToBowl(this, false);
            });
        }
        else
        {
            if (gm == null || !gm.HasWater())
            {
                CozyHUDManager.Notify("Sulama kabında su kalmadı, kuyudan doldurabilirsin.");
                return;
            }

            if (CozyHUDManager.Instance != null) CozyHUDManager.Instance.HideInteractionPrompt(this);
            mgr.PerformCareAction(GetPourPosition(), true, () =>
            {
                if (!gm.UseWater(1)) return;
                isFilled = true;
                StartFillAnimation();
                mgr.RecordCare("cat", true);
                mgr.CallCatToBowl(this, true);
            });
        }
    }

    public void TriggerFillVisualForTest()
    {
        isFilled = true;
        StartFillAnimation();
    }

    void StartFillAnimation()
    {
        if (fillRoutine != null) StopCoroutine(fillRoutine);
        fillRoutine = StartCoroutine(AnimateFill());
    }

    IEnumerator AnimateFill()
    {
        if (fillVisual == null) yield break;
        fillVisual.SetActive(true);
        fillVisual.transform.localPosition = emptyLocalPos;

        const float duration = 0.45f;
        float t = 0f;
        while (t < duration)
        {
            t += Time.deltaTime;
            float u = Mathf.Clamp01(t / duration);
            float eased = 1f - (1f - u) * (1f - u);
            fillVisual.transform.localPosition = Vector3.Lerp(emptyLocalPos, fullLocalPos, eased);
            yield return null;
        }
        fillVisual.transform.localPosition = fullLocalPos;
    }
}
