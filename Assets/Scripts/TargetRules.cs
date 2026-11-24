using UnityEngine;

public static class TargetRules
{
    /// Single definition of "is this unit a valid target for an effect from `sourceTeam`?"
    /// Shared by ProjectileSystem and AreaSystem so the rules cannot drift apart.
    public static bool IsValid(Unit target, int sourceTeam, bool friendly)
    {
        if (target == null || !target.IsTargetable) return false;

        bool sameTeam = target.Team == sourceTeam;
        return friendly ? sameTeam : !sameTeam;
    }
}
