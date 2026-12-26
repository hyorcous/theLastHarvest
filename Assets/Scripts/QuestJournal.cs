using System.Collections.Generic;
using UnityEngine;

// Görev günlüğü: ana hikâye adımları (gün gün) + yan görevler.
// Mantık statik QuestJournal'da, [J] ekranı QuestJournalUI'da.
public static class QuestJournal
{
    public enum EntryState { Done, Current, Pending, Missed }

    public struct Entry
    {
        public int day;
        public string text;
        public EntryState state;
    }

    public struct SideQuest
    {
        public string id;
        public string title;
        public string shortTitle;
        public string description;
        public string reward;
        public string lockedHint;
        public int progress;
        public int target;
        public bool unlocked;
        public bool done;
    }

    public const int WeedRewardSeedsPerType = 2;
    public const int FenceRewardSeedsPerType = 2;
    public const int AnimalRewardSeedsPerType = 1;
    public const int VillagerRewardSeedsPerType = 1;
    public const int AnimalTarget = 2; // çiftlikte bir inek, bir kuzu var
    public const int VillagerTarget = 2; // karnavaldan önce kasabada iki kişi dolaşıyor

    // ---------------------------------------------------------------- Ana hikâye

    public static List<Entry> GetMainEntries()
    {
        var list = new List<Entry>();
        GameManager gm = GameManager.Instance;
        if (gm == null) return list;

        int day = Mathf.Min(gm.currentDay, 4); // karnaval kaçırılmaz, sonraki güne sarkabilir
        int pumpkinGoal = gm.GetCropGoal(CropType.Pumpkin);
        int wheatGoal = gm.GetCropGoal(CropType.Wheat);
        int cornGoal = gm.GetCropGoal(CropType.Corn);

        int pumpkins = gm.GetCropCount(CropType.Pumpkin);
        int wheat = gm.GetCropCount(CropType.Wheat);
        int corn = gm.GetCropCount(CropType.Corn);

        // 1. Gün
        Add(list, 1, "Eski Fener Bekçisi ile konuş", gm.hasTalkedToKeeperDay1);
        int pumpkinReady = Mathf.Min(pumpkinGoal, gm.CountPreparedCrops(CropType.Pumpkin) + pumpkins);
        Add(list, 1, $"Tarlaya balkabağı ek ve sula ({(day > 1 ? pumpkinGoal : pumpkinReady)}/{pumpkinGoal})", day > 1 || pumpkinReady >= pumpkinGoal);
        Add(list, 1, "Odandaki yatakta uyu", day > 1);

        // 2. Gün
        bool pumpkinsHarvested = gm.hasReceivedDeliveryQuestDay2 || pumpkins >= pumpkinGoal;
        Add(list, 2, $"Olgunlaşan balkabaklarını hasat et ({(pumpkinsHarvested ? pumpkinGoal : Mathf.Min(pumpkinGoal, pumpkins))}/{pumpkinGoal})", pumpkinsHarvested);
        Add(list, 2, "Bekçiye balkabaklarını göster", gm.hasReceivedDeliveryQuestDay2);
        Add(list, 2, "Balkabaklarını kasabadaki Anneye götür", gm.hasDeliveredPumpkins);
        int wheatReady = Mathf.Min(wheatGoal, gm.CountPreparedCrops(CropType.Wheat) + wheat);
        Add(list, 2, $"Yarın için buğday ek ve sula ({(day > 2 ? wheatGoal : wheatReady)}/{wheatGoal})", day > 2 || wheatReady >= wheatGoal);

        // 3. Gün
        bool wheatHarvested = gm.hasReceivedWheatQuestDay3 || wheat >= wheatGoal;
        Add(list, 3, $"Buğdayları hasat et ({(wheatHarvested ? wheatGoal : Mathf.Min(wheatGoal, wheat))}/{wheatGoal})", wheatHarvested);
        Add(list, 3, "Bekçiye buğdayları göster", gm.hasReceivedWheatQuestDay3);
        Add(list, 3, "Un için tartışanlara buğdayı götür", gm.hasResolvedFlourArgument);
        int cornReady = Mathf.Min(cornGoal, gm.CountPreparedCrops(CropType.Corn) + corn);
        Add(list, 3, $"Yarın için mısır ek ve sula ({(day > 3 ? cornGoal : cornReady)}/{cornGoal})", day > 3 || cornReady >= cornGoal);

        // 4. Gün
        bool cornHarvested = gm.hasStartedCarnival || corn >= cornGoal;
        Add(list, 4, $"Mısırları hasat et ({(cornHarvested ? cornGoal : Mathf.Min(cornGoal, corn))}/{cornGoal})", cornHarvested);
        Add(list, 4, "Mısırları karnavala götür", gm.hasStartedCarnival);

        // Durumları güne göre belirle: geçmiş günün yapılmamışı kaçırılmış, bugünün ilk açığı aktif
        bool currentAssigned = false;
        for (int i = 0; i < list.Count; i++)
        {
            Entry e = list[i];
            if (e.state == EntryState.Done) continue;
            if (e.day < day) e.state = EntryState.Missed;
            else if (e.day == day && !currentAssigned) { e.state = EntryState.Current; currentAssigned = true; }
            else e.state = EntryState.Pending;
            list[i] = e;
        }
        return list;
    }

