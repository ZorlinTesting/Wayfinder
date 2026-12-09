using System;
using System.Linq;

public static class CastRules
{
    // Full check, used by CastingSystem
    public static bool AllMet(AbilityDefinition ability, Unit caster, Unit target)
    {
        if (ability.castRequirements == null) return true;
        foreach (var req in ability.castRequirements)
            if (!Met(req, caster, target)) return false;
        return true;
    }

    // Caster-side only, used by UI (no target while idle)
    public static bool CasterSideMet(AbilityDefinition ability, Unit caster)
    {
        if (ability.castRequirements == null) return true;
        foreach (var req in ability.castRequirements)
            if (IsCasterSide(req.reqType) && !Met(req, caster, null)) return false;
        return true;
    }
    static bool IsCasterSide(RequirementType t) => t switch
    {
        RequirementType.healthCost
        or RequirementType.manaCost
        or RequirementType.casterBelowHealthThreshold
        or RequirementType.casterAboveHealthThreshold
        or RequirementType.casterFlags
        or RequirementType.casterCombatState => true,

        RequirementType.targetCombatState
        or RequirementType.targetFlags
        or RequirementType.targetHealthThreshold => false,

        _ => throw new ArgumentOutOfRangeException(nameof(t), t, null)
    };
    static bool Met(in CastRequirements req, Unit caster, Unit target)
    {
        var c = caster.Status;
        switch (req.reqType)
        {
            case RequirementType.healthCost: return c.Health >= req.health;
            case RequirementType.casterAboveHealthThreshold: return c.Health / c.MaxHealth > req.health;
            case RequirementType.casterBelowHealthThreshold: return c.Health / c.MaxHealth < req.health;
            case RequirementType.casterFlags: return c.Flags.HasFlag(req.status);
            case RequirementType.targetHealthThreshold: return target != null && target.Status.Health / target.Status.MaxHealth < req.health;
            case RequirementType.targetFlags: return target != null && target.Status.Flags.HasFlag(req.status);
            case RequirementType.manaCost:
                // TODO(mana): return c.Mana >= req.mana;
                return true;
            case RequirementType.targetCombatState:
                return target != null && target.Status.CombatMatches(req.timeCombat, req.outOfCombat);
            case RequirementType.casterCombatState:
                return c.CombatMatches(req.timeCombat, req.outOfCombat);   // use c directly if c is already the UnitStatus            default: return true;
            default: return true;
        }
    }
}