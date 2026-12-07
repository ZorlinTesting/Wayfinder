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

    static bool IsCasterSide(RequirementType t) =>
        t != RequirementType.targetStatus && t != RequirementType.targetHealthThreshold;

    static bool Met(in CastRequirements req, Unit caster, Unit target)
    {
        var c = caster.Status;
        switch (req.reqType)
        {
            case RequirementType.healthCost: return c.Health >= req.health;
            case RequirementType.casterAboveHealthThreshold: return c.Health / c.MaxHealth > req.health;
            case RequirementType.casterBelowHealthThreshold: return c.Health / c.MaxHealth < req.health;
            case RequirementType.casterStatus: return c.Flags.HasFlag(req.status);
            case RequirementType.targetHealthThreshold: return target != null && target.Status.Health / target.Status.MaxHealth < req.health;
            case RequirementType.targetStatus: return target != null && target.Status.Flags.HasFlag(req.status);
            case RequirementType.manaCost:
                // TODO(mana): return c.Mana >= req.mana;
                return true;
            default: return true;
        }
    }
}