using System.Collections.Generic;
using Unity.VisualScripting;
using UnityEngine;

public class CooldownBarView : MonoBehaviour
{
    [SerializeField] private CooldownIconView slotIconPrefab;
    [SerializeField] private Vector2 iconSize = new Vector2 (50f, 50f);
    public readonly List<CooldownIconView> icons = new();

    public void Bind(Loadout loadout)
    {
        Clear();

        int n = loadout.SlotCount;
        for (int i = 0; i < n; i++)
        {
            var icon = Instantiate(slotIconPrefab, transform, false);
            var parentRT = (RectTransform)transform;
            var rt = (RectTransform)icon.transform;

            float t = (i + 0.5f) / n;                       // center of cell i, in 0..1 across the bar
            rt.anchorMin = rt.anchorMax = new Vector2(t, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = iconSize;                        // explicit, see note below

            icon.Bind(loadout, i);
            icons.Add(icon);
        }

    }

    public void Clear()
    {
        foreach (var v in icons) { v.Unbind(); Destroy(v.gameObject); }
        icons.Clear();
    }

}
