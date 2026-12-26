using System.Collections;
using UnityEngine;

public class FarmTroughInteractable : MonoBehaviour
{
    public enum TroughMode { Food, Water }

    [Header("Yalak Ayarları")]
    public TroughMode mode = TroughMode.Food;
    public float interactDistance = 2.6f;

    [Header("Hayvan Duruş ve Dökme Noktaları")]
    public Transform cowStandPoint;
    public Transform lambStandPoint;
    public Transform pourPoint;

    [Header("Dolgu Görselleri (Visual Alt Objeleri)")]
    public GameObject hayFillVisual;
    public Vector3 hayEmptyLocalPos = new Vector3(0f, 0.08f, 0f);
    public Vector3 hayFullLocalPos = new Vector3(0f, 0.25f, 0f);

    public GameObject cropMixFillVisual;
    public Vector3 cropEmptyLocalPos = new Vector3(0f, 0.14f, 0f);
    public Vector3 cropFullLocalPos = new Vector3(0f, 0.31f, 0f);

    public GameObject waterFillVisual;
    public Vector3 waterEmptyLocalPos = new Vector3(0f, 0.10f, 0f);
    public Vector3 waterFullLocalPos = new Vector3(0f, 0.31f, 0f);

    public bool HasHay => hasHay;
    public bool HasCropMix => hasCropMix;
    public bool HasWater => hasWater;

    private bool hasHay;
    private bool hasCropMix;
    private bool hasWater;
    private Transform playerTransform;
    private Coroutine hayRoutine;
    private Coroutine cropRoutine;
    private Coroutine waterRoutine;

    void OnDisable()
    {
        if (CozyHUDManager.Instance != null)
            CozyHUDManager.Instance.HideInteractionPrompt(this);
    }

    public void SetStateImmediate(bool hay, bool cropMix, bool water)
    {
        StopFillRoutines();
        hasHay = hay;
        hasCropMix = cropMix;
        hasWater = water;

        ApplyFillImmediate(hayFillVisual, hasHay, hayEmptyLocalPos, hayFullLocalPos);
        ApplyFillImmediate(cropMixFillVisual, hasCropMix, cropEmptyLocalPos, cropFullLocalPos);
        ApplyFillImmediate(waterFillVisual, hasWater, waterEmptyLocalPos, waterFullLocalPos);
    }

    void StopFillRoutines()
    {
        if (hayRoutine != null) { StopCoroutine(hayRoutine); hayRoutine = null; }
        if (cropRoutine != null) { StopCoroutine(cropRoutine); cropRoutine = null; }
        if (waterRoutine != null) { StopCoroutine(waterRoutine); waterRoutine = null; }
    }

    static void ApplyFillImmediate(GameObject visual, bool active, Vector3 emptyPos, Vector3 fullPos)
    {
        if (visual == null) return;
        visual.SetActive(active);
        visual.transform.localPosition = active ? fullPos : emptyPos;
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
        return pourPoint != null ? pourPoint.position : transform.position + Vector3.up * 0.4f;
    }

    bool TryFindAvailableCrop(GameManager gm, out CropType crop)
    {
        crop = CropType.None;
        if (gm == null) return false;
        if (gm.GetCropCount(CropType.Wheat) > 0) { crop = CropType.Wheat; return true; }
        if (gm.GetCropCount(CropType.Corn) > 0) { crop = CropType.Corn; return true; }
        if (gm.GetCropCount(CropType.Pumpkin) > 0) { crop = CropType.Pumpkin; return true; }
        return false;
    }

    void Update()
    {
        if (IsBlocked())
        {
            if (CozyHUDManager.Instance != null)
                CozyHUDManager.Instance.HideInteractionPrompt(this);
            return;
        }

        EnsurePlayer();
        GameManager gm = GameManager.Instance;
        if (playerTransform == null || gm == null) return;

        Vector3 diff = playerTransform.position - transform.position;
        diff.y = 0f;
        if (diff.magnitude > interactDistance)
        {
            if (CozyHUDManager.Instance != null)
                CozyHUDManager.Instance.HideInteractionPrompt(this);
            return;
        }

        bool canInteract = false;
        string prompt = "";

        if (mode == TroughMode.Food)
        {
            if (!hasHay && !hasCropMix)
            {
                canInteract = true;
                if (gm.repairMaterials > 0)
                    prompt = "[E] Yalağa Kuru Ot Koy";
                else if (TryFindAvailableCrop(gm, out CropType availableCrop))
                    prompt = $"[E] Yalağa {gm.GetCropDisplayName(availableCrop)} Koy";
                else
                    prompt = "[E] Yalak Boş (Kuru Ot veya Ekin Gerekli)";
            }
            else if (hasHay && !hasCropMix && TryFindAvailableCrop(gm, out CropType enrichCrop))
            {
                canInteract = true;
                prompt = $"[E] Yalağa {gm.GetCropDisplayName(enrichCrop)} Ekle (Zengin Yem)";
            }
        }
        else
        {
            if (!hasWater)
            {
                canInteract = true;
                prompt = gm.HasWater() ? "[E] Yalağa Su Doldur" : "[E] Yalak Boş (Sulama Kabı Boş)";
            }
        }

        if (!canInteract)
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
            CozyHUDManager.Instance.ShowInteractionPrompt(this, prompt);

        if (Input.GetKeyDown(KeyCode.E))
        {
            TryInteract(gm);
        }
    }

