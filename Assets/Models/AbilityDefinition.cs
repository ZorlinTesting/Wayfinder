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
public enum ProjectileTargetType
{
    Skillshot,
    Homing
}
public enum ProjectileUnitTarget
{
    Friend,
    Enemy
}
public enum ProjectileCollisionType
{
    Collide,
    Pierce
}
[CreateAssetMenu(fileName ="AbilityDefinition", menuName = "Game/Ability", order =1)]
public class AbilityDefinition : ScriptableObject
{
    public int abilityCode;
    public AbilityTargetType abilityTargetType = AbilityTargetType.Linear;
    public AbilityCastType abilityCastType = AbilityCastType.Tap;
    public float windupTime, castTime, recoveryTime, cooldownTime;
    public ProjectileDefinition associatedProjectile;
    public AreaDefinition associatedArea;
    public StatusDefinition associatedStatus;
    public float damageValue;
}

