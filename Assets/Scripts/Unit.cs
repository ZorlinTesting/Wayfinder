using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

public class Unit : MonoBehaviour
{
    public UnitDefinition def;
    public NavMeshAgent NavAgent { get; private set; }

    public float Radius => def.unitRadius;
    public float AimHeight => def.aimHeight;
    public int Team => def.team;
    public UAState actionState = UAState.Idle;

    public bool IsTargetable = true;

    // cooldowns
    public readonly Dictionary<AbilityDefinition, float> readyAt = new();   // runtime state, separate from definitions

    void Awake() => NavAgent = GetComponent<NavMeshAgent>();

    void Update()
    {
        if (actionState != UAState.Moving) return;

        if (!NavAgent.pathPending &&
            NavAgent.remainingDistance <= NavAgent.stoppingDistance &&
            (!NavAgent.hasPath || NavAgent.velocity.sqrMagnitude < 0.01f))
        {
            actionState = UAState.Idle;
        }
    }
}
