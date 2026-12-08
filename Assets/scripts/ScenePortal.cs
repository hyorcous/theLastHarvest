using UnityEngine;
using UnityEngine.SceneManagement;

public class ScenePortal : MonoBehaviour
{
    public string targetSceneName = "TownScene";
    public float interactDistance = 3f;

    private Transform playerTransform;
    private bool isPlayerNear = false;

    void Start()
    {
        GameObject player = GameObject.FindWithTag("Player");
        if (player == null) player = GameObject.Find("Mobile_FreeSample_male_1");
        if (player != null) playerTransform = player.transform;
    }

    void Update()
    {
        if (NPCDialogue.isDialogueActive || playerTransform == null) return;

        float dist = Vector3.Distance(transform.position, playerTransform.position);
        isPlayerNear = dist <= interactDistance;

        if (isPlayerNear && Input.GetKeyDown(KeyCode.E))
        {
            SceneManager.LoadScene(targetSceneName);
        }
    }

    void OnGUI()
    {
        if (!isPlayerNear || NPCDialogue.isDialogueActive) return;

        GUIStyle style = new GUIStyle(GUI.skin.box);
        style.fontSize = 16;
        style.fontStyle = FontStyle.Bold;
        style.alignment = TextAnchor.MiddleCenter;
        style.normal.textColor = Color.white;

        GUI.backgroundColor = new Color(0f, 0f, 0f, 0.8f);
        GUI.Box(new Rect((Screen.width - 260) / 2f, Screen.height - 130, 260, 38), $"[E] {targetSceneName} Sahnesine Geç", style);
    }
}