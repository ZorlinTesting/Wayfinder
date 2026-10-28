using System;
using System.Collections.Generic;
using Unity.VisualScripting;
using UnityEditor.PackageManager;
using UnityEngine;
using UnityEngine.AI;

public class Unit : MonoBehaviour
{
    public UnitDefinition def;
    public UnitStatus Status;
    public NavMeshAgent NavAgent { get; private set; }

    public float Radius => def.unitRadius;
    public float AimHeight => def.aimHeight;
    public int Team => def.team;
    public UAState actionState = UAState.Idle;

    public bool IsTargetable = true;

    // cooldowns
    public readonly Dictionary<AbilityDefinition, float> readyAt = new();   // runtime state, separate from definitions

    //void Awake() => NavAgent = GetComponent<NavMeshAgent>();

    void Awake()
    {
        NavAgent = GetComponent<NavMeshAgent>();
    }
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


    #region: Unit states
    public event Action Interrupted;                       // hard CC landed mid-cast
    bool IsCasting => actionState == UAState.PreCasting
               || actionState == UAState.CastingStart
               || actionState == UAState.CastingRecovery;

    public bool CanMove => !IsCasting
                        && (Status.Flags & (EffectFlag.Rooted | EffectFlag.Stunned)) == 0;

    public bool CanCast => !IsCasting
                        && (Status.Flags & (EffectFlag.Silenced | EffectFlag.Stunned)) == 0;

    public void HandleFlags(EffectFlag added, EffectFlag removed)
    {
        // edge-triggered: only things that are events, not states
        if ((added & (EffectFlag.Stunned)) != 0)
            Interrupt();

        // state-derived: safe whatever combination changed
        RefreshMovement();
    }
    public void RefreshMovement()
    {
        NavAgent.isStopped = !CanMove;
        NavAgent.speed = def.baseMoveSpeed * Status.MoveSpeedMultiplier;
    }
    public void Interrupt()
    {
        NavAgent.velocity = Vector3.zero;
        actionState = NavAgent.hasPath == true ? UAState.Moving : UAState.Idle;
    }

    #endregion
}


public struct EffectContext
{
    public Unit owner;
    public int team;
    public Vector3 origin, direction;
    public Unit targetUnit;
    public Vector3? hitPoint;
    public int chainDepth;
    public int abilityRank;
}