using System.Collections.Generic;
using Unity.Burst.Intrinsics;
using UnityEngine;
using UnityEngine.Pool;
using static UnityEngine.GraphicsBuffer;
using static UnityEngine.UI.Image;
public class Area
{
    public AreaDefinition def;
    public Vector3 center, prevCenter;
    public Vector3 dir;
    public int team; public Unit owner;     // per-cast
    public float Radius => def.areaRadius;
    public float Duration => def.areaDuration;
    public float Angle => def.areaAngle;
    public float Distance => def.distanceFromCaster;
    public float MoveSpeed => def.areaMovementSpeed;
    public bool FollowCaster => def.followCaster;
    public float TickTime => def.areaTick;
    public float FirstTickDelay => def.firstTickDelay;
    public float elapsed;
    public GameObject visual;
    //public bool Friendly => def.targetUnit == AbilityTeamTarget.Friend;

    public readonly Dictionary<Unit, float> nextHitAt = new();   // replaces alreadyHit
    public float Sensitivity => def.overlapSensitivity;

    public void Reset()
    {
        def = null; visual = null; owner = null; elapsed = 0f; nextHitAt.Clear();
    }
}
public class AreaSystem : MonoBehaviour
{
    readonly List<Area> active = new();
    private ObjectPool<Area> areaPool;
    readonly Dictionary<GameObject, ObjectPool<GameObject>> visualPools = new();
    [SerializeField] private float groundOffset = 0.05f;
    void Awake()
    {
        areaPool = new ObjectPool<Area>(
            createFunc: () => new Area(),
            actionOnGet: null,
            actionOnRelease: p => p.Reset(),
            actionOnDestroy: null,
            collectionCheck: true,
            defaultCapacity: 16,
            maxSize: 256);

    }
    void FixedUpdate()
    {
        float dt = Time.fixedDeltaTime;

        // for each area in active list
        for (int i = active.Count - 1; i >= 0; i--)
        {
            var a = active[i];
            a.prevCenter = a.center;

            if (a.FollowCaster && a.MoveSpeed <= 0f)
            {
                if (a.owner == null) { Despawn(i); continue; }
                a.center = a.owner.transform.position;
                a.center.y = groundOffset;
            }
            else if (a.MoveSpeed > 0f)
            {
                a.center += a.dir * (a.MoveSpeed * dt);   // moving areas don't follow (for now)
                a.center.y = groundOffset;
            }


            a.elapsed += dt;                                   // age first: elapsed is now the end of this tick
            bool active_ = a.elapsed > a.FirstTickDelay;           // delay passed?
            if (active_) DetectAndApply(a);

            if (a.elapsed >= a.Duration) Despawn(i);
        }
    }
    void Update() // visuals, interpolated between fixed ticks
    {
        float b = Mathf.Clamp01((Time.time - Time.fixedTime) / Time.fixedDeltaTime);
        foreach (var a in active)
        {
            if (a.FollowCaster && a.MoveSpeed <= 0f)
            {
                a.visual.transform.SetPositionAndRotation(a.center, Quaternion.identity);
            }
            else if (a.MoveSpeed > 0f)
            {
                a.visual.transform.SetPositionAndRotation(Vector3.Lerp(a.prevCenter, a.center, b), Quaternion.LookRotation(a.dir));
            }

        }
    }
    public void Spawn(AbilityDefinition ability, Unit owner, CastTarget target)
    {
        AreaDefinition def = ability.associatedArea;
        bool unitTargeted = target.unit != null;
        Vector3 aim = unitTargeted ? target.unit.transform.position : target.point;
        Vector3 origin = owner.transform.position;

        // 02/12: changed to resolve issue of area cast when cursor over player unit
        //Vector3 flat = new(aim.x - origin.x, 0f, aim.z - origin.z);
        //if (flat.sqrMagnitude < 1e-6f) return;  
        //Vector3 dir = flat.normalized;

        Vector3 flat = new(aim.x - origin.x, 0f, aim.z - origin.z);
        Vector3 dir = flat.sqrMagnitude < 1e-6f
            ? new Vector3(owner.transform.forward.x, 0f, owner.transform.forward.z).normalized
            : flat.normalized;

        var a = areaPool.Get();
        a.def = def;
        a.team = owner.Team; a.owner = owner;
        a.dir = dir;
        float dist = Mathf.Min(a.Distance, (target.point - origin).magnitude);
        a.center = a.FollowCaster ? owner.transform.position : origin + dir * dist;
        a.center.y = groundOffset;
        a.prevCenter = a.center;
        a.visual = GetVisualPool(def.areaPrefab).Get();
        a.elapsed = 0f;

        a.nextHitAt.Clear();

        a.visual.GetComponent<MeshFilter>().sharedMesh = GetSectorMesh(a.Angle);
        a.visual.transform.SetPositionAndRotation(a.center + Vector3.up * 0.02f, Quaternion.LookRotation(a.dir));
        a.visual.transform.localScale = new Vector3 (a.Radius, 0.01f, a.Radius );

        active.Add(a);
    }
    void Despawn(int index)
    {
        var p = active[index];
        GetVisualPool(p.def.areaPrefab).Release(p.visual);
        active.RemoveAt(index);          // swap-remove if order doesn't matter
        areaPool.Release(p);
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

    readonly Dictionary<float, Mesh> sectorMeshes = new();

    Mesh GetSectorMesh(float angleDeg)
    {
        angleDeg = Mathf.Clamp(angleDeg, 1f, 360f);
        if (sectorMeshes.TryGetValue(angleDeg, out var cached)) return cached;

        int seg = Mathf.Max(2, Mathf.CeilToInt(angleDeg / 5f));       // ~5 deg per segment
        var verts = new Vector3[seg + 2];
        var tris = new int[seg * 3];
        float half = angleDeg * 0.5f * Mathf.Deg2Rad;

        verts[0] = Vector3.zero;                                       // apex
        for (int i = 0; i <= seg; i++)
        {
            float a = -half + 2f * half * i / seg;
            verts[i + 1] = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)); // +Z is forward
        }
        for (int i = 0; i < seg; i++)                                  // clockwise seen from above = front face
        { tris[i * 3] = 0; tris[i * 3 + 1] = i + 1; tris[i * 3 + 2] = i + 2; }

