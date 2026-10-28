using UnityEngine;

[CreateAssetMenu(fileName = "ProjectileDefinition", menuName = "Game/Projectile")]
public class ProjectileDefinition : ScriptableObject
{
    public ProjectileUnitTarget targetUnit;
    public ProjectileCollisionType collisionType;
    public ProjectileTargetType projectileType;
    public float projectileSpeed, projectileRange, projectileWidth, projectileLength;
    public GameObject projectilePrefab;
    public PayloadEntry[] onHit;
}
