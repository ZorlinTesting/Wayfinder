using System;
using System.Collections.Generic;
using UnityEditor.EditorTools;
using UnityEngine;
using UnityEngine.Pool;
public class Projectile
{
    public ProjectileDefinition def;          // shared, read-only
    public Vector3 prevPos, pos, dir;         // runtime
    public float remainingRange;              // runtime
    public int team; public Unit owner;     // per-cast
    public Unit target;
    public Vector3 lastTargetPoint;
    public GameObject visual;
    public bool Friendly => def.targetUnit == ProjectileUnitTarget.Friend;
    public bool Pierce => def.collisionType == ProjectileCollisionType.Pierce;
    public float Speed => def.projectileSpeed;
    public float Radius => def.projectileWidth * 0.5f;
    public float HalfLength => def.projectileLength * 0.5f;

    // TODO: add speed multiplier to projectile class to allow for acceleration
    // TODO: add radius multiplier to projectile class to allow for resizing

    public void Reset()
    { 
        def = null; visual = null; owner = null;
        remainingRange = 0f; target = null; lastTargetPoint = Vector3.zero;
    }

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
    [SerializeField] LayerMask hitMask; // do not remove, links engine to collision & projectile system

    // stores an array of all hits by a sphereCast
    readonly RaycastHit[] hits = new RaycastHit[16];

    void FixedUpdate()
    {
        float dt = Time.fixedDeltaTime;

        // for each projectile in active list
        for (int i = active.Count - 1; i >= 0; i--)
        {

            var p = active[i];
            bool dead = false;

            switch (p.def.projectileType)
            {
                case ProjectileTargetType.Skillshot: dead = StepSkillshot(p, dt); break;
                case ProjectileTargetType.Homing: dead = StepHoming(p, dt); break;
            }

            if (dead) Despawn(i);
        }
    }

    bool StepSkillshot(Projectile p, float dt)
    {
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

                //// filters owner/team, applies damage
                //if (!TryHit(p, hits[h])) continue;

                Unit hitUnit = hits[h].collider.GetComponentInParent<Unit>();

                bool valid = hitUnit != null && hitUnit.IsTargetable;   // destroyed units compare == null

                if (valid && TargetRules.IsValid(hitUnit, p.team, p.Friendly))
                {
                    var ctx = new EffectContext
                    {
                        owner = p.owner,
                        targetUnit = hitUnit,
                        origin = p.pos,                    // where the effect occurred
                        direction = p.dir,
                        hitPoint = hitUnit.transform.position,   // no raycast hit here, so use the target's position
                        chainDepth = 0,

                        // TODO: update level → rank logic
                        abilityRank = p.owner.Status.Level
                    };
                    EffectRunner.ApplyAll(p.def.onHit, ctx);
                }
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

        return dead;
    }
    bool StepHoming(Projectile p, float dt)
    {
        p.prevPos = p.pos;

        bool valid = p.target != null && p.target.IsTargetable;   // destroyed units compare == null
        Vector3 aim = valid ? p.target.transform.position : p.lastTargetPoint;
        if (valid) p.lastTargetPoint = aim;

        Vector3 front = p.pos + p.dir * (p.HalfLength - p.Radius);
        Vector3 to = aim - front;
        float dist = to.magnitude;
        if (dist > 1e-4f) p.dir = to / dist;                      // keep old heading if on top of the target

        float contact = valid ? p.target.Radius + p.Radius : 0f;  // invalid: fly to the last point
        float gap = dist - contact;
        float step = Mathf.Min(p.Speed * dt, p.remainingRange);
        bool arrived = gap <= step;
        if (arrived) step = Mathf.Max(gap, 0f);

        p.pos += p.dir * step;
        p.remainingRange -= step;

        if (arrived)
        {
            //if (valid && TargetRules.IsValid(p.target, p.team, p.Friendly)) TargetRules.ApplyHit(p, p.target);  // revalidate team at impact
            if (valid && TargetRules.IsValid(p.target, p.team, p.Friendly))
            {
                var ctx = new EffectContext
                {
                    owner = p.owner,
                    targetUnit = p.target,
                    origin = p.pos,                    // where the effect occurred
                    direction = p.dir,
                    hitPoint = p.target.transform.position,   // no raycast hit here, so use the target's position
                    chainDepth = 0,

                    // TODO: update level → rank logic
                    abilityRank = p.owner.Status.Level
                };
                EffectRunner.ApplyAll(p.def.onHit, ctx);
            }

            return true;                                                      // hit or fizzle, either way done
        }
        return p.remainingRange <= 0f;                                        // range acts as lifetime cap
    }
    void Update() // visuals, interpolated between fixed ticks
    {
        float a = Mathf.Clamp01((Time.time - Time.fixedTime) / Time.fixedDeltaTime);
        foreach (var p in active)
            p.visual.transform.SetPositionAndRotation(
                Vector3.Lerp(p.prevPos, p.pos, a), Quaternion.LookRotation(p.dir));
    }
    public void Spawn(AbilityDefinition ability, Unit owner, CastTarget target)
    {
        ProjectileDefinition def = ability.associatedProjectile;
        bool homing = def.projectileType == ProjectileTargetType.Homing;
        if (homing && (target.unit == null || !target.unit.IsTargetable)) return;   // defensive guard

        Vector3 origin = owner.transform.position;
        Vector3 aim = homing ? target.unit.transform.position : target.point;
        Vector3 flat = new(aim.x - origin.x, 0f, aim.z - origin.z);

        if (flat.sqrMagnitude < 1e-6f) return;

        var p = projectilePool.Get();
        p.def = def;
        p.target = homing ? target.unit : null;

        //if (def.projectileType == ProjectileTargetType.Homing)
        //{
        //    p.dir = target.unit.transform.position.normalized;

        //}
        //else if (def.projectileType == ProjectileTargetType.Skillshot)
        //{
        //    p.dir = flat.normalized;
        //}
        p.dir = flat.normalized;                       // initial heading; StepHoming re-aims each tick

        p.lastTargetPoint = aim;
        p.remainingRange = def.projectileRange;       // clamped variant: Min(dist, range)

        // leading edge begins at the indicator start; body extends back toward the caster
        Vector3 start = GetStartPoint(origin, p.dir, owner.Radius);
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

    bool IsValidTarget(Projectile p, Unit target)
    {
        if (!target.IsTargetable) return false;
        bool same = target.Team == p.team;
        return p.Friendly ? same : !same;     // owner-on-friendly-shots rule still undecided
    }

    bool TryHit(Projectile p, RaycastHit hit)   // skillshot path now reuses the same rule
    {
        Unit target = hit.collider.GetComponentInParent<Unit>();
        if (target == null || TargetRules.IsValid(target, p.team, p.Friendly)) return false;
        TargetRules.ApplyHit(p, target);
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
