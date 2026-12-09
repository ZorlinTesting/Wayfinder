using System;
using UnityEngine;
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
    public CastRequirements[] castRequirements;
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