using UnityEngine;
public enum TargetNeed { Invalid, Unit, Point, Direction }
public enum CastCheck { Ok, Misconfigured, InvalidTarget, OutOfRange }

// TODO: add logic for Target:Self / Non-Self
public static class TargetRules
{
    /// Single definition of "is this unit a valid target for an effect from `sourceTeam`?"
    /// Shared by cast validation, ProjectileSystem and AreaSystem so the rules cannot drift apart.
    public static bool IsValid(Unit target, int sourceTeam, AbilityTeamTarget filter)
    {
        if (target == null || !target.IsTargetable) return false;

        bool sameTeam = target.Team == sourceTeam;
        return filter switch
        {
            AbilityTeamTarget.Friend => sameTeam,
            AbilityTeamTarget.Enemy => !sameTeam,
            _ => true,   // Both
        };
    }

    public static TargetNeed Resolve(AbilityDefinition a)
    {
        bool direction = a.abilityRangeType == AbilityRangeType.CastToDirection;

        switch (a.abilityTargetType)
        {
            case AbilityTargetType.Targeted:
                return a.associatedTargeted == null ? TargetNeed.Invalid   // misconfigured asset
                                                    : TargetNeed.Unit;

            case AbilityTargetType.Area:
                return direction ? TargetNeed.Direction : TargetNeed.Point;

            case AbilityTargetType.Linear:
                {
                    var p = a.associatedProjectile;
                    if (p == null) return TargetNeed.Invalid;                  // misconfigured asset
                    if (p.projectileType == ProjectileTargetType.Homing) return TargetNeed.Unit;
                    return direction ? TargetNeed.Direction : TargetNeed.Point;
                }

            default:
                return TargetNeed.Invalid;
        }
    }

    // Only call when Resolve(a) == Unit (guarantees the definition is non-null).
    static AbilityTeamTarget UnitFilter(AbilityDefinition a) =>
        a.abilityTargetType == AbilityTargetType.Targeted
            ? a.associatedTargeted.targetUnit
            : a.associatedProjectile.targetUnit;

    public static CastCheck Validate(AbilityDefinition a, Unit caster, CastTarget t)
    {
        Vector3 origin = caster.transform.position;
        float rangeSqr = a.maxCastRange * a.maxCastRange;

        switch (Resolve(a))
        {
            case TargetNeed.Unit:
                if (!IsValid(t.unit, caster.Team, UnitFilter(a))) return CastCheck.InvalidTarget;
                // TODO: subtract radii for edge-to-edge
                return SpatialUtil.GroundSqrDistance(origin, t.unit.transform.position) <= rangeSqr
                    ? CastCheck.Ok : CastCheck.OutOfRange;

            case TargetNeed.Point:
                return SpatialUtil.GroundSqrDistance(origin, t.point) <= rangeSqr
                    ? CastCheck.Ok : CastCheck.OutOfRange;

            case TargetNeed.Direction:
                return CastCheck.Ok;

            default:
                return CastCheck.Misconfigured;
        }
    }
}
public static class SpatialUtil // formerly DistanceUtil
{
    public static float GroundSqrDistance(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x;
        float dz = a.z - b.z;
        return dx * dx + dz * dz;
    }

    public static float GroundDistance(Vector3 a, Vector3 b)
        => Mathf.Sqrt(GroundSqrDistance(a, b));

    public static Vector3 AimDirection(Vector3 origin, Vector3 point)
    {
        Vector3 d = point - origin;
        d.y = 0f;
        float sqr = d.sqrMagnitude;
        return sqr > 1e-6f ? d / Mathf.Sqrt(sqr) : Vector3.zero;
    }

}