    static void Add(List<Entry> list, int day, string text, bool done)
    {
        list.Add(new Entry { day = day, text = text, state = done ? EntryState.Done : EntryState.Pending });
    }

    // ---------------------------------------------------------------- Yan görevler

    static bool WeedsQuestUnlocked(GameManager gm) => gm.hasTalkedToKeeperDay1 || gm.currentDay > 1;
    static bool FencesQuestUnlocked(GameManager gm) => gm.currentDay >= 2;
    static bool VillagersQuestUnlocked(GameManager gm) => gm.currentDay >= 2; // 1. gün kasaba sisli ve boş

    public static List<SideQuest> GetSideQuests()
    {
        var list = new List<SideQuest>();
        GameManager gm = GameManager.Instance;
        if (gm == null) return list;

        bool weedsUnlocked = WeedsQuestUnlocked(gm);
        bool fencesUnlocked = FencesQuestUnlocked(gm);

        int weedTarget = IslandEnvironmentSetup.TotalWeeds;
        int cleared = gm.clearedWeedIDs != null ? gm.clearedWeedIDs.Count : 0;
        list.Add(new SideQuest
        {
            id = "weeds",
            title = "Kuru Otları Temizle",
            shortTitle = "Kuru otlar",
            description = "Kuru otları tırpanla biç [4]. Çıkan dallar çitleri onarmaya yarar.",
            reward = $"Ödül: her türden +{WeedRewardSeedsPerType} tohum",
            lockedHint = "Önce Fener Bekçisi ile konuş.",
            progress = gm.weedQuestDone ? weedTarget : Mathf.Min(cleared, weedTarget),
            target = weedTarget,
            unlocked = weedsUnlocked,
            done = gm.weedQuestDone
        });

        int fenceTarget = IslandEnvironmentSetup.TotalFences;
        list.Add(new SideQuest
        {
            id = "fences",
            title = "Çitleri Onar",
            shortTitle = "Kırık çitler",
            description = $"Kırık çitlerin yanında [E]'ye basılı tut. Her çit {IslandEnvironmentSetup.MaterialsPerFence} malzeme ister (elinde: {gm.repairMaterials}).",
            reward = $"Ödül: her türden +{FenceRewardSeedsPerType} tohum",
            lockedHint = "2. günde açılır.",
            progress = gm.fenceQuestDone ? fenceTarget : IslandEnvironmentSetup.CountRepairedFences(gm),
            target = fenceTarget,
            unlocked = fencesUnlocked,
            done = gm.fenceQuestDone
        });

        list.Add(new SideQuest
        {
            id = "animals",
            title = "Hayvanlarla Tanış",
            shortTitle = "Çiftlik hayvanları",
            description = "Ahırın yanındaki ineği ve kuzuyu sev [E].",
            reward = $"Ödül: her türden +{AnimalRewardSeedsPerType} tohum",
            lockedHint = "Önce Fener Bekçisi ile konuş.",
            progress = gm.animalQuestDone ? AnimalTarget : Mathf.Min(gm.pettedAnimals.Count, AnimalTarget),
            target = AnimalTarget,
            unlocked = weedsUnlocked,
            done = gm.animalQuestDone
        });

        list.Add(new SideQuest
        {
            id = "villagers",
            title = "Kasabalılarla Tanış",
            shortTitle = "Kasabalılar",
            description = $"Kasabada {VillagerTarget} farklı kasabalıyla konuş [E].",
            reward = $"Ödül: her türden +{VillagerRewardSeedsPerType} tohum",
            lockedHint = "2. günde açılır.",
            progress = gm.villagerQuestDone ? VillagerTarget : Mathf.Min(gm.metVillagers.Count, VillagerTarget),
            target = VillagerTarget,
            unlocked = VillagersQuestUnlocked(gm),
            done = gm.villagerQuestDone
        });

        bool pettedToday = !CanPetCatToday();
        list.Add(new SideQuest
        {
            id = "cat",
            title = "Kara Kedi'yi Sev",
            shortTitle = "Kara Kedi'yi sev",
            description = "Çiftlikte dolaşan üç bacaklı kara kediyi bugün bir kez sev [E].",
            reward = "Günlük etkileşim",
            lockedHint = "Önce Fener Bekçisi ile konuş.",
            progress = pettedToday ? 1 : 0,
            target = 1,
            unlocked = weedsUnlocked,
            done = pettedToday
        });

        return list;
    }

