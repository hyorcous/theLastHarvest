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
        public int progress;
        public int target;
        public bool unlocked;
        public bool done;
    }

    public const int CatFriendshipTarget = 3;
    public const int MaxWeedTarget = 5;
    public const int WeedRewardSeedsPerType = 2;

    private static readonly HashSet<string> knownWeedIds = new HashSet<string>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        knownWeedIds.Clear();
    }

    // ---------------------------------------------------------------- Ana hikâye

    public static List<Entry> GetMainEntries()
    {
        var list = new List<Entry>();
        GameManager gm = GameManager.Instance;
        if (gm == null) return list;

        int day = gm.currentDay;
        int n = GameManager.CropGoalAmount;

        int pumpkins = gm.GetCropCount(CropType.Pumpkin);
        int wheat = gm.GetCropCount(CropType.Wheat);
        int corn = gm.GetCropCount(CropType.Corn);

        // 1. Gün
        Add(list, 1, "Eski Fener Bekçisi ile konuş", gm.hasTalkedToKeeperDay1);
        int pumpkinReady = Mathf.Min(n, gm.CountPreparedCrops(CropType.Pumpkin) + pumpkins);
        Add(list, 1, $"Tarlaya balkabağı ek ve sula ({(day > 1 ? n : pumpkinReady)}/{n})", day > 1 || pumpkinReady >= n);
        Add(list, 1, "Akşam odandaki yatakta uyu", day > 1);

        // 2. Gün
        bool pumpkinsHarvested = gm.hasReceivedDeliveryQuestDay2 || pumpkins >= n;
        Add(list, 2, $"Olgunlaşan balkabaklarını hasat et ({(pumpkinsHarvested ? n : Mathf.Min(n, pumpkins))}/{n})", pumpkinsHarvested);
        Add(list, 2, "Bekçiye balkabaklarını göster", gm.hasReceivedDeliveryQuestDay2);
        Add(list, 2, "Balkabaklarını kasabadaki Anneye götür", gm.hasDeliveredPumpkins);
        int wheatReady = Mathf.Min(n, gm.CountPreparedCrops(CropType.Wheat) + wheat);
        Add(list, 2, $"Yarın için buğday ek ve sula ({(day > 2 ? n : wheatReady)}/{n})", day > 2 || wheatReady >= n);

        // 3. Gün
        bool wheatHarvested = gm.hasReceivedWheatQuestDay3 || wheat >= n;
        Add(list, 3, $"Buğdayları hasat et ({(wheatHarvested ? n : Mathf.Min(n, wheat))}/{n})", wheatHarvested);
        Add(list, 3, "Bekçiye buğdayları göster", gm.hasReceivedWheatQuestDay3);
        Add(list, 3, "Un için tartışanlara buğdayı götür", gm.hasResolvedFlourArgument);
        int cornReady = Mathf.Min(n, gm.CountPreparedCrops(CropType.Corn) + corn);
        Add(list, 3, $"Yarın için mısır ek ve sula ({(day > 3 ? n : cornReady)}/{n})", day > 3 || cornReady >= n);

        // 4. Gün
        bool cornHarvested = gm.hasStartedCarnival || corn >= n;
        Add(list, 4, $"Mısırları hasat et ({(cornHarvested ? n : Mathf.Min(n, corn))}/{n})", cornHarvested);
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

    public static void RegisterWeed(string id)
    {
        if (!string.IsNullOrEmpty(id)) knownWeedIds.Add(id);
    }

    static int WeedTarget(GameManager gm)
    {
        var all = new HashSet<string>(knownWeedIds);
        if (gm.clearedWeedIDs != null) all.UnionWith(gm.clearedWeedIDs);
        return all.Count > 0 ? Mathf.Clamp(all.Count, 1, MaxWeedTarget) : MaxWeedTarget;
    }

    static bool SideQuestsUnlocked(GameManager gm) => gm.hasTalkedToKeeperDay1 || gm.currentDay > 1;

    public static List<SideQuest> GetSideQuests()
    {
        var list = new List<SideQuest>();
        GameManager gm = GameManager.Instance;
        if (gm == null) return list;
        bool unlocked = SideQuestsUnlocked(gm);

        int weedTarget = WeedTarget(gm);
        int cleared = gm.clearedWeedIDs != null ? gm.clearedWeedIDs.Count : 0;
        list.Add(new SideQuest
        {
            id = "weeds",
            title = "Kuru Otları Temizle",
            shortTitle = "Kuru otlar",
            description = "Çiftliği saran kuru otları tırpanla biç [4]. Toprak biraz nefes alsın.",
            reward = $"Ödül: her türden +{WeedRewardSeedsPerType} tohum",
            progress = Mathf.Min(cleared, weedTarget),
            target = weedTarget,
            unlocked = unlocked,
            done = gm.weedQuestDone
        });

        list.Add(new SideQuest
        {
            id = "cat",
            title = "Üç Bacaklı Kara Kedi",
            shortTitle = "Kara kedi",
            description = "Çiftlikte dolaşan kediyi her gün bir kez sev [E]. Belki sana alışır.",
            reward = "Ödül: yeni bir dost",
            progress = Mathf.Min(gm.catFriendship, CatFriendshipTarget),
            target = CatFriendshipTarget,
            unlocked = unlocked,
            done = gm.catQuestDone
        });
        return list;
    }

    // Ödülleri ver (QuestJournalUI düzenli olarak çağırır)
    public static void CheckSideQuests()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null || !SideQuestsUnlocked(gm)) return;

        if (!gm.weedQuestDone)
        {
            int cleared = gm.clearedWeedIDs != null ? gm.clearedWeedIDs.Count : 0;
            if (knownWeedIds.Count > 0 && cleared >= WeedTarget(gm))
            {
                gm.weedQuestDone = true;
                foreach (CropType t in CropUtility.AllCrops) gm.AddSeeds(t, WeedRewardSeedsPerType);
                CozyHUDManager.CelebrateQuest($"Kuru otlar temizlendi  ·  her türden +{WeedRewardSeedsPerType} tohum", CropType.None);
            }
        }

        if (!gm.catQuestDone && gm.catFriendship >= CatFriendshipTarget)
        {
            gm.catQuestDone = true;
            CozyHUDManager.CelebrateQuest("Kara kedi artık senin dostun", CropType.None);
        }
    }

    // Kedi sevildiğinde çağrılır: dostluğu (günde bir kez) artırır ve o ana uygun satırları döner
    public static string[] OnCatPetted()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null) return null;

        bool newDay = gm.lastCatPetDay != gm.currentDay;
        if (!newDay)
        {
            return new[]
            {
                "<i>(Kedi tembelce gerinip gözlerini kırpıştırır. Bugün yeterince sevildi.)</i>"
            };
        }

        gm.lastCatPetDay = gm.currentDay;
        if (gm.catFriendship >= CatFriendshipTarget)
        {
            return new[]
            {
                "<i>(Kedi seni görünce aksayarak koşup gelir, bacaklarına sürtünür.)</i>",
                "<b>Ölüm:</b>\n\n— Merhaba, küçük dostum."
            };
        }

        gm.catFriendship++;
        switch (gm.catFriendship)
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
            default:
                return new[]
                {
                    "<i>(Kedi kucağına atlar ve mırlayarak kıvrılır.)</i>",
                    "<b>Ölüm:</b>\n\n— Demek ölüm bile bir dost bulabiliyormuş."
                };
        }
    }
}