        var m = new Mesh { vertices = verts, triangles = tris };
        m.RecalculateNormals();
        sectorMeshes[angleDeg] = m;
        return m;
    }

    [SerializeField] LayerMask unitMask;
    readonly Collider[] buf = new Collider[32];     // overflow is silently truncated, size for worst case

    void DetectAndApply(Area a)
    {
        float life = a.elapsed - a.FirstTickDelay;             // time since the area became live

        int n = Physics.OverlapSphereNonAlloc(a.center, a.Radius, buf, unitMask, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            Unit u = buf[i].GetComponentInParent<Unit>();
            if (u == null) continue;

            if (a.nextHitAt.TryGetValue(u, out float due))
            {
                if (a.TickTime <= 0f || life < due) continue;
            }


            if (!Overlaps(a, u) || !TargetRules.IsValid(u, a.team, a.def.targetUnit)) continue;
            a.nextHitAt[u] = life + a.TickTime;
            bool valid = u != null && u.IsTargetable;   // destroyed units compare == null

            if (valid && TargetRules.IsValid(u, a.team, a.def.targetUnit))
            {
                var ctx = new EffectContext
                {
                    owner = a.owner,
                    targetUnit = u,
                    origin = u.transform.position,                    // where the effect occurred
                    direction = a.dir,
                    hitPoint = u.transform.position,   // no raycast hit here, so use the target's position
                    chainDepth = 0,
                    castPoint = a.center,

                    // TODO: update level → rank logic
                    abilityRank = a.owner.Status.Level
                };
                EffectRunner.ApplyAll(a.def.onTick, ctx);
            }
            Debug.Log($"[{life}] Unit hit: {u.name}");
        }
    }

    bool Overlaps(Area a, Unit u)
    {
        Vector3 to = u.transform.position - a.center; to.y = 0f;
        float d = to.magnitude;
        float rEff = u.Radius * (1f - a.Sensitivity);

        if (d > a.Radius + rEff) return false;
        if (a.Angle >= 360f || d <= rEff) return true;      // full circle, or apex inside the unit

        float theta = Vector3.Angle(a.dir, to);
        float alpha = Mathf.Asin(Mathf.Min(1f, rEff / d)) * Mathf.Rad2Deg;
        return theta - alpha <= a.Angle * 0.5f;
    }
}
