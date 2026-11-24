using NUnit.Framework;
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.GraphicsBuffer;
using UnityEngine.Pool;
using Unity.Collections.Tests.CoreCLR.TestJobs;

public class HealthBarSystem : MonoBehaviour
{
    [Serializable]
    public class Entry
    {
        public Unit target;
        [NonSerialized] public RectTransform healthBar;
        [NonSerialized] public HealthBarView healthView;
        [NonSerialized] public RectTransform cooldownBar;
        [NonSerialized] public CooldownBarView cooldownView;
        [NonSerialized] public Action<Unit> onDied;
    }
    public List<Entry> entries;
    [SerializeField] Camera cam;
    [SerializeField] RectTransform canvasTransform;
    [SerializeField] RectTransform healthBarPrefab;
    [SerializeField] RectTransform cooldownBarPrefab;

    [SerializeField] private float yOffset = 80;
    [SerializeField] private float baseWidth = 200; // zero hp at 200
    [SerializeField] private Vector2 bottomBarPivot = new Vector2(0.5f, 1);

    private ObjectPool<RectTransform> pool;

    void Awake()
    {
        pool = new ObjectPool<RectTransform>(
            createFunc: () => Instantiate(healthBarPrefab, canvasTransform, false),
            actionOnGet: bar => bar.gameObject.SetActive(true),
            actionOnRelease: bar => bar.gameObject.SetActive(false),
            actionOnDestroy: bar => Destroy(bar.gameObject),
            collectionCheck: true, defaultCapacity: 16, maxSize: 256);
    }

    void Start()
    {
        foreach (var e in entries)
            AddEntryRuntime(e);
    }

    private void AddEntryRuntime(Entry e)
    {
        e.healthBar = pool.Get();
        e.healthView = e.healthBar.GetComponent<HealthBarView>();
        e.healthView.Bind(e.target.Status);          // Bind refreshes immediately, so a reused bar never shows stale health

        BindAbilities(e);

        e.onDied = _ => RemoveEntry(e);
        e.target.Status.OnDied += e.onDied;

        e.target.Status.SpawnTrigger();
    }
    // call this method when spawning new unit
    public void AddEntry(Entry e)
    {
        AddEntryRuntime(e);
        entries.Add(e);
    }
    void BindAbilities(Entry e)
    {
        e.cooldownBar = Instantiate(cooldownBarPrefab, canvasTransform, false);
        e.cooldownView = e.cooldownBar.GetComponent<CooldownBarView>();
        e.cooldownView.Bind(e.target.Loadout);

        e.cooldownBar.pivot = bottomBarPivot;
    }
    // TODO: for non-disposable units, add entry to "Inactive" instead of remove 
    void RemoveEntry(Entry e)
    {
        if (e.healthBar == null) return;             // already removed: prevents a double release

        if (e.target != null) e.target.Status.OnDied -= e.onDied;
        e.healthView.Unbind();                       // drop the status subscription before pooling
        pool.Release(e.healthBar);

        e.cooldownView.Clear();
        e.cooldownBar.gameObject.SetActive(false);

        e.healthBar = null;
        e.healthView = null;
        e.cooldownBar = null;
        e.cooldownView = null;

        entries.Remove(e);
    }
    void LateUpdate()
    {
        foreach (var e in entries)
        {
            // Destroyed unit: hide its bar (Unity's == null also catches destroyed objects)
            if (e.target == null)
            {
                e.healthBar.gameObject.SetActive(false);
                e.cooldownBar.gameObject.SetActive(false);
                e.cooldownView.gameObject.SetActive(false);
                continue;
            }

            Vector3 p = cam.WorldToScreenPoint(e.target.transform.position);
            bool visible = p.z > 0f;

            if (e.healthBar.gameObject.activeSelf != visible)
                e.healthBar.gameObject.SetActive(visible);

            if (visible)
                e.healthBar.position = new Vector3(p.x, p.y + yOffset, 0f);

            if (e.cooldownBar.gameObject.activeSelf != visible)
                e.cooldownBar.gameObject.SetActive(visible);

            if (visible)
                e.cooldownBar.position = new Vector3(p.x, p.y + yOffset, 0f);

        }
    }

}
