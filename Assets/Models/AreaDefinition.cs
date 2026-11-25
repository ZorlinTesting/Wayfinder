using UnityEngine;

[CreateAssetMenu(fileName = "AreaDefinition", menuName = "Game/Ability/AreaOfEffect")]

public class AreaDefinition : ScriptableObject
{
    public AbilityTeamTarget targetUnit;
    public float areaRadius, areaDuration, areaAngle, distanceFromCaster, areaMovementSpeed, areaTick, firstTickDelay;
    [Range(0f, 1f)] public float overlapSensitivity;
    public bool followCaster;
    public GameObject areaPrefab;
    public PayloadEntry[] onTick;
}
