using UnityEngine;
public enum AbilityTargetType
{
    Targeted,
    Linear
}
public enum AbilityCastType
{
    Tap
}
public enum ProjectileType
{
    Skillshot,
    Homing
}
public class ObjectAbility
{
    public AbilityTargetType abilityTargetType;
    public AbilityCastType abilityCastType;
    public string keyBinding;
    public float castTime;
    public float recoveryTime;
    public float cooldownTime;
    public ObjectProjectile associatedProjectile;
}
public class ObjectProjectile
{
    public ProjectileType projectileType;
    public float projectileSpeed;
    public float projectileRange;
    public GameObject projectilePrefab;
}
