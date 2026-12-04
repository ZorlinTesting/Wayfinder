using UnityEngine;

[CreateAssetMenu(fileName = "ProjectileDefinition", menuName = "Game/Ability/Projectile")]
public class ProjectileDefinition : ScriptableObject
{
    public AbilityTeamTarget targetUnit;
    public ProjectileCollisionType collisionType;
    public ProjectileTargetType projectileType;
    public float projectileSpeed, projectileRange, projectileWidth, projectileLength;
    public GameObject projectilePrefab;
    public PayloadEntry[] onHit;
}
