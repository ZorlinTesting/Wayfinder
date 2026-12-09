using Unity.VisualScripting;
using UnityEngine;

public class AbilityTooltipView : MonoBehaviour
{
    [SerializeField] TMPro.TMP_Text title, body;
    [SerializeField] CanvasGroup group;

    void OnEnable()
    {
        CooldownIconHover.HoverEntered += Show;
        CooldownIconHover.HoverExited += Hide;
        Hide();
    }
    void OnDisable()
    {
        CooldownIconHover.HoverEntered -= Show;
        CooldownIconHover.HoverExited -= Hide;
    }

    void Show(AbilityDefinition a, RectTransform _)
    {
        title.text = a.displayName;
        body.text = a.description;
        group.alpha = 1f;
    }
    void Hide() => group.alpha = 0f;
}