using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

[CreateAssetMenu(fileName = "UnitDefinition", menuName = "Game/Unit", order = 2)]
public class UnitDefinition : ScriptableObject
{
    public float unitRadius = 1.0f;
    public float aimHeight = 0.5f;
    public int team;
    public float baseHealth, baseArmor, baseMagicResist, baseMoveSpeed;
    public BrainProfile brainProfile;   // null for player-controlled units
}
