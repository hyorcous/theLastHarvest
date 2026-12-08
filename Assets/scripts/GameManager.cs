using UnityEngine;

public class GameManager : MonoBehaviour
{
    public static GameManager Instance;

    [Header("Genel İlerleme")]
    public int currentDay = 1;
    public float timeOfDay = 0.25f; // Sabah 06:00
    public int harvestedCrops = 0;

    [Header("Hikaye Aşamaları (Plot 1 - 4)")]
    public bool hasTalkedToKeeperDay1 = false;  // 1. Gün giriş diyaloğu bitti mi?
    public bool hasDeliveredPumpkins = false;   // 2. Gün balkabakları anneye verildi mi?
    public bool hasGuidedGirlSpirit = false;    // 3. Gün kızın ruhu uğurlandı mı?
    public bool hasStartedCarnival = false;     // 4. Gün mısırlar restorana verildi mi?

    void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject); // Sahne değişse de bu obje silinmez
        }
        else
        {
            Destroy(gameObject); // Sahneye geri dönülünce kopya oluşmasını engeller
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
}