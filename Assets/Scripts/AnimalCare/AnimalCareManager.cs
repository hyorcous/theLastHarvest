using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class AnimalCareManager : MonoBehaviour
{
    public static AnimalCareManager Instance { get; private set; }
    public static bool IsCareActionActive { get; private set; }

    [Header("Çiftlik Yalakları")]
    public FarmTroughInteractable farmFoodTrough;
    public FarmTroughInteractable farmWaterTrough;

    [Header("Kedi Köşesi")]
    public CatBowlInteractable catFoodBowl;
    public CatBowlInteractable catWaterBowl;

    [Header("Hayvan Referansları")]
    public FarmAnimalCareBehavior cowBehavior;
    public FarmAnimalCareBehavior lambBehavior;
    public BlackCatAI blackCatAI;

    [Header("VFX Prefabları (Opsiyonel)")]
    public GameObject pouringVfxPrefab;
    public GameObject heartVfxPrefab;

    public bool hasCatFoodInHand { get; private set; }

    private int lastAppliedDay = -1;
    private Coroutine activeCareRoutine;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        Instance = null;
        IsCareActionActive = false;
    }

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        IsCareActionActive = false;
        hasCatFoodInHand = false;
        ResolveMissingReferences();
    }

    void OnEnable()
    {
        WorldProgressionManager.OnDayAtmosphereApplied += HandleDayApplied;
    }

    void OnDisable()
    {
        WorldProgressionManager.OnDayAtmosphereApplied -= HandleDayApplied;
        if (activeCareRoutine != null)
        {
            StopCoroutine(activeCareRoutine);
            activeCareRoutine = null;
        }
        IsCareActionActive = false;
    }

    void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
            IsCareActionActive = false;
        }
    }

    void Start()
    {
        ResolveMissingReferences();
        int currentDay = GameManager.Instance != null ? GameManager.Instance.currentDay : 1;
        SyncVisualsForDay(currentDay, false);
        lastAppliedDay = currentDay;
    }

    void ResolveMissingReferences()
    {
        if (farmFoodTrough == null || farmWaterTrough == null)
        {
            foreach (FarmTroughInteractable trough in FindObjectsByType<FarmTroughInteractable>(FindObjectsInactive.Include))
            {
                if (trough.mode == FarmTroughInteractable.TroughMode.Food && farmFoodTrough == null)
                    farmFoodTrough = trough;
                else if (trough.mode == FarmTroughInteractable.TroughMode.Water && farmWaterTrough == null)
                    farmWaterTrough = trough;
            }
        }

        if (catFoodBowl == null || catWaterBowl == null)
        {
            foreach (CatBowlInteractable bowl in FindObjectsByType<CatBowlInteractable>(FindObjectsInactive.Include))
            {
                if (bowl.mode == CatBowlInteractable.BowlMode.Food && catFoodBowl == null)
                    catFoodBowl = bowl;
                else if (bowl.mode == CatBowlInteractable.BowlMode.Water && catWaterBowl == null)
                    catWaterBowl = bowl;
            }
        }

        if (cowBehavior == null || lambBehavior == null)
        {
            foreach (FarmAnimalCareBehavior b in FindObjectsByType<FarmAnimalCareBehavior>(FindObjectsInactive.Include))
            {
                if (b.animalId == "cow" && cowBehavior == null) cowBehavior = b;
                else if (b.animalId == "lamb" && lambBehavior == null) lambBehavior = b;
            }
        }

        if (blackCatAI == null)
        {
            blackCatAI = FindAnyObjectByType<BlackCatAI>();
        }
    }

    void HandleDayApplied(int day)
    {
        bool isNewDayTransition = lastAppliedDay != -1 && day > lastAppliedDay;
        if (day != lastAppliedDay)
        {
            hasCatFoodInHand = false;
            SyncVisualsForDay(day, isNewDayTransition);
            lastAppliedDay = day;
        }
    }

    public void SyncVisualsForDay(int day, bool sendAnimalsHomeIfEmpty)
    {
        bool cowOrLambFedFood = IsFedFoodToday("cow", day) || IsFedFoodToday("lamb", day);
        bool cowOrLambFedWater = IsFedWaterToday("cow", day) || IsFedWaterToday("lamb", day);
        bool catFedFood = IsFedFoodToday("cat", day);
        bool catFedWater = IsFedWaterToday("cat", day);

        if (farmFoodTrough != null)
        {
            farmFoodTrough.SetStateImmediate(cowOrLambFedFood, false, false);
        }

        if (farmWaterTrough != null)
        {
            farmWaterTrough.SetStateImmediate(false, false, cowOrLambFedWater);
        }

        if (catFoodBowl != null)
        {
            catFoodBowl.SetFilledImmediate(catFedFood);
        }

        if (catWaterBowl != null)
        {
            catWaterBowl.SetFilledImmediate(catFedWater);
        }

        if (sendAnimalsHomeIfEmpty && !cowOrLambFedFood && !cowOrLambFedWater)
        {
            if (cowBehavior != null) cowBehavior.ReturnHome();
            if (lambBehavior != null) lambBehavior.ReturnHome();
        }
    }

    public void SetCatFoodInHand(bool hasFood)
    {
        hasCatFoodInHand = hasFood;
    }

    public SaveSystem.AnimalCareSaveEntry GetRecord(string animalId)
    {
        GameManager gm = GameManager.Instance;
        if (gm == null || string.IsNullOrEmpty(animalId)) return null;

        if (gm.animalCareRecords == null)
            gm.animalCareRecords = new List<SaveSystem.AnimalCareSaveEntry>();

        for (int i = 0; i < gm.animalCareRecords.Count; i++)
        {
            SaveSystem.AnimalCareSaveEntry entry = gm.animalCareRecords[i];
            if (entry != null && entry.animalId == animalId)
                return entry;
        }

        SaveSystem.AnimalCareSaveEntry created = new SaveSystem.AnimalCareSaveEntry
        {
            animalId = animalId,
            trustLevel = 0,
            lastFoodDay = 0,
            lastWaterDay = 0
        };
        gm.animalCareRecords.Add(created);
        return created;
    }

    public bool IsFedFoodToday(string animalId, int overrideDay = -1)
    {
        int day = overrideDay > 0 ? overrideDay : (GameManager.Instance != null ? GameManager.Instance.currentDay : 1);
        SaveSystem.AnimalCareSaveEntry rec = GetRecord(animalId);
        return rec != null && rec.lastFoodDay == day;
    }

    public bool IsFedWaterToday(string animalId, int overrideDay = -1)
    {
        int day = overrideDay > 0 ? overrideDay : (GameManager.Instance != null ? GameManager.Instance.currentDay : 1);
        SaveSystem.AnimalCareSaveEntry rec = GetRecord(animalId);
        return rec != null && rec.lastWaterDay == day;
    }

    public int GetTrustLevel(string animalId)
    {
        SaveSystem.AnimalCareSaveEntry rec = GetRecord(animalId);
        return rec != null ? Mathf.Clamp(rec.trustLevel, 0, 3) : 0;
    }

    public void RecordCare(string animalId, bool isWater, string customNotify = null)
    {
        int day = GameManager.Instance != null ? GameManager.Instance.currentDay : 1;
        SaveSystem.AnimalCareSaveEntry rec = GetRecord(animalId);
        bool firstCareToday = false;
        int newTrust = 0;

        if (rec != null)
        {
            bool alreadyCaredToday = (rec.lastFoodDay == day || rec.lastWaterDay == day);
            if (isWater)
                rec.lastWaterDay = day;
            else
                rec.lastFoodDay = day;

            if (!alreadyCaredToday)
            {
                firstCareToday = true;
                rec.trustLevel = Mathf.Clamp(rec.trustLevel + 1, 0, 3);
            }
            newTrust = rec.trustLevel;
        }

        if (!string.IsNullOrEmpty(customNotify))
        {
            CozyHUDManager.Notify(customNotify);
        }
        else if (firstCareToday)
        {
            CozyHUDManager.Notify(GetTrustStoryLine(animalId, newTrust, isWater));
        }
        else
        {
            string defaultMsg = animalId == "cat"
                ? (isWater ? "Kedi kasesine taze su koydun." : "Kedi kasesine mama koydun.")
                : (isWater ? "Yalağa serin su doldurdun." : "Yalağa taze yem koydun.");
            CozyHUDManager.Notify(defaultMsg);
        }
    }

    static string GetTrustStoryLine(string animalId, int trustLevel, bool isWater)
    {
        if (animalId == "cat")
        {
            switch (trustLevel)
            {
                case 1: return isWater
                    ? "Kara kedi suya temkinle yaklaşıyor, ama bu kez kaçmıyor."
                    : "Kara kedi mamayı koklayıp sana kısa bir bakış attı.";
                case 2: return isWater
                    ? "Kedi taze suyun sesini duyunca hemen kulaklarını dikti."
                    : "Kedi artık elinden korkmadan kaseye koşuyor.";
                default: return isWater
                    ? "Kedi suyunu içerken mırlıyor; seni dostu sayıyor."
                    : "Kedi mamayı görünce sevinçle kuyruğunu dikti.";
            }
        }

        string label = animalId == "lamb" ? "Kuzu" : "İnek";
        switch (trustLevel)
        {
            case 1: return isWater
                ? $"{label} serin suyu görünce yavaşça yaklaşıyor."
                : $"{label} taze yemi koklayıp sakinleşti.";
            case 2: return isWater
                ? $"{label} artık seni görünce suyun başına geliyor."
                : $"{label} yalağı doldurmanı bekler gibi başını uzattı.";
            default: return isWater
                ? $"{label} huzurla suyunu içiyor; yanında kendini güvende hissediyor."
                : $"{label} minnetle yemi yiyor; bu çiftlik seninle yeniden canlandı.";
        }
    }

    public bool PerformCareAction(Vector3 targetPos, bool isWaterAction, Action onMidAction, bool spawnPourVfx = true, float totalDurationOverride = -1f)
    {
        if (IsCareActionActive) return false;
        if (PlayerToolController.Instance != null && PlayerToolController.Instance.IsMovementLocked)
            return false;

        if (activeCareRoutine != null)
        {
            StopCoroutine(activeCareRoutine);
        }
        activeCareRoutine = StartCoroutine(CareActionRoutine(targetPos, isWaterAction, onMidAction, spawnPourVfx, totalDurationOverride));
        return true;
    }

    IEnumerator CareActionRoutine(Vector3 targetPos, bool isWaterAction, Action onMidAction, bool spawnPourVfx, float totalDurationOverride)
    {
        IsCareActionActive = true;

        GameObject player = GameObject.FindWithTag("Player");
        if (player == null) player = GameObject.Find("Mobile_FreeSample_male_1");

        Animator anim = FindActivePlayerAnimator(player);
        if (PlayerToolController.Instance != null)
        {
            PlayerToolController.Instance.FaceTargetSmoothly(targetPos);
        }

        ClearWalkingAndUpperBody(anim);

        // NOTE: Never trigger "Pickup" on Azrail.controller (it maps to CutWeed).
        float midDelay;
        float postDelay;
        if (isWaterAction)
        {
            float total = totalDurationOverride > 0f ? totalDurationOverride : 1.3f;
            midDelay = total * 0.42f;
            postDelay = total - midDelay;
            if (anim != null) anim.CrossFadeInFixedTime("Water", 0.12f, 0, 0f);
        }
        else
        {
            float total = totalDurationOverride > 0f ? totalDurationOverride : 1.1f;
            midDelay = total * 0.45f;
            postDelay = total - midDelay;
            if (anim != null) anim.CrossFadeInFixedTime("Plant", 0.12f, 0, 0.08f);
        }

        float elapsed = 0f;
        while (elapsed < midDelay)
        {
            RotatePlayerToward(player, targetPos, elapsed);
            elapsed += Time.deltaTime;
            yield return null;
        }

        onMidAction?.Invoke();

        if (spawnPourVfx)
        {
            AnimalCareVFX.SpawnPour(targetPos, isWaterAction, pouringVfxPrefab);
        }

        FarmAudioManager audio = FarmAudioManager.EnsureInstance();
        if (audio != null)
        {
            if (isWaterAction) audio.PlayWater();
            else audio.PlaySeed();
        }

        elapsed = 0f;
        while (elapsed < postDelay)
        {
            elapsed += Time.deltaTime;
            yield return null;
        }

        if (anim != null)
        {
            anim.CrossFadeInFixedTime("Idle", 0.2f, 0);
        }

        yield return new WaitForSeconds(0.1f);
        activeCareRoutine = null;
        IsCareActionActive = false;
    }

    static void RotatePlayerToward(GameObject player, Vector3 targetPos, float elapsed)
    {
        if (player == null || elapsed > 0.35f) return;
        Vector3 dir = targetPos - player.transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.0001f) return;
        Quaternion targetRot = Quaternion.LookRotation(dir.normalized, Vector3.up);
        player.transform.rotation = Quaternion.Slerp(player.transform.rotation, targetRot, Mathf.Clamp01(Time.deltaTime * 12f));
    }

    static Animator FindActivePlayerAnimator(GameObject player)
    {
        if (player == null) return null;
        Animator[] animators = player.GetComponentsInChildren<Animator>(false);
        for (int i = 0; i < animators.Length; i++)
        {
            Animator a = animators[i];
            if (a != null && a.gameObject.activeInHierarchy && a.enabled && a.runtimeAnimatorController != null)
            {
                return a;
            }
        }
        return null;
    }

    static void ClearWalkingAndUpperBody(Animator anim)
    {
        if (anim == null || anim.runtimeAnimatorController == null) return;

        foreach (AnimatorControllerParameter p in anim.parameters)
        {
            if (p.type == AnimatorControllerParameterType.Bool && (p.name == "IsWalking" || p.name == "isWalking"))
                anim.SetBool(p.name, false);
            else if (p.type == AnimatorControllerParameterType.Float && p.name == "Speed")
                anim.SetFloat(p.name, 0f);
        }

        if (anim.layerCount > 1)
        {
            anim.SetLayerWeight(1, 0f);
        }
    }

    public void SpawnHeartsAt(Vector3 worldPos)
    {
        AnimalCareVFX.SpawnHearts(worldPos, heartVfxPrefab);
    }

    public void CallFarmAnimalsToTrough(FarmTroughInteractable trough, bool isWater)
    {
        if (trough == null) return;
        if (cowBehavior != null && trough.cowStandPoint != null)
        {
            cowBehavior.GoToTrough(trough.cowStandPoint, trough.transform, isWater);
        }
        if (lambBehavior != null && trough.lambStandPoint != null)
        {
            lambBehavior.GoToTrough(trough.lambStandPoint, trough.transform, isWater);
        }
    }

    public void CallCatToBowl(CatBowlInteractable bowl, bool isWater)
    {
        if (bowl == null || blackCatAI == null || bowl.catStandPoint == null) return;
        blackCatAI.CallToBowl(bowl.catStandPoint, bowl.transform, isWater);
    }
}
