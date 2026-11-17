using NUnit.Framework;
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.GraphicsBuffer;

public class HealthBarSystem : MonoBehaviour
{
    [Serializable]
    public class Entry
    {
        public Unit target;
        [NonSerialized] public RectTransform bar;
    }
    public List<Entry> entries;
    [SerializeField] Camera cam;
    [SerializeField] RectTransform canvasTransform;
    [SerializeField] RectTransform barPrefab;

    [SerializeField] private float yOffset = 80;
    [SerializeField] private float baseWidth = 200; // zero hp at 200


    void Start()
    {
        foreach (var e in entries)
        {
            e.bar = Instantiate(barPrefab, canvasTransform, false);
            e.target.Status.OnDied += RemoveEntry;
            e.bar.GetComponent<HealthBarView>().Bind(e.target.Status);
        }
    }
    void RemoveEntry(Unit killer)
    {
        // unfinished
    }
    void LateUpdate()
    {
        foreach (var e in entries)
        {
            // Destroyed unit: hide its bar (Unity's == null also catches destroyed objects)
            if (e.target == null) { e.bar.gameObject.SetActive(false); continue; }

            Vector3 p = cam.WorldToScreenPoint(e.target.transform.position);
            bool visible = p.z > 0f;

            if (e.bar.gameObject.activeSelf != visible)
                e.bar.gameObject.SetActive(visible);

            if (visible)
                e.bar.position = new Vector3(p.x, p.y + yOffset, 0f);
        }
    }

}
