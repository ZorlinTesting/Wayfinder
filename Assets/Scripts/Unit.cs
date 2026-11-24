using System;
using System.Collections;
using System.Collections.Generic;
using Unity.VisualScripting;
using UnityEditor.PackageManager;
using UnityEngine;
using UnityEngine.AI;
using static UnityEngine.CullingGroup;


public class Unit : MonoBehaviour
{
    public UnitDefinition def;
    public UnitStatus Status;
    public NavMeshAgent NavAgent { get; private set; }
    public UnitAnimationDriver Animation {  get; private set; }
    public BoxCollider Collider { get; private set; }
    [Tooltip("Runtime mirror of equipped abilities. Written only by Loadout.Set (bootstrapper at Start). " +
         "Inspector edits do NOT reach the animator.")]
    [SerializeField] Loadout loadout = new();
    public Loadout Loadout => loadout;
    public float Radius => def.unitRadius;
    public float AimHeight => def.aimHeight;
    public int Team => def.team;
    //public UAState ActionState = UAState.Idle;

    [SerializeField]
    private UAState _actionState;
    public UAState ActionState
    {
        get => _actionState;
        set
        {
            if (_actionState == value) return; // Prevent redundant triggers
            _actionState = value;
            OnStateChanged?.Invoke(_actionState);
        }
    }
    public event Action<UAState> OnStateChanged;
    public bool IsTargetable = true;

    // cooldowns
    //public readonly Dictionary<AbilityDefinition, float> readyAt = new();   // runtime state, separate from definitions

    //void Awake() => NavAgent = GetComponent<NavMeshAgent>();

    void Awake()
    {
        NavAgent = GetComponent<NavMeshAgent>();
        Animation = GetComponent<UnitAnimationDriver>();
        Collider = GetComponentInChildren<BoxCollider>();
        Loadout.Init();
    }
    void Update()
    {
        if (ActionState != UAState.Moving) return;

        if (!NavAgent.pathPending &&
            NavAgent.remainingDistance <= NavAgent.stoppingDistance &&
            (!NavAgent.hasPath || NavAgent.velocity.sqrMagnitude < 0.01f))
        {
            ActionState = UAState.Idle;
        }
    }


    #region: Unit states
    public event Action Interrupted;                       // hard CC landed mid-cast
    bool IsCasting => ActionState == UAState.PreCasting
               || ActionState == UAState.CastingStart
               || ActionState == UAState.CastingRecovery;

    public bool CanMove => !IsCasting
                        && (Status.Flags & (EffectFlag.Rooted | EffectFlag.Stunned)) == 0;

    public bool CanCast => !IsCasting
                        && (Status.Flags & (EffectFlag.Silenced | EffectFlag.Stunned)) == 0;

    public void HandleFlags(EffectFlag added, EffectFlag removed)
    {
        //if (!IsAlive) { return; }
        if (ActionState == UAState.Dead) { return; }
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
        ActionState = NavAgent.hasPath == true ? UAState.Moving : UAState.Idle;
    }

    //public bool IsAlive = true;

    public void UnitDies(Unit killer)
    {
        //gameObject.SetActive(false);
        //IsAlive = false;
        ActionState = UAState.Dead;
        Collider.enabled = false;
    }
    [SerializeField] private float spawnDuration = 3.0f;

    public void UnitSpawn()
    {
        StartCoroutine(Spawn());
    }
    private IEnumerator Spawn()
    {
        ActionState = UAState.Spawn;

        yield return new WaitForSeconds(spawnDuration);

        ActionState = UAState.Idle;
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