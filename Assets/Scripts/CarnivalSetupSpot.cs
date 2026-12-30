using UnityEngine;

public class CarnivalSetupSpot : MonoBehaviour
{
    [Header("Kurulum Noktası Ayarları")]
    public string spotId = "day1_spot0";
    [Range(1, 3)] public int requiredDay = 1;
    public string promptText = "[E] Meydanı Temizle";
    public string completedNotification = "Meydan temizlendi!";
    public float interactRange = 3.2f;

    [Header("Görsel Aşamalar")]
    public GameObject beforeVisual;
    public GameObject afterVisual;
    public Transform beaconMarker;
    public Transform vfxSpawnPoint;

    [Header("Gün 4 Devir Teslimi")]
    [Tooltip("True ise 4. günde gerçek mini-oyun stantlarıyla çakışmaması için otomatik gizlenir.")]
    public bool hideAfterOnDay4 = true;
    [Tooltip("Bu ID'li sonraki gün kurulumu yapıldığında bu noktanın afterVisual objesi kapanır.")]
    public string supersededBySpotId = "";

    private Transform cachedPlayer;
    private bool isShowingPrompt = false;
    private Vector3 beaconBaseLocalPos;
    private bool beaconBaseCaptured = false;

    void Awake()
    {
        if (beaconMarker != null)
        {
            beaconBaseLocalPos = beaconMarker.localPosition;
            beaconBaseCaptured = true;
        }
    }

    void OnDisable()
    {
        HidePrompt();
    }

    void OnDestroy()
    {
        HidePrompt();
    }

    public bool IsCompletedForCurrentState(GameManager gm, int day)
    {
        if (requiredDay <= 2)
        {
            if (day >= 3) return true;
        }
        else if (day > requiredDay)
        {
            return true;
        }
        return gm != null && gm.IsCarnivalSpotDone(spotId);
    }

    public bool IsInteractiveForCurrentState(GameManager gm, int day)
    {
        if (gm == null || day <= 1) return false;
        if (gm.IsCarnivalSpotDone(spotId)) return false;

        if (day == 2)
        {
            if (requiredDay == 1) return true;
            if (requiredDay == 2) return gm.GetCarnivalConstructionCountForDay(1) >= 3;
            return false;
        }

        return day == requiredDay;
    }

    public void ApplyVisualState(bool showBefore, bool showAfter, bool showBeacon)
    {
        if (beforeVisual != null && beforeVisual.activeSelf != showBefore)
            beforeVisual.SetActive(showBefore);

        if (afterVisual != null && afterVisual.activeSelf != showAfter)
            afterVisual.SetActive(showAfter);

        if (beaconMarker != null && beaconMarker.gameObject.activeSelf != showBeacon)
            beaconMarker.gameObject.SetActive(showBeacon);

        if (!showBeacon)
            HidePrompt();
    }

    void Update()
    {
        if (IsInteractionBlocked())
        {
            HidePrompt();
            return;
        }

        GameManager gm = GameManager.Instance;
        if (gm == null || !IsInteractiveForCurrentState(gm, gm.currentDay))
        {
            HidePrompt();
            return;
        }

        if (beaconMarker != null && beaconMarker.gameObject.activeInHierarchy)
        {
            if (!beaconBaseCaptured)
            {
                beaconBaseLocalPos = beaconMarker.localPosition;
                beaconBaseCaptured = true;
            }
            beaconMarker.localPosition = beaconBaseLocalPos + Vector3.up * (Mathf.Sin(Time.time * 2.8f) * 0.14f);
            beaconMarker.Rotate(0f, 55f * Time.deltaTime, 0f, Space.Self);
        }

        EnsurePlayer();
        if (cachedPlayer == null)
        {
            HidePrompt();
            return;
        }

        Vector3 probePoint = vfxSpawnPoint != null ? vfxSpawnPoint.position : transform.position;
        bool inRange = NPCInteractionProximity.IsWithinWorldRange(probePoint, cachedPlayer.position, interactRange, out _, 2.4f)
            && InteractionFocus.Offer(this, probePoint, cachedPlayer);

        if (inRange)
        {
            if (CozyHUDManager.Instance != null)
            {
                CozyHUDManager.Instance.ShowInteractionPrompt(this, promptText);
                isShowingPrompt = true;
            }

            if (Input.GetKeyDown(KeyCode.E))
            {
                CompleteSpot();
            }
        }
        else
        {
            HidePrompt();
        }
    }

