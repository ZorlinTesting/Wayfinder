using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;
public class Projectile
{
    public ProjectileDefinition def;          // shared, read-only
    public Vector3 prevPos, pos, dir;         // runtime
    public float remainingRange;              // runtime
    public int team; public object owner;     // per-cast
    public GameObject visual;
    public bool Friendly => def.targetUnit == ProjectileUnitTarget.Friend;
    public bool Pierce => def.collisionType == ProjectileCollisionType.Pierce;
    public float Speed => def.projectileSpeed;
    public float Radius => def.projectileWidth * 0.5f;
    public float HalfLength => def.projectileLength * 0.5f;

    // TODO: add speed multiplier to projectile class to allow for acceleration
    // TODO: add radius multiplier to projectile class to allow for resizing

    public void Reset() { def = null; visual = null; owner = null; remainingRange = 0f; }

}

public class ProjectileSystem : MonoBehaviour
{
    readonly List<Projectile> active = new();
    private ObjectPool<Projectile> projectilePool;
    readonly Dictionary<GameObject, ObjectPool<GameObject>> visualPools = new();
    const float StartMargin = 0.05f;
    public static Vector3 GetStartPoint(Vector3 casterPos, Vector3 dir, float casterRadius)
        => casterPos + dir * (casterRadius + StartMargin);
    void Awake()
    {
        projectilePool = new ObjectPool<Projectile>(
            createFunc: () => new Projectile(),
            actionOnGet: null,
            actionOnRelease: p => p.Reset(),
            actionOnDestroy: null,
            collectionCheck: true,
            defaultCapacity: 16,
            maxSize: 256);

    }
    [SerializeField] LayerMask hitMask;      // units + walls

    // stores an array of all hits by a sphereCast
    readonly RaycastHit[] hits = new RaycastHit[16];

    void FixedUpdate()
    {
        float dt = Time.fixedDeltaTime;

        // for each projectile in active list
        for (int i = active.Count - 1; i >= 0; i--)
        {
            var p = active[i];
            float step = Mathf.Min(p.Speed * dt, p.remainingRange);
            p.prevPos = p.pos;

            // sweep from the leading sphere so its front coincides with the visual's front
            Vector3 sweepOrigin = p.pos + p.dir * (p.HalfLength - p.Radius);

            bool dead = false;

            // check for collision in the next step
            int n = Physics.SphereCastNonAlloc(
                origin: sweepOrigin, 
                radius: p.Radius,
                direction: p.dir, 
                results: hits,
                maxDistance: step,
                layerMask: hitMask);
            if (n > 0)
            {
                SortByDistance(hits, n);

                // for all hit objects
                for (int h = 0; h < n; h++)
                {
                    //Debug.Log($"HIT: {hits[h].collider.gameObject.GetComponent<Unit>()}");

                    // filters owner/team, applies damage
                    if (!TryHit(p, hits[h])) continue;
                    if (!p.Pierce)
                    {
                        // kill projectile on collide
                        p.pos += p.dir * hits[h].distance; // stop with leading edge at the contact point
                        dead = true;    
                        break;
                    }
                }
            }

            if (!dead)
            {
                p.pos += p.dir * step;
                p.remainingRange -= step;

                // kill projectile on max range
                dead = p.remainingRange <= 0f;
            }
            if (dead) Despawn(i);
        }
    }

    void Update() // visuals, interpolated between fixed ticks
    {
        float a = Mathf.Clamp01((Time.time - Time.fixedTime) / Time.fixedDeltaTime);
        foreach (var p in active)
            p.visual.transform.SetPositionAndRotation(
                Vector3.Lerp(p.prevPos, p.pos, a), Quaternion.LookRotation(p.dir));
    }
    public void Spawn(ProjectileDefinition def, Vector3 origin, Vector3 target, float casterRadius, Unit owner)
    {
        Vector3 flat = new(target.x - origin.x, 0f, target.z - origin.z);
        if (flat.sqrMagnitude < 1e-6f) return;

        var p = projectilePool.Get();
        p.def = def;
        p.dir = flat.normalized;
        p.remainingRange = def.projectileRange;       // clamped variant: Min(dist, range)

        //p.pos = p.prevPos = origin + p.dir * (p.radius + 0.05f);
        //p.pos = p.prevPos = origin + p.dir * (casterRadius + p.Radius);     // 16-10-2026 added casterRadius, removed hardcoded offset

        // leading edge begins at the indicator start; body extends back toward the caster
        Vector3 start = GetStartPoint(origin, p.dir, casterRadius);
        p.pos = p.prevPos = start - p.dir * p.HalfLength;

        p.team = owner.Team; p.owner = owner;
        p.visual = GetVisualPool(def.projectilePrefab).Get();
        p.visual.transform.SetPositionAndRotation(p.pos, Quaternion.LookRotation(p.dir));
        active.Add(p);
    }
    void Despawn(int index)
    {
        var p = active[index];
        GetVisualPool(p.def.projectilePrefab).Release(p.visual);
        active.RemoveAt(index);          // swap-remove if order doesn't matter
        projectilePool.Release(p);
    }
    ObjectPool<GameObject> GetVisualPool(GameObject prefab)
    {
        if (!visualPools.TryGetValue(prefab, out var pool))
        {
            pool = new ObjectPool<GameObject>(
                () => Instantiate(prefab, transform),
                go => go.SetActive(true),
                go => go.SetActive(false),
                go => DestroyImmediate(go),
                true, 16, 256);
            visualPools[prefab] = pool;
        }
        return pool;
    }

    bool TryHit(Projectile p, RaycastHit hit)
    {
        // checks the collider's own object, then each parent
        Unit target = hit.collider.GetComponentInParent<Unit>();
        if (target == null) return false;          // not a unit: ignore

        bool sameTeam = target.Team == p.team;

        if (p.Friendly)
        {
            if (!sameTeam) return false;               // heals/buffs skip enemies
                                                       // if friendly shots should not affect the caster: if (target == p.owner) return false;
        }
        else
        {
            if (sameTeam) return false;                // damage skips allies (owner is on the same team)
        }

        // TODO: apply damage, e.g. target.TakeDamage(...)
        return true;
    }

    static void SortByDistance(RaycastHit[] a, int n)
    {
        for (int i = 1; i < n; i++)
        {
            RaycastHit key = a[i];
            int j = i - 1;
            while (j >= 0 && a[j].distance > key.distance)
            {
                a[j + 1] = a[j];
                j--;
            }
            a[j + 1] = key;
        }
    }
}
