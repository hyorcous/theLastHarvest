using UnityEngine;
using UnityEngine.SceneManagement;

public class SceneDoor : MonoBehaviour
{
    private static string nextSpawnID = "";

    [Header("Hedef Sahne Ayarlarý")]
    [Tooltip("Build Settings'teki sahne adýyla birebir ayný olmalý")]
    public string targetSceneName;
    [Tooltip("Gidilen sahnede karakterin doðacaðý kapýnýn Door ID'si")]
    public string targetSpawnID;

    [Header("Bu Kapýnýn Ayarlarý")]
    [Tooltip("Baþka sahneden bu kapýya gelindiðinde kullanýlacak kimlik")]
    public string doorID;
    [Tooltip("Karakter bu kapýdan sahneye girdiðinde doðacaðý nokta (Trigger dýþýnda olmalý)")]
    public Transform spawnPoint;

    [Header("Etkileþim")]
    [Tooltip("Kapalýysa yürüyünce otomatik geçer, açýksa E tuþu ister")]
    public bool requireKeyPress = false;

    private bool playerInRange = false;

    void Start()
    {
        if (!string.IsNullOrEmpty(nextSpawnID) && nextSpawnID == doorID)
        {
            GameObject player = FindPlayer();
            if (player != null && spawnPoint != null)
            {
                player.transform.position = spawnPoint.position;
                player.transform.rotation = spawnPoint.rotation;
            }
            nextSpawnID = "";
        }
    }

    void Update()
    {
        if (NPCDialogue.isDialogueActive) return;

        if (requireKeyPress && playerInRange && Input.GetKeyDown(KeyCode.E))
        {
            GoToScene();
        }
    }

    void OnTriggerEnter(Collider other)
    {
        if (!IsPlayer(other)) return;

        playerInRange = true;

        if (!requireKeyPress && !NPCDialogue.isDialogueActive)
        {
            GoToScene();
        }
    }

    void OnTriggerExit(Collider other)
    {
        if (IsPlayer(other))
        {
            playerInRange = false;
        }
    }

    void GoToScene()
    {
        NPCDialogue.isDialogueActive = false;
        if (string.IsNullOrEmpty(targetSceneName))
        {
            Debug.LogWarning("Target Scene Name boþ býrakýlmýþ!");
            return;
        }

        nextSpawnID = targetSpawnID;
        SceneManager.LoadScene(targetSceneName);
    }

    bool IsPlayer(Collider other)
    {
        return other.CompareTag("Player") || other.gameObject.name == "Mobile_FreeSample_male_1";
    }

    GameObject FindPlayer()
    {
        GameObject player = GameObject.FindWithTag("Player");
        if (player == null) player = GameObject.Find("Mobile_FreeSample_male_1");
        return player;
    }
}