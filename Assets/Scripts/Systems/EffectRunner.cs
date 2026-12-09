using System;
using UnityEngine;

[Serializable]
public struct PayloadEntry
{
    public PayloadKind kind;
    public float[] valuePerRank;      // Damage/Heal: amount. Status: magnitude (slow fraction, etc.)
    public float[] durationPerRank;   // Status only. Empty = use StatusDefinition.baseDuration
    public DamageType damageType;     // Damage only
    public StatusDefinition status;   // Status only
    public OrderMode orderMode;       // Order only

    public readonly float Value(int rank) => Pick(valuePerRank, rank);
    public readonly float Duration(int rank) => Pick(durationPerRank, rank);

    static float Pick(float[] a, int rank)
        => (a == null || a.Length == 0) ? 0f : a[Mathf.Clamp(rank, 0, a.Length - 1)];
}
public enum PayloadKind { Damage, Heal, Status, Order }
public enum DamageType { Physical, Magical, True, HpChange }
public struct HitInfo
{
    public Unit source;        // credit, kill attribution, lifesteal later
    public float amount;       // raw, pre-mitigation
    public DamageType type;
}

public struct EffectContext
{
    public Unit owner;
    public int team;
    public Vector3 origin, direction;
    public Unit targetUnit;
    public Vector3? hitPoint;
    public Vector3 castPoint;           // where the ability was aimed (area center / projectile impact)
    public int chainDepth;
    public int abilityRank;
}

public static class EffectRunner
{
    const int MaxChainDepth = 4;
    public static void ApplyAll(PayloadEntry[] entries, in EffectContext ctx)
    {
        if (entries == null || ctx.chainDepth > MaxChainDepth) return;

        for (int i = 0; i < entries.Length; i++)
        {
            if (ctx.targetUnit == null || ctx.targetUnit.Status.IsDead) break;
            ref readonly var e = ref entries[i];
            UnitStatus target = ctx.targetUnit.Status;

            switch (e.kind)
            {
                case PayloadKind.Damage:
                    target.ApplyDamage(new HitInfo
                    { source = ctx.owner, amount = e.Value(ctx.abilityRank), type = e.damageType });
                    break;
                case PayloadKind.Heal:
                    target.ApplyHeal(new HitInfo
                    { source = ctx.owner, amount = e.Value(ctx.abilityRank), type = e.damageType });
                    break;
                case PayloadKind.Status:
                    target.AddStatus(e.status, ctx.owner,
                        magnitude: e.Value(ctx.abilityRank),
                        duration: e.Duration(ctx.abilityRank),
                        rank: ctx.abilityRank);
                    break;
                case PayloadKind.Order:
                    {
                        var orders = ctx.targetUnit.Orders;
                        if (orders == null || ctx.owner == null || ctx.targetUnit == ctx.owner) break;   // can't order self
                        var t = e.orderMode == OrderMode.ComeHere
                            ? new CastTarget { point = ctx.castPoint }
                            : new CastTarget { unit = ctx.owner, point = ctx.owner.transform.position };
                        orders.Issue(e.orderMode, ctx.owner, e.Duration(ctx.abilityRank), t);
                        break;
                    }
            }

        }
    }
}