using System;
using UnityEngine;

public enum InputKind
{
    Constant,                    // always 1 (floors for Wait / Patrol)
    SelfHealth,                  // 0..1
    NearestHostileDistance,      // meters; +inf when none (normalizes to 1)
    DistanceFromAnchor,          // meters; 0 when no anchor
    // Ability candidates:
    CooldownReady,               // 0 or 1
    AbilityPriority,             // 0..1
    TargetDistanceOverRange,     // target distance / ability range (1 = exactly at range)
    TargetHealth,                // 0..1
    // Position candidates:
    PositionHostileClearance,    // meters from the proposed point to the nearest hostile

    // Order candidates:
    OrderDistance,     // meters from this unit to the order's goal
    OrderAge,          // seconds since the goal was set
    OrderRemaining,    // seconds until the order expires

}

[Serializable]
public class Consideration
{
    public InputKind input;
    public float min = 0f;
    public float max = 1f;
    [Tooltip("X = input normalized between min and max (clamped 0..1). Y = score (clamped 0..1).")]
    public AnimationCurve curve = AnimationCurve.Linear(0f, 0f, 1f, 1f);
    [Range(0f, 1f), Tooltip("0 = ignore this consideration, 1 = full effect.")]
    public float weight = 1f;

    public float Evaluate(UnitContext ctx, in Candidate c)
    {
        float t = Mathf.InverseLerp(min, max, InputValue(ctx, c));
        float s = Mathf.Clamp01(curve.Evaluate(t));
        return Mathf.Lerp(1f, s, weight);
    }

    float InputValue(UnitContext ctx, in Candidate c)
    {
        switch (input)
        {
            case InputKind.Constant: return 1f;
            case InputKind.SelfHealth: return ctx.HealthPercent;
            case InputKind.NearestHostileDistance: return ctx.NearestHostileDistance;
            case InputKind.DistanceFromAnchor: return ctx.HasAnchor ? ctx.DistanceFromAnchor : 0f;
            case InputKind.CooldownReady: return c.Ability.Ready ? 1f : 0f;
            case InputKind.AbilityPriority: return c.Ability.PickPriority;
            case InputKind.TargetHealth: return c.Target.Health01;
            case InputKind.TargetDistanceOverRange:
                return c.Ability.Range > 0f ? c.Target.Distance / c.Ability.Range : float.PositiveInfinity;
            case InputKind.PositionHostileClearance:
                {
                    float best = float.PositiveInfinity;
                    for (int i = 0; i < ctx.Others.Count; i++)
                    {
                        if (ctx.Others[i].Relation != Relation.Hostile) continue;
                        float d = SpatialUtil.GroundDistance(c.Position, ctx.Others[i].Unit.transform.position);
                        if (d < best) best = d;
                    }
                    return best;
                }
            case InputKind.OrderDistance: return c.Order.Valid ? c.Order.Distance : 0f;
            case InputKind.OrderAge: return c.Order.Valid ? c.Order.Age : 0f;
            case InputKind.OrderRemaining: return c.Order.Valid ? c.Order.Remaining : 0f;
            default: return 0f;
        }
    }
}