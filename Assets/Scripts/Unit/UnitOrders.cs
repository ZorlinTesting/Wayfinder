using System;
using UnityEngine;

public enum OrderMode { ComeHere, Follow }

[Serializable]
public class Order
{
    public OrderMode Mode;
    public CastTarget Target;     // ComeHere: Target.point. Follow: Target.unit = issuer.
    public Unit Issuer;
    public float IssuedAt;
    public float ExpiresAt;
    public int Version;           // bumps when the goal changes, so the brain sees a new choice
}
/// One slot per mode. Orders are suggestions: this component only stores them and manages
/// their lifecycle. The brain decides whether to act on them (via the sensor).
public class UnitOrders : MonoBehaviour
{
    [SerializeField] Unit unit;
    [SerializeField] float defaultTtl = 12f;          // used when an issuer passes duration <= 0
    [SerializeField] float sameGoalTolerance = 0.5f;  // ComeHere points this close count as the same goal

    readonly Order[] slots = new Order[2];
    int versionCounter;

    public event Action<OrderMode, Order> OnOrderChanged;   // order is null when removed

    void Reset() => unit = GetComponentInParent<Unit>();
    void OnDisable() { for (int i = 0; i < slots.Length; i++) slots[i] = null; }

    public Order Get(OrderMode mode) => slots[(int)mode];

    /// Same issuer and goal (e.g. an area ticking): refresh expiry only.
    /// Different goal: replace, bump version, restart age.
    public void Issue(OrderMode mode, Unit issuer, float duration, CastTarget target)
    {
        if (duration <= 0f) duration = defaultTtl;
        float now = Time.time;
        var cur = slots[(int)mode];

        if (cur != null && cur.Issuer == issuer && SameGoal(mode, cur.Target, target))
        {
            cur.ExpiresAt = now + duration;
            return;
        }

        var o = new Order
        {
            Mode = mode,
            Target = target,
            Issuer = issuer,
            IssuedAt = now,
            ExpiresAt = now + duration,
            Version = ++versionCounter
        };
        slots[(int)mode] = o;
        OnOrderChanged?.Invoke(mode, o);
    }

    public void Resolve(OrderMode mode)
    {
        if (slots[(int)mode] == null) return;
        slots[(int)mode] = null;
        OnOrderChanged?.Invoke(mode, null);
    }

    /// Called by the sensor each snapshot (batch C). Drops expired orders, dead or missing Follow
    /// issuers, and ComeHere orders the unit is already standing on.
    public void Prune(Vector3 selfPos, float arrivalRadius)
    {
        for (int i = 0; i < slots.Length; i++)
        {
            var o = slots[i];
            if (o == null) continue;

            bool remove = Time.time >= o.ExpiresAt;
            if (!remove && o.Mode == OrderMode.Follow)
                remove = o.Issuer == null || o.Issuer.Status.IsDead;        // Unity null check
            if (!remove && o.Mode == OrderMode.ComeHere)
                remove = SpatialUtil.GroundDistance(selfPos, o.Target.point) <= arrivalRadius;

            if (remove) Resolve((OrderMode)i);
        }
    }

    bool SameGoal(OrderMode mode, CastTarget a, CastTarget b) =>
        mode == OrderMode.Follow
            ? a.unit == b.unit
            : SpatialUtil.GroundDistance(a.point, b.point) <= sameGoalTolerance;

    void OnDrawGizmosSelected()
    {
        var c = slots[(int)OrderMode.ComeHere];
        if (c != null) { Gizmos.color = Color.green; Gizmos.DrawWireSphere(c.Target.point, 0.5f); }
        var f = slots[(int)OrderMode.Follow];
        if (f != null && f.Issuer != null)
        { Gizmos.color = Color.cyan; Gizmos.DrawLine(transform.position, f.Issuer.transform.position); }
    }
}