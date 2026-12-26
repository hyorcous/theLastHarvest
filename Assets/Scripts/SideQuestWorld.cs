using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// 2., 3. ve 4. günün yan görevlerini IslandScene'de kurar (görev metinleri QuestJournal'da).
// Çuvalların yeri Resources/Environment/SideQuestProps prefab'ında; prefab'ı açıp taşımak yeterli.
public static class SideQuestWorld
{
    private const int HayPerTrip = 2;
    private static int hayInHand; // kucaktaki saman; sahne yeniden kurulunca sıfırlanır

    public static void Setup(Transform root, Transform islandProps)
    {
        hayInHand = 0;
        Transform holder = new GameObject("SideQuests").transform;
        holder.SetParent(root, false);

        SetupTrees(holder, islandProps);
        SetupHay(holder, islandProps);
        SetupSupplies(holder);
        SetupStalls(holder);
    }

    static void Notify(string message)
    {
        if (PlayerToolController.Instance != null) PlayerToolController.Instance.ShowNotification(message);
        else CozyHUDManager.Notify(message);
    }

    // ---------------------------------------------------------------- 2. gün: kasabanın kuru ağaçları

    static void SetupTrees(Transform holder, Transform props)
    {
        Transform dry = props != null ? props.Find("Agaclar_Kuru_Gun1-2") : null;
        Transform green = props != null ? props.Find("Agaclar_Yesil_Gun3-4") : null;
        if (dry == null || green == null) return;

        var dryTrees = new List<GameObject>();
        var greenTrees = new List<Transform>();
        for (int i = 0; i < dry.childCount && i < green.childCount; i++)
        {
            if (dry.GetChild(i).position.x < 42f) continue; // çiftlik kıyısındakilere ulaşılamıyor
            dryTrees.Add(dry.GetChild(i).gameObject);
            greenTrees.Add(green.GetChild(i));
        }

        for (int i = 0; i < dryTrees.Count; i++)
        {
            string step = $"trees:{i}";
            GameObject dead = dryTrees[i];
            Transform alive = greenTrees[i];
            if (QuestJournal.HasStep(step)) Bloom(dead, alive, props);

            SideQuestPoint point = null;
            point = SideQuestPoint.Create(holder, $"AgacSula_{i + 1}", dead.transform.position, "Ağacı Sula", 2.2f,
                () => QuestJournal.IsStepQuestActive("trees") && !QuestJournal.HasStep(step),
                () => WaterTree(point, step, dead, alive, props));
        }
    }

    static void WaterTree(SideQuestPoint point, string step, GameObject dead, Transform alive, Transform props)
    {
        GameManager gm = GameManager.Instance;
        PlayerToolController tools = PlayerToolController.Instance;
        if (gm == null || tools == null) return;
        if (!gm.HasWater())
        {
            Notify("Su kabı boş. Önce kuyudan doldur.");
            return;
        }

        // Su, gövdenin oyuncuya bakan dibine dökülsün
        Vector3 trunk = point.transform.position;
        Vector3 toPlayer = tools.playerTransform != null ? tools.playerTransform.position - trunk : Vector3.forward;
        toPlayer.y = 0f;
        Vector3 roots = trunk + toPlayer.normalized * 0.5f;

        tools.currentTool = PlayerToolController.Tool.WateringCan;
        tools.StartTimedFarmAction(PlayerToolController.FarmActionType.Water, roots, () =>
        {
            if (QuestJournal.HasStep(step) || !gm.UseWater()) return;
            QuestJournal.AddStep(step);
            Bloom(dead, alive, props);
            if (alive != null && alive.gameObject.activeInHierarchy) point.StartCoroutine(Grow(alive));
            FarmAudioManager.EnsureInstance().PlayFlowerBloom();
        });
    }

    // Kuru ağacın yerine yeşili gelir (3. günde zaten hepsi yeşerir)
    static void Bloom(GameObject dead, Transform alive, Transform props)
    {
        if (dead != null) dead.SetActive(false);
        if (alive == null) return;
        alive.SetParent(props, true);
        alive.gameObject.SetActive(true);
    }