    // Ödülleri ver (QuestJournalUI düzenli olarak çağırır)
    public static void CheckSideQuests()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null) return;

        if (WeedsQuestUnlocked(gm) && !gm.weedQuestDone)
        {
            int cleared = gm.clearedWeedIDs != null ? gm.clearedWeedIDs.Count : 0;
            if (cleared >= IslandEnvironmentSetup.TotalWeeds)
            {
                gm.weedQuestDone = true;
                foreach (CropType t in CropUtility.AllCrops) gm.AddSeeds(t, WeedRewardSeedsPerType);
                CozyHUDManager.CelebrateQuest($"Kuru otlar temizlendi  ·  her türden +{WeedRewardSeedsPerType} tohum", CropType.None);
            }
        }

        if (FencesQuestUnlocked(gm) && !gm.fenceQuestDone && IslandEnvironmentSetup.CountRepairedFences(gm) >= IslandEnvironmentSetup.TotalFences)
        {
            gm.fenceQuestDone = true;
            foreach (CropType t in CropUtility.AllCrops) gm.AddSeeds(t, FenceRewardSeedsPerType);
            CozyHUDManager.CelebrateQuest($"Çitler onarıldı  ·  her türden +{FenceRewardSeedsPerType} tohum", CropType.None);
        }

        // Kutlama konuşmanın üstüne binmesin
        if (NPCDialogue.isDialogueActive) return;

        if (WeedsQuestUnlocked(gm) && !gm.animalQuestDone && gm.pettedAnimals.Count >= AnimalTarget)
        {
            gm.animalQuestDone = true;
            foreach (CropType t in CropUtility.AllCrops) gm.AddSeeds(t, AnimalRewardSeedsPerType);
            CozyHUDManager.CelebrateQuest($"Çiftlik hayvanları sana alıştı  ·  her türden +{AnimalRewardSeedsPerType} tohum", CropType.None);
        }

        if (VillagersQuestUnlocked(gm) && !gm.villagerQuestDone && gm.metVillagers.Count >= VillagerTarget)
        {
            gm.villagerQuestDone = true;
            foreach (CropType t in CropUtility.AllCrops) gm.AddSeeds(t, VillagerRewardSeedsPerType);
            CozyHUDManager.CelebrateQuest($"Kasabalılarla tanıştın  ·  her türden +{VillagerRewardSeedsPerType} tohum", CropType.None);
        }
    }

    public static void OnVillagerMet(string id) => Remember(GameManager.Instance != null ? GameManager.Instance.metVillagers : null, id);
    public static void OnAnimalPetted(string id) => Remember(GameManager.Instance != null ? GameManager.Instance.pettedAnimals : null, id);
    public static bool IsAnimalPetted(string id) => GameManager.Instance != null && GameManager.Instance.pettedAnimals.Contains(id);

    static void Remember(List<string> list, string id)
    {
        if (list != null && !list.Contains(id)) list.Add(id);
    }

    // Kara kedi günde bir kez sevilebilir
    public static bool CanPetCatToday()
    {
        GameManager gm = GameManager.Instance;
        return gm == null || gm.lastCatPetDay != gm.currentDay;
    }

    // Kedi sevildiğinde çağrılır: günü işaretler ve o güne ait satırları döner
    public static string[] OnCatPetted()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null) return null;
        gm.lastCatPetDay = gm.currentDay;

        switch (gm.currentDay)
        {
            case 1:
                return new[]
                {
                    "<i>(Üç bacaklı kara kedi önce temkinle geri çekilir, sonra burnunu eline dokundurur.)</i>",
                    "<b>Ölüm:</b>\n\n— Korkma. Senin için gelmedim."
                };
            case 2:
                return new[]
                {
                    "<i>(Kedi bu sefer kendisi yaklaşır ve mırlamaya başlar.)</i>",
                    "<b>Ölüm:</b>\n\n— Dün de buradaydın. Ben de."
                };
            case 3:
                return new[]
                {
                    "<i>(Kedi aksayarak koşup gelir, bacaklarına sürtünür.)</i>",
                    "<b>Ölüm:</b>\n\n— Hâlâ buradasın, küçük şey."
                };
            default:
                return new[]
                {
                    "<i>(Kedi kucağına atlar ve mırlayarak kıvrılır.)</i>",
                    "<b>Ölüm:</b>\n\n— Demek ölüm bile bir dost bulabiliyormuş."
                };
        }
    }
}
