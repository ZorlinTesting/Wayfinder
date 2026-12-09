using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

public class UnitSensor : MonoBehaviour
{
    [SerializeField] Unit unit;

    [SerializeField] bool drawGizmos = true;
    BrainProfile P => unit.def.brainProfile;

    readonly UnitContext ctx = new();
    readonly List<Unit> buffer = new();
    IUnitQuery query = UnitRegistry.Instance;      // swap for a spatial grid later

    public UnitContext Snapshot()
    {
        ctx.Clear();
        Vector3 pos = unit.transform.position;
        ctx.Self = unit;
        ctx.Position = pos;
        ctx.HealthPercent = GetHealthPercent(unit);

        ctx.HasAnchor = unit.HasAnchor;
        if (ctx.HasAnchor)
        {
            ctx.Anchor = unit.CurrentAnchor;
            ctx.DistanceFromAnchor = SpatialUtil.GroundDistance(pos, ctx.Anchor);
        }
        var orders = unit.Orders;
        if (orders != null)
        {
            orders.Prune(pos, P.orderArrivalRadius);     // expiry, dead issuer, ComeHere arrival
            FillOrder(orders.Get(OrderMode.ComeHere), pos, ref ctx.ComeHere);
            FillOrder(orders.Get(OrderMode.Follow), pos, ref ctx.Follow);
        }

        var loadout = unit.Loadout;
        for (int i = 0; i < loadout.SlotCount; i++)
        {
            var a = loadout.Get(i);
            if (a == null) continue;
            ctx.Abilities.Add(new AbilityInfo
            {
                Slot = i,
                Ability = a,
                Ready = loadout.IsReady(i),
                Remaining = loadout.Remaining(i),
                Range = a.maxCastRange,
                PickPriority = a.pickPriority
            });
        }

        query.GetUnitsInRadius(pos, P.senseRadius, buffer);
        for (int i = 0; i < buffer.Count; i++)
        {
            var u = buffer[i];
            if (u == unit || u.Status.IsDead) continue;

            var rel = u.Team != unit.Team ? Relation.Hostile : Relation.Ally;
            float d = SpatialUtil.GroundDistance(pos, u.transform.position);
            ctx.Others.Add(new UnitInfo { Unit = u, Relation = rel, Distance = d, Health01 = GetHealthPercent(u), Threat = 0f });

            if (rel == Relation.Hostile && d < ctx.NearestHostileDistance)
            {
                ctx.NearestHostileDistance = d;
                ctx.NearestHostileIndex = ctx.Others.Count - 1;
            }
        }

        if (ctx.NearestHostileDistance <= P.probeRadius) BuildSafePoints(pos);
        return ctx;
    }

    // World-aligned ring around the unit, NavMesh-validated. The brain scores these (e.g. by distance
    // from hostiles); the sensor does no ranking. Angles are fixed so points don't rotate between ticks.
    void BuildSafePoints(Vector3 pos)
    {
        float step = 360f / P.safePointCount;
        for (int i = 0; i < P.safePointCount; i++)
        {
            Vector3 p = pos + Quaternion.Euler(0f, i * step, 0f) * Vector3.forward * P.safePointRing;
            if (NavMesh.SamplePosition(p, out var hit, 2f, NavMesh.AllAreas))
                ctx.SafePoints.Add(hit.position);
        }
    }

    static float GetHealthPercent(Unit u)
    {
        var s = u.Status;
        return s.MaxHealth > 0f ? Mathf.Clamp01(s.Health / s.MaxHealth) : 0f;
    }
    static void FillOrder(Order o, Vector3 pos, ref OrderInfo info)
    {
        info = default;
        if (o == null) return;

        Vector3 goal; Unit follow = null;
        if (o.Mode == OrderMode.Follow)
        {
            follow = o.Target.unit;
            if (follow == null || follow.Status.IsDead) return;     // Unity null check
            goal = follow.transform.position;
        }
        else goal = o.Target.point;

        info = new OrderInfo
        {
            Valid = true,
            Mode = o.Mode,
            Version = o.Version,
            Goal = goal,
            FollowUnit = follow,
            Distance = SpatialUtil.GroundDistance(pos, goal),
            Age = Time.time - o.IssuedAt,
            Remaining = Mathf.Max(0f, o.ExpiresAt - Time.time)
        };
    }
    void OnDrawGizmosSelected()
    {
        if (!drawGizmos || unit == null || unit.def == null || P == null) return;
        Vector3 c = unit.transform.position;
        Gizmos.color = new Color(1f, 1f, 0f, 0.8f); DrawCircle(c, P.senseRadius);
        Gizmos.color = new Color(1f, 0.4f, 0f, 0.8f); DrawCircle(c, P.probeRadius);
        Gizmos.color = Color.cyan;
        foreach (var p in ctx.SafePoints) Gizmos.DrawWireSphere(p, 0.25f);
    }

    static void DrawCircle(Vector3 c, float r, int seg = 48)
    {
        Vector3 prev = c + Vector3.forward * r;
        for (int i = 1; i <= seg; i++)
        {
            float a = i * Mathf.PI * 2f / seg;
            Vector3 next = c + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * r;
            Gizmos.DrawLine(prev, next);
            prev = next;
        }
    }
}