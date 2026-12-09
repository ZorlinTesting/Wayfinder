using System.Collections.Generic;
using Unity.VisualScripting;
using UnityEngine;

public class CooldownBarView : MonoBehaviour
{
    [SerializeField] private CooldownIconView slotIconPrefab;
    [SerializeField] private Vector2 iconSize = new Vector2 (50f, 50f);
    [SerializeField] float spacing = 1f;     // gap between icons, in pixels
    [SerializeField] private Color unavailableTint = new Color(0.4f, 0.4f, 0.4f, 1f);

    public readonly List<CooldownIconView> icons = new();

    public void Bind(Loadout loadout, Unit owner)
    {
        Clear();

        int n = loadout.SlotCount;
        for (int i = 0; i < n; i++)
        {
            var icon = Instantiate(slotIconPrefab, transform, false);
            var parentRT = (RectTransform)transform;
            var rt = (RectTransform)icon.transform;

            rt.anchorMin = rt.anchorMax = new Vector2(0f, 0.5f);   // left edge, vertically centered
            rt.pivot = new Vector2(0f, 0.5f);                      // icon's left edge sits on the anchor
            rt.sizeDelta = iconSize;
            rt.anchoredPosition = new Vector2(i * (iconSize.x + spacing), 0f);

            icon.Bind(loadout, i, owner, unavailableTint);
            icons.Add(icon);
        }

    }

    public void Clear()
    {
        foreach (var v in icons) { v.Unbind(); Destroy(v.gameObject); }
        icons.Clear();
    }

}
