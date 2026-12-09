using System;
using UnityEngine;
using UnityEngine.EventSystems;

[RequireComponent(typeof(CooldownIconView))]
public class CooldownIconHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    public static event Action<AbilityDefinition, RectTransform> HoverEntered;
    public static event Action HoverExited;

    CooldownIconView view;
    bool hovering;

    void Awake() => view = GetComponent<CooldownIconView>();

    public void OnPointerEnter(PointerEventData _)
    {
        var a = view.Ability;
        if (a == null) return;
        hovering = true;
        HoverEntered?.Invoke(a, (RectTransform)transform);
    }

    public void OnPointerExit(PointerEventData _)
    {
        hovering = false;
        HoverExited?.Invoke();
    }

    void OnDisable()      // bar hidden or pooled while hovered
    {
        if (!hovering) return;
        hovering = false;
        HoverExited?.Invoke();
    }
}