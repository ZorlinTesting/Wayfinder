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
    public CapsuleCollider Collider { get; private set; }
    [Tooltip("Runtime mirror of equipped abilities. Written only by Loadout.Set (bootstrapper at Start). " +
         "Inspector edits do NOT reach the animator.")]
    public UnitBrain Brain { get; set; }
    public UnitOrders Orders { get; private set; }      // null for units that can't take orders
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
            if (_actionState == UAState.Dead && value != UAState.Spawn) return; // Prevent transition from death unless respawn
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
        Collider = GetComponentInChildren<CapsuleCollider>();
        Orders = GetComponentInChildren<UnitOrders>();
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

    void OnEnable() => UnitRegistry.Instance.Register(this);
    void OnDisable() => UnitRegistry.Instance.Unregister(this);

    #region Unit states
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
        if ((removed & (EffectFlag.Stunned)) != 0)
            Recover();
        // state-derived: safe whatever combination changed
        RefreshMovement();
    }
    public void RefreshMovement()
    {
        if (NavAgent == null) return;
        NavAgent.isStopped = !CanMove;
        NavAgent.speed = def.baseMoveSpeed * Status.MoveSpeedMultiplier;
    }
    public void Interrupt()
    {
        if (NavAgent == null) return;
        NavAgent.velocity = Vector3.zero;
        ActionState = NavAgent.hasPath == true ? UAState.Moving : UAState.Stunned;
    }
    public void Recover()
    {
        if (NavAgent == null) return;
        ActionState = NavAgent.hasPath == true ? UAState.Moving : UAState.Idle;
    }

    //public bool IsAlive = true;

    public void UnitDies(Unit killer)
    {
        //gameObject.SetActive(false);
        //IsAlive = false;
        if (NavAgent != null)
        {
            NavAgent.velocity = Vector3.zero;
            NavAgent.isStopped = true;
            NavAgent.ResetPath();
        }
        OnUnitDies?.Invoke();
        ActionState = UAState.Dead;
        if (Collider != null) Collider.enabled = false;
        if (Brain != null) Brain.Dies();
    }
    public Action OnUnitDies;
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

    #region Anchor
    public bool HasAnchor { get; private set; }
    public Vector3 CurrentAnchor { get; private set; }
    public event System.Action<Vector3> OnAnchorChanged;

    /// Also the entry point for a scene marker / spawner override (call before Start).
    public void SetAnchor(Vector3 p) { CurrentAnchor = p; HasAnchor = true; OnAnchorChanged?.Invoke(p); }

    void InitAnchor()   // call from Start / your spawn flow
    {
        if (HasAnchor) return;   // an override was already applied
        if (def.brainProfile != null && def.brainProfile.anchorMode == AnchorMode.SpawnPosition)
            SetAnchor(transform.position);
    }

    void Start()
    {
        InitAnchor();
    }
    #endregion
}

public interface IUnitQuery
{
    /// Clears `buffer`, then fills it with units within `radius` (ground distance) of `center`.
    void GetUnitsInRadius(Vector3 center, float radius, List<Unit> buffer);
}

/// Linear scan, fine for the ~10 unit demo cap. Replace behind IUnitQuery with a spatial grid when scaling.
public class UnitRegistry : IUnitQuery
{
    public static readonly UnitRegistry Instance = new();
    readonly List<Unit> units = new();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => Instance.units.Clear();   // safe with domain reload disabled

    public void Register(Unit u) { if (!units.Contains(u)) units.Add(u); }
    public void Unregister(Unit u) => units.Remove(u);

    public void GetUnitsInRadius(Vector3 center, float radius, List<Unit> buffer)
    {
        buffer.Clear();
        float r2 = radius * radius;
        for (int i = 0; i < units.Count; i++)
            if (SpatialUtil.GroundSqrDistance(center, units[i].transform.position) <= r2)
                buffer.Add(units[i]);
    }
}