    void TryInteract(GameManager gm)
    {
        AnimalCareManager mgr = AnimalCareManager.Instance;
        if (mgr == null) return;

        if (mode == TroughMode.Water)
        {
            if (hasWater) return;
            if (!gm.HasWater())
            {
                CozyHUDManager.Notify("Sulama kabında su kalmadı, kuyudan doldurabilirsin.");
                return;
            }

            if (CozyHUDManager.Instance != null) CozyHUDManager.Instance.HideInteractionPrompt(this);
            mgr.PerformCareAction(GetPourPosition(), true, () =>
            {
                if (!gm.UseWater(1)) return;
                hasWater = true;
                if (waterRoutine != null) StopCoroutine(waterRoutine);
                waterRoutine = StartCoroutine(AnimateFill(waterFillVisual, waterEmptyLocalPos, waterFullLocalPos));
                mgr.RecordCare("cow", true);
                mgr.RecordCare("lamb", true);
                mgr.CallFarmAnimalsToTrough(this, true);
            });
            return;
        }

        // Food mode
        if (!hasHay && !hasCropMix)
        {
            if (gm.repairMaterials > 0)
            {
                if (CozyHUDManager.Instance != null) CozyHUDManager.Instance.HideInteractionPrompt(this);
                mgr.PerformCareAction(GetPourPosition(), false, () =>
                {
                    if (!gm.ConsumeRepairMaterial(1)) return;
                    hasHay = true;
                    if (hayRoutine != null) StopCoroutine(hayRoutine);
                    hayRoutine = StartCoroutine(AnimateFill(hayFillVisual, hayEmptyLocalPos, hayFullLocalPos));
                    mgr.RecordCare("cow", false);
                    mgr.RecordCare("lamb", false);
                    mgr.CallFarmAnimalsToTrough(this, false);
                });
            }
            else if (TryFindAvailableCrop(gm, out CropType crop))
            {
                if (CozyHUDManager.Instance != null) CozyHUDManager.Instance.HideInteractionPrompt(this);
                string cropName = gm.GetCropDisplayName(crop);
                mgr.PerformCareAction(GetPourPosition(), false, () =>
                {
                    if (!gm.UseCrop(crop, 1)) return;
                    hasCropMix = true;
                    if (cropRoutine != null) StopCoroutine(cropRoutine);
                    cropRoutine = StartCoroutine(AnimateFill(cropMixFillVisual, cropEmptyLocalPos, cropFullLocalPos));
                    mgr.RecordCare("cow", false, $"Yalağa taze {cropName.ToLower()} koydun!");
                    mgr.RecordCare("lamb", false);
                    mgr.CallFarmAnimalsToTrough(this, false);
                });
            }
            else
            {
                CozyHUDManager.Notify("Yalağa koymak için tırpanla kuru ot biçebilir veya hasat ettiğin ekinleri kullanabilirsin.");
            }
        }
        else if (hasHay && !hasCropMix && TryFindAvailableCrop(gm, out CropType enrichCrop))
        {
            if (CozyHUDManager.Instance != null) CozyHUDManager.Instance.HideInteractionPrompt(this);
            string cropName = gm.GetCropDisplayName(enrichCrop);
            mgr.PerformCareAction(GetPourPosition(), false, () =>
            {
                if (!gm.UseCrop(enrichCrop, 1)) return;
                hasCropMix = true;
                if (cropRoutine != null) StopCoroutine(cropRoutine);
                cropRoutine = StartCoroutine(AnimateFill(cropMixFillVisual, cropEmptyLocalPos, cropFullLocalPos));
                CozyHUDManager.Notify($"Yalağa {cropName.ToLower()} ekledin — zengin yem hazır!");
                mgr.CallFarmAnimalsToTrough(this, false);
            });
        }
    }

    public void TriggerFillVisualForTest(bool hay, bool cropMix, bool water)
    {
        if (hay && !hasHay)
        {
            hasHay = true;
            if (hayRoutine != null) StopCoroutine(hayRoutine);
            hayRoutine = StartCoroutine(AnimateFill(hayFillVisual, hayEmptyLocalPos, hayFullLocalPos));
        }
        if (cropMix && !hasCropMix)
        {
            hasCropMix = true;
            if (cropRoutine != null) StopCoroutine(cropRoutine);
            cropRoutine = StartCoroutine(AnimateFill(cropMixFillVisual, cropEmptyLocalPos, cropFullLocalPos));
        }
        if (water && !hasWater)
        {
            hasWater = true;
            if (waterRoutine != null) StopCoroutine(waterRoutine);
            waterRoutine = StartCoroutine(AnimateFill(waterFillVisual, waterEmptyLocalPos, waterFullLocalPos));
        }
    }

    IEnumerator AnimateFill(GameObject visual, Vector3 emptyPos, Vector3 fullPos)
    {
        if (visual == null) yield break;
        visual.SetActive(true);
        visual.transform.localPosition = emptyPos;

        const float duration = 0.45f;
        float t = 0f;
        while (t < duration)
        {
            t += Time.deltaTime;
            float u = Mathf.Clamp01(t / duration);
            float eased = 1f - (1f - u) * (1f - u);
            visual.transform.localPosition = Vector3.Lerp(emptyPos, fullPos, eased);
            yield return null;
        }
        visual.transform.localPosition = fullPos;
    }
}
