using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Üzerine gelince hafifçe büyüyen buton
public class CozyMenuHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    public Text label;

    private Button button;
    private bool isHovered = false;

    void Awake()
    {
        button = GetComponent<Button>();
    }

    void OnDisable()
    {
        isHovered = false;
        transform.localScale = Vector3.one;
    }

    public void OnPointerEnter(PointerEventData eventData) => isHovered = true;
    public void OnPointerExit(PointerEventData eventData) => isHovered = false;

    void Update()
    {
        bool usable = button == null || button.interactable;
        float target = isHovered && usable ? 1.04f : 1f;
        transform.localScale = Vector3.one * Mathf.MoveTowards(transform.localScale.x, target, Time.unscaledDeltaTime * 0.5f);

        if (label != null)
            label.color = usable ? CozyMenuTheme.InkColor : CozyMenuTheme.DisabledLabelColor;
    }
}