    static IEnumerator Grow(Transform tree)
    {
        Vector3 full = tree.localScale;
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.9f)
        {
            if (tree == null) yield break;
            float k = 1f - (1f - t) * (1f - t);
            tree.localScale = full * (Mathf.Lerp(0.55f, 1f, k) + 0.08f * Mathf.Sin(t * Mathf.PI));
            yield return null;
        }
        if (tree != null) tree.localScale = full;
    }

    // ---------------------------------------------------------------- 3. gün: hayvanlara saman

    static void SetupHay(Transform holder, Transform props)
    {
        // Ahırın yanındaki balyaların ortası
        Vector3 center = Vector3.zero;
        int count = 0;
        Transform farm = props != null ? props.Find("Ciftlik") : null;
        if (farm != null)
            foreach (Transform t in farm)
                if (t.name.StartsWith("Prop_Haystack")) { center += t.position; count++; }
        if (count == 0) return;

        SideQuestPoint.Create(holder, "SamanAl", center / count, "Saman Al", 2.8f,
            () => QuestJournal.IsStepQuestActive("feed") && hayInHand == 0,
            () =>
            {
                hayInHand = HayPerTrip;
                Notify("Bir kucak saman aldın. İneğe ve kuzuya götür.");
            });
    }

    // Hayvanların [E] sırası: önce sevilir, 3. günden itibaren beslenir, 4. gün vedalaşılır
    public static void SetupAnimal(InspectableObject animal, bool cow, string id)
    {
        string feed = cow ? "feed:cow" : "feed:lamb";
        string bye = cow ? "farewell:cow" : "farewell:lamb";
        string action = "";

        animal.canInteract = () =>
        {
            if (!animal.IsInspecting)
            {
                if (!QuestJournal.IsAnimalPetted(id)) action = "pet";
                else if (hayInHand > 0 && QuestJournal.IsStepQuestActive("feed") && !QuestJournal.HasStep(feed)) action = "feed";
                else if (QuestJournal.IsStepQuestActive("farewell") && !QuestJournal.HasStep(bye)) action = "bye";
                else action = "";
                animal.actionVerb = action == "feed" ? "Saman Ver" : action == "bye" ? "Vedalaş" : "Sev";
            }
            return action.Length > 0;
        };

        animal.onInspectStarted += () =>
        {
            if (action == "feed")
                animal.inspectLines = new[]
                {
                    cow ? "<i>(İnek samanı kokladı, sonra gözlerini kapatıp keyifle çiğnemeye başladı.)</i>"
                        : "<i>(Kuzu samanı elinden yedi. Kuyruğu durmadan sallanıyor.)</i>",
                    cow ? "<b>Ölüm:</b>\n\n— Acele etme. Yarın da var."
                        : "<b>Ölüm:</b>\n\n— Demek beslemek böyle bir şeymiş."
                };
            else if (action == "bye")
                animal.inspectLines = new[]
                {
                    cow ? "<i>(İnek alnını omzuna yaslar ve bir süre öyle kalır.)</i>"
                        : "<i>(Kuzu cübbenin eteğini çekiştirir, gitmeni istemiyor gibi.)</i>",
                    cow ? "<b>Ölüm:</b>\n\n— Tarlalar artık yeşil. Aç kalmayacaksın."
                        : "<b>Ölüm:</b>\n\n— Büyüyeceksin, küçük şey. Bunu görmek isterdim."
                };
        };

        animal.onInspectEnded += () =>
        {
            if (action == "pet") QuestJournal.OnAnimalPetted(id);
            else if (action == "feed" && hayInHand > 0) { hayInHand--; QuestJournal.AddStep(feed); }
            else if (action == "bye") QuestJournal.AddStep(bye);
            action = "";
        };
    }

    // ---------------------------------------------------------------- 3. gün: dökülen erzak

    static void SetupSupplies(Transform holder)
    {
        GameObject prefab = Resources.Load<GameObject>("Environment/SideQuestProps");
        if (prefab == null) return;
        GameObject sacks = Object.Instantiate(prefab, holder);
        sacks.name = prefab.name;

        for (int i = 0; i < sacks.transform.childCount; i++)
        {
            GameObject sack = sacks.transform.GetChild(i).gameObject;
            string step = $"supplies:{i}";
            System.Func<bool> waiting = () => QuestJournal.IsStepQuestActive("supplies") && !QuestJournal.HasStep(step);
            sack.SetActive(waiting());

            SideQuestPoint point = SideQuestPoint.Create(holder, $"ErzakTopla_{i + 1}", sack.transform.position, "Çuvalı Topla", 1.9f, waiting,
                () =>
                {
                    QuestJournal.AddStep(step);
                    sack.SetActive(false);
                    int left = QuestJournal.SuppliesTarget - QuestJournal.CountSteps("supplies");
                    if (left > 0) Notify($"Çuvalı aldın. Kasabada {left} çuval daha var.");
                });
            // Gün sahne açıkken değişirse çuval yine görünsün
            point.StartCoroutine(KeepInSync(sack, waiting));
        }
    }

    static IEnumerator KeepInSync(GameObject target, System.Func<bool> visible)
    {
        WaitForSeconds wait = new WaitForSeconds(0.5f);
        while (target != null)
        {
            if (target.activeSelf != visible()) target.SetActive(visible());
            yield return wait;
        }
    }

    // ---------------------------------------------------------------- 4. gün: karnaval stantları

    static void SetupStalls(Transform holder)
    {
        Stall(holder, 0, new Vector3(60.3f, 0f, 7.2f), "Stantlara Bak",
            "<i>(Tezgâhta kasabanın kendi mahsulü: balkabağı, ekmek, mısır. Fiyat etiketi yok.)</i>",
            "<b>Ölüm:</b>\n\n— Dört gün önce burada boş çuvallar vardı.");
        Stall(holder, 1, new Vector3(65.1f, 0f, 6.0f), "Çadıra Bak",
            "<i>(Çadırın kumaşı yer yer yamalı ama renkleri hâlâ capcanlı.)</i>",
            "<b>Ölüm:</b>\n\n— Yamalar, vazgeçmeyenlerin işidir.");
        Stall(holder, 2, new Vector3(56.6f, 0f, 0.4f), "Oyun Standına Bak",
            "<i>(Stantta çocuklar için bir kutu dolusu oyuncak var. Biri tırpana benziyor, tahtadan.)</i>",
            "<b>Ölüm:</b>\n\n— Bununla kimse korkmuyor. Tuhaf... hoşuma gitti.");
    }

    static void Stall(Transform holder, int index, Vector3 position, string prompt, params string[] lines)
    {
        string step = $"stalls:{index}";
        SideQuestPoint.Create(holder, $"Stant_{index + 1}", position, prompt, 2.2f,
            () => QuestJournal.IsStepQuestActive("stalls") && !QuestJournal.HasStep(step),
            () => CozyDialogueUI.Show(lines, onComplete: () => QuestJournal.AddStep(step)));
    }
}
