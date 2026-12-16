using System;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Pool;
public enum AbilityTargetType
{
    Targeted,
    Linear,
    Area,
    Flash
}
public enum AbilityCastType
{
    Tap
}
public enum AbilityRangeType
{
    MoveThenCast,
    CastToDirection
}
public enum ProjectileTargetType
{
    Skillshot,
    Homing
}
public enum AbilityTeamTarget
{
    Friend,
    Enemy,
    Both
}
public enum ProjectileCollisionType
{
    Collide,
    Pierce
}
[CreateAssetMenu(fileName ="AbilityDefinition", menuName = "Game/Ability/Ability", order =1)]
public class AbilityDefinition : ScriptableObject
{
    public string displayName, description;
    public AbilityTargetType abilityTargetType = AbilityTargetType.Linear;
    public AbilityCastType abilityCastType = AbilityCastType.Tap;
    public AbilityRangeType abilityRangeType = AbilityRangeType.MoveThenCast;
    public float windupTime, castTime, recoveryTime, cooldownTime, maxCastRange, pickPriority;
    public ProjectileDefinition associatedProjectile;
    public AreaDefinition associatedArea;
    public TargetedDefinition associatedTargeted;
    public TargetingIndicator indicatorPrefab;
    public Sprite abilityIcon;
    public CastRequirements[] castRequirements;

    public Vector3 ResolveCastPoint(Vector3 casterPosition, Vector3 point)
    {
        if (abilityRangeType != AbilityRangeType.CastToDirection) return point;

        Vector3 flat = point - casterPosition;
        flat.y = 0;
        flat = Vector3.ClampMagnitude(flat, maxCastRange * 0.999f);   // avoids float edge failures
        return new Vector3(casterPosition.x + flat.x, point.y, casterPosition.z + flat.z);
    }
}

[Serializable]
public struct CastRequirements
{
    public RequirementType reqType;
    public float health, mana;
    public EffectFlag status;
    public float timeCombat;
    public bool outOfCombat;      // false: in combat within the last timeCombat seconds; true: out of combat for at least that long
}
public enum RequirementType { healthCost, manaCost, casterBelowHealthThreshold, casterAboveHealthThreshold, targetHealthThreshold, casterFlags, targetFlags, casterCombatState, targetCombatState}