using UnityEngine;

public class GameManager : MonoBehaviour
{
    public static GameManager Instance;

    [Header("Genel Ýlerleme")]
    public int currentDay = 1;
    public float timeOfDay = 0.25f; // Sabah 06:00
    public int harvestedCrops = 0;

    [Header("Hikaye Aþamalarý")]
    public bool hasTalkedToKeeperDay1 = false;        // 1. Gün giriþ diyaloðu bitti mi?
    public bool hasReceivedDeliveryQuestDay2 = false; // 2. Gün Bekçi kasaba görevini verdi mi?
    public bool hasDeliveredPumpkins = false;         // 2. Gün balkabaklarý Anneye verildi mi?
    public bool hasGuidedGirlSpirit = false;          // 3. Gün kýzýn ruhu uðurlandý mý?
    public bool hasStartedCarnival = false;           // 4. Gün mýsýrlar restorana verildi mi?

    void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
        }
    }

    public void NextDay()
    {
        currentDay++;
        timeOfDay = 0.25f;
    }

    public void AddCrop(int amount = 1)
    {
        harvestedCrops += amount;
    }

    public bool UseCrops(int amount)
    {
        if (harvestedCrops >= amount)
        {
            harvestedCrops -= amount;
            return true;
        }
        return false;
    }

    public string GetCurrentObjective()
    {
        // 1. GÜN
        if (currentDay == 1)
        {
            if (!hasTalkedToKeeperDay1)
                return "Eski Fener Bekçisi ile konuþ.";

            return "Tarlayý çapala (1), tohum ek (2) ve sula (3).\nÝþin bitince çiftlikte dolaþýp [U] ile uyu.";
        }

        // 2. GÜN (Hasat -> Bekçi -> Kasaba / Anne)
        if (currentDay == 2)
        {
            if (!hasReceivedDeliveryQuestDay2)
            {
                if (harvestedCrops < 3)
                    return $"Olgunlaþan balkabaklarýný hasat et (4).\nHedef: {harvestedCrops} / 3";
                else
                    return "Balkabaklarýný topladýn. Çiftlik sahibinin yanýna git [E].";
            }

            if (!hasDeliveredPumpkins)
                return "Kasabaya git ve balkabaklarýný tarif edilen eve (Anneye) teslim et.";

            return "Ekinleri teslim ettin. Çiftliðe dönüp [U] ile uyu.";
        }

        // 3. GÜN
        if (currentDay == 3)
        {
            if (!hasGuidedGirlSpirit)
                return "Çiftlik iþleriyle ilgilen ve kasabadaki küçük kýzýn ruhunu uðurla.";
            return "Günü tamamladýn. Çiftliðe dönüp [U] ile uyu.";
        }

        // 4. GÜN
        if (currentDay == 4)
        {
            if (!hasStartedCarnival)
                return "Ekinleri topla ve kasabadaki restorana götür.";
            return "Tüm görevler tamamlandý!";
        }

        return "Çiftlikle ilgilen ve kasabayý keþfet.";
    }
}