using System;
using UnityEngine;
using UnityEngine.Events;

public class InspectableObject : MonoBehaviour
{
    [Header("Obje ve Etkileşim Ayarları")]
    public string objectName = "Üç Bacaklı Kara Kedi";
    public string actionVerb = "Sev"; // Ekranda "[E] Üç Bacaklı Kara Kedi (Sev)" şeklinde görünür
    public float interactDistance = 3f;

    [Header("Görünürlük Koşulu (İsteğe Bağlı)")]
    public int minDay = 1; // Obje kaçıncı günden itibaren aktif olsun?
    public bool requirePumpkinsDelivered = false; // Örn: Çiçek için tikle, teslimattan sonra görünsün
    public bool hideVisualUntilReady = false; // Koşul sağlanana kadar objeyi gizle

    [Header("İnceleme / Düşünce Metinleri")]
    [TextArea(2, 4)]
    public string[] inspectLines = new string[]
    {
        "<i>(Üç bacaklı kara kedi bacaklarına sürtünüp mırlamaya başlar.)</i>",
        "<b>Ölüm:</b>\n\n— Hâlâ buradasın, küçük şey."
    };

    [Header("Etkileşim Olayları (İsteğe Bağlı)")]
    public UnityEvent onInspectStartedEvent;
    public UnityEvent onInspectEndedEvent;

    // İsteğe bağlı ek koşul (ör. kedi günde bir kez sevilebilir). false dönerse [E] istemi gösterilmez.
    public Func<bool> canInteract;

    public Action onInspectStarted;
    public Action onInspectEnded;

    public bool IsInspecting => isInspecting;

    private Transform playerTransform;
    private bool isPlayerNear = false;
    private bool isShowingPrompt = false;
    private bool isInspecting = false;
    private Renderer[] objectRenderers;
    private Collider[] objectColliders;

    void Start()
    {
        EnsurePlayerReference();

        objectRenderers = GetComponentsInChildren<Renderer>();
        objectColliders = GetComponentsInChildren<Collider>();

        UpdateVisibility();
    }

    void OnDisable()
    {
        HidePrompt();
        if (isInspecting)
        {
            EndInspect();
        }
    }

    void OnDestroy()
    {
        HidePrompt();
        if (isInspecting)
        {
            isInspecting = false;
            onInspectEnded?.Invoke();
        }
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
        if (hideVisualUntilReady)
            UpdateVisibility();

        // Diyalog dışarıdan zorla kapatıldıysa (ör. sahne geçişi/final) inceleme durumunu temizle
        if (isInspecting && !CozyDialogueUI.IsOpen && !NPCDialogue.isDialogueActive)
        {
            EndInspect();
        }

        if (!IsConditionMet() || IsInteractionBlocked() || (canInteract != null && !canInteract()))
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

        isPlayerNear = Vector3.Distance(transform.position, playerTransform.position) <= interactDistance
            && InteractionFocus.Offer(this, transform.position, playerTransform);

        if (isPlayerNear)
        {
            if (CozyHUDManager.Instance != null)
            {
                string prompt = string.IsNullOrWhiteSpace(actionVerb)
                    ? $"[E] {objectName}"
                    : $"[E] {objectName} ({actionVerb})";
                CozyHUDManager.Instance.ShowInteractionPrompt(this, prompt);
                isShowingPrompt = true;
            }

            if (Input.GetKeyDown(KeyCode.E))
            {
                StartInspect();
            }
        }
        else
        {
            HidePrompt();
        }
    }

    void StartInspect()
    {
        HidePrompt();
        isInspecting = true;
        onInspectStarted?.Invoke();
        onInspectStartedEvent?.Invoke();

        CozyDialogueUI.Show(inspectLines, onComplete: EndInspect);
    }

    void EndInspect()
    {
        if (!isInspecting) return;
        isInspecting = false;
        onInspectEnded?.Invoke();
        onInspectEndedEvent?.Invoke();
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

    bool IsConditionMet()
    {
        if (GameManager.Instance == null) return true;

        if (GameManager.Instance.currentDay < minDay)
            return false;

        if (requirePumpkinsDelivered && !GameManager.Instance.hasDeliveredPumpkins)
            return false;

        return true;
    }

    void UpdateVisibility()
    {
        bool visible = !hideVisualUntilReady || IsConditionMet();

        if (objectRenderers != null)
        {
            foreach (var r in objectRenderers)
                if (r != null) r.enabled = visible;
        }

        if (objectColliders != null)
        {
            foreach (var c in objectColliders)
                if (c != null) c.enabled = visible;
        }
    }
}
