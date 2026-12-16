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
        [NonSerialized] public Action<EffectFlag, EffectFlag> onFlagsChanged;   // matches the event signature
        [NonSerialized] public bool hidden;                                      // health bar hidden by flags
    }
    public List<Entry> entries;
    Canvas canvas;
    [SerializeField] Camera cam;
    [SerializeField] RectTransform canvasTransform;
    [SerializeField] RectTransform healthBarPrefab;
    [SerializeField] RectTransform cooldownBarPrefab;

    [SerializeField] float headHeight = 2f;      // world units above the unit's origin
    [SerializeField] float pixelOffset = 0f;     // optional extra gap, in reference-resolution pixels

    [SerializeField] private float yOffset = 80;
    [SerializeField] private float baseWidth = 200; // zero hp at 200
    [SerializeField] private Vector2 bottomBarPivot = new Vector2(0.5f, 1);

    private ObjectPool<RectTransform> pool;

    void Awake()
    {
        canvas = canvasTransform.GetComponentInParent<Canvas>().rootCanvas;

        pool = new ObjectPool<RectTransform>(
            createFunc: () => Instantiate(healthBarPrefab, canvasTransform, false),
            actionOnGet: bar => { if (bar != null) bar.gameObject.SetActive(true); },
            actionOnRelease: bar => { if (bar != null) bar.gameObject.SetActive(false); },
            actionOnDestroy: bar => { if (bar != null) Destroy(bar.gameObject); },
            collectionCheck: true, defaultCapacity: 16, maxSize: 256);
    }

    RectTransform GetBar()
    {
        RectTransform bar;
        do { bar = pool.Get(); }
        while (bar == null);   // discard destroyed entries
        return bar;
    }

    void ReleaseBar(RectTransform bar)
    {
        if (bar != null) pool.Release(bar);
    }

    void OnDestroy() => pool?.Clear();
    void Start()
    {
        foreach (var e in entries)
            AddEntryRuntime(e);
    }

    private void AddEntryRuntime(Entry e)
    {
        e.healthBar = GetBar();
        e.healthView = e.healthBar.GetComponent<HealthBarView>();
        e.healthView.Bind(e.target.Status);          // Bind refreshes immediately, so a reused bar never shows stale health

        BindAbilities(e);

        e.onDied = _ => RemoveEntry(e);
        e.target.Status.OnDied += e.onDied;

        e.onFlagsChanged = (_, __) => RefreshHidden(e);
        e.target.Status.OnFlagsChanged += e.onFlagsChanged;
        RefreshHidden(e);                                    // pick up the current state, not just future changes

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
        e.cooldownView.Bind(e.target.Loadout, e.target);

        e.cooldownBar.pivot = bottomBarPivot;
    }
    // TODO: for non-disposable units, add entry to "Inactive" instead of remove 
    void RemoveEntry(Entry e)
    {
        if (e.healthBar == null) return;             // already removed: prevents a double release

        if (e.target != null)
        {
            e.target.Status.OnDied -= e.onDied;
            e.target.Status.OnFlagsChanged -= e.onFlagsChanged;
        }
        e.healthView.Unbind();                       // drop the status subscription before pooling
        ReleaseBar(e.healthBar);

        e.cooldownView.Clear();
        e.cooldownBar.gameObject.SetActive(false);

        e.healthBar = null;
        e.healthView = null;
        e.cooldownBar = null;
        e.cooldownView = null;
        entries.Remove(e);
    }
    void RefreshHidden(Entry e)
    {
        e.hidden = (e.target.Status.Flags & EffectFlag.Invulnerable) != 0;
    }
    void LateUpdate()
    {
        float scale = canvas.scaleFactor;

        for (int i = entries.Count - 1; i >= 0; i--)
        {
            var e = entries[i];

            // Unit destroyed without dying: release its bars and drop the entry
            if (e.target == null) { RemoveEntry(e); continue; }

            //Vector3 p = cam.WorldToScreenPoint(e.target.transform.position);
            Vector3 anchor = e.target.transform.position + Vector3.up * headHeight;
            Vector3 p = cam.WorldToScreenPoint(anchor);

            bool onScreen = p.z > 0f;
            bool showHealth = onScreen && !e.hidden;     // hidden by flags (Invulnerable)
            bool showCd = onScreen;                  // cooldowns stay visible while invulnerable

            SetVisible(e.healthBar, showHealth);
            SetVisible(e.cooldownBar, showCd);

            if (onScreen)
            {
                //var pos = new Vector3(p.x, p.y + yOffset, 0f);
                var pos = new Vector3(p.x, p.y + pixelOffset * scale, 0f);
                if (showHealth) e.healthBar.position = pos;
                e.cooldownBar.position = pos;
            }
        }
    }

    static void SetVisible(RectTransform rt, bool visible)
    {
        if (rt.gameObject.activeSelf != visible) rt.gameObject.SetActive(visible);
    }

}