    void CompleteSpot()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null) return;

        HidePrompt();
        gm.MarkCarnivalSpotDone(spotId);

        int count = gm.GetCarnivalConstructionCountForDay(requiredDay);
        FarmAudioManager audio = FarmAudioManager.EnsureInstance();
        if (requiredDay == 1) audio.PlayWeedClear();
        else audio.PlayRepair();

        if (count >= 3)
            audio.PlayQuestComplete();

        SpawnBurstVfx();

        string suffix = $" ({count}/3)";
        if (count >= 3)
        {
            string doneMsg = requiredDay == 1
                ? "Karnaval meydanı temizlendi (3/3) — Şimdi stant iskeletlerini kurabilirsin!"
                : (requiredDay == 2
                    ? "Tüm stant iskeletleri kuruldu! (3/3)"
                    : "Karnaval fenerleri ve süslemeler hazır! (3/3)");
            CozyHUDManager.Notify(doneMsg, 3.2f);
        }
        else
        {
            CozyHUDManager.Notify(completedNotification + suffix, 2.5f);
        }

        CarnivalConstructionManager.RefreshActiveInstance(snapLights: true);
    }

    void SpawnBurstVfx()
    {
        Vector3 spawnPos = (vfxSpawnPoint != null ? vfxSpawnPoint.position : transform.position) + Vector3.up * 0.65f;
        GameObject fxGo = new GameObject("CarnivalSetupBurst");
        fxGo.transform.position = spawnPos;

        ParticleSystem ps = fxGo.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.loop = false;
        main.playOnAwake = false;
        main.duration = 0.45f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.85f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 2.2f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.36f);
        main.startColor = requiredDay == 3
            ? new ParticleSystem.MinMaxGradient(new Color(1.0f, 0.84f, 0.40f, 0.9f), new Color(1.0f, 0.62f, 0.30f, 0.75f))
            : new ParticleSystem.MinMaxGradient(new Color(0.92f, 0.85f, 0.72f, 0.75f), new Color(0.82f, 0.74f, 0.60f, 0.55f));
        main.gravityModifier = requiredDay == 3 ? -0.08f : 0.15f;
        main.stopAction = ParticleSystemStopAction.Destroy;

        var em = ps.emission;
        em.rateOverTime = 0f;
        em.SetBursts(new ParticleSystem.Burst[] { new ParticleSystem.Burst(0f, 16) });

        var sh = ps.shape;
        sh.shapeType = ParticleSystemShapeType.Sphere;
        sh.radius = 0.45f;

        var col = ps.colorOverLifetime;
        col.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(
            new GradientColorKey[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new GradientAlphaKey[] { new GradientAlphaKey(0.85f, 0f), new GradientAlphaKey(0f, 1f) }
        );
        col.color = g;

        var psr = fxGo.GetComponent<ParticleSystemRenderer>();
        Material mat = Resources.Load<Material>("M_NightGuideWisp");
        if (mat == null)
        {
            Shader s = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (s != null)
            {
                mat = new Material(s);
                mat.SetFloat("_Surface", 1f);
                mat.SetFloat("_Blend", 0f);
                mat.SetColor("_BaseColor", Color.white);
            }
        }
        if (mat != null) psr.sharedMaterial = mat;
        psr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        psr.receiveShadows = false;

        ps.Play();
        Destroy(fxGo, 1.6f);
    }

    bool IsInteractionBlocked()
    {
        if (PauseMenuManager.isPaused) return true;
        if (NPCDialogue.isDialogueActive || CozyDialogueUI.IsOpen) return true;
        if (PlayerToolController.isInventoryOpen) return true;
        if (SleepDreamManager.Instance != null && SleepDreamManager.Instance.IsSleeping) return true;
        if (FlowerBloomCinematic.isCinematicActive) return true;
        if (EndingManager.isEndingActive) return true;
        if (SceneFader.IsFading) return true;
        return false;
    }

    void EnsurePlayer()
    {
        if (cachedPlayer == null || !cachedPlayer.gameObject.activeInHierarchy)
        {
            GameObject p = GameObject.FindWithTag("Player");
            if (p == null) p = GameObject.Find("Mobile_FreeSample_male_1");
            if (p != null) cachedPlayer = p.transform;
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
