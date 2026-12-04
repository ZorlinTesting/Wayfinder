using UnityEngine;

[CreateAssetMenu(fileName = "TargetedDefinition", menuName = "Game/Ability/InstantTarget")]
public class TargetedDefinition : ScriptableObject
{
    public AbilityTeamTarget targetUnit;
    public PayloadEntry[] onHit;

}
