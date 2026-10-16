using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq.Expressions;
using TMPro;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.Pool;
using UnityEngine.UIElements;
using UnityEngine.Windows;
using static UnityEngine.GraphicsBuffer;

[Serializable]
public class AbilityBinding
{
    public InputActionReference input;
    public AbilityDefinition ability;
    public CastMode castMode;
}
public enum CastMode { ShowIndicator, QuickCast }

// Unit Action State
public enum UAState { Idle, Moving, PreCasting, CastingStart, CastingRecovery }

public class PlayerController : MonoBehaviour
{
    //public NavMeshAgent playerAgent;
    [SerializeField] private ProjectileSystem projectileSystem;
    [SerializeField] private CastingSystem castingSystem;

    [SerializeField] private List<AbilityBinding> unitAbillities;

    //private readonly Dictionary<GameObject, ObjectPool<GameObject>> poolByPrefab = new();
    //private readonly Dictionary<GameObject, ObjectPool<GameObject>> poolByInstance = new();
    private readonly List<(InputAction action, Action<InputAction.CallbackContext> handler)> bindings = new();
    private readonly Dictionary<AbilityDefinition, float> readyAt = new();   // runtime state, separate from definitions
    private ObjectPool<GameObject> moveClickPool;
    private ObjectPool<GameObject> linearTargetPool;


    [SerializeField] private GameObject moveClickPrefab;
    [SerializeField] private GameObject linearTargetPrefab;

    [SerializeField] private float markerClickSec = 0.2f;
    private Camera m_Camera;
    //private bool isCasting;
    //private UAState playerActionState = UAState.Idle;
    //private Action<GameObject> destroyProjectile;
    private InputAction moveAction;
    private InputAction stopAction;
    private InputAction commitAction;

    [SerializeField] private UnitDefinition unitDef;
    private Unit playerUnit;

    void Awake()
    {
        m_Camera = Camera.main;
        moveAction = InputSystem.actions.FindAction("MoveCommand");
        stopAction = InputSystem.actions.FindAction("StopCommand");
        commitAction = InputSystem.actions.FindAction("CommitCommand");
        //playerAgent = GetComponent<NavMeshAgent>();
        CreateClickPool();

        playerUnit = gameObject.GetComponent<Unit>();
        playerUnit.def = unitDef;
    }
    void OnEnable()
    {
        moveAction.performed += OnMoveCommand;
        stopAction.performed += OnStopCommand;
        commitAction.performed += OnCommitCommand;

        //destroyProjectile += OnDestroyProjectile;

        foreach (AbilityBinding item in unitAbillities)
        {
            InputAction newAction = item.input.action;
            AbilityDefinition ability = item.ability;

            Action<InputAction.CallbackContext> handler = item.castMode == CastMode.ShowIndicator
                ? _ => ShowIndicator(ability)
                : _ => castingSystem.TryCast(ability, playerUnit);

            newAction.performed += handler;
            bindings.Add((newAction, handler));
        }
    }
    void OnDisable()
    {
        moveAction.performed -= OnMoveCommand;
        stopAction.performed -= OnStopCommand;
        commitAction.performed -= OnCommitCommand;
        //destroyProjectile -= OnDestroyProjectile;

        foreach (var (action, handler) in bindings)
            action.performed -= handler;
        bindings.Clear();
    }

   
    #region Event Handlers 
    private bool isTargeting;
    private AbilityDefinition aimedAbility;

    // proposed by agent
    //void ShowIndicator(AbilityDefinition a)
    //{
    //    if (isCasting) return;
    //    ReleaseIndicator();                       // if one is already active
    //    activeIndicator = linearTargetPool.Get().GetComponent<LinearTargeting>();
    //    activeIndicator.Initialize(transform, a.range, a.width, a.targetMask, a.stopAtFirstHit);
    //    activeIndicator.TargetChanged += OnTargetChanged;
    //    isTargeting = true; aimedAbility = a;
    //}

    // TODO: change from LinearTargeting to general targeting to accommodate future targeting types.
    private LinearTargeting activeIndicator;
    void ShowIndicator(AbilityDefinition ability)
    {
        if (isTargeting) return;
        // TODO: targeting display should only be available if the spell is castable (not on cooldown)
        if (playerUnit.actionState == UAState.PreCasting) return;

        activeIndicator = linearTargetPool.Get().GetComponent<LinearTargeting>();
        ProjectileDefinition p = ability.associatedProjectile;
        activeIndicator.Initialize(transform, playerUnit, p.projectileRange, p.projectileWidth, 0, p.collisionType);
        // TODO: layerMask 0 should be replaced when LayerMask/collision topic is reached.

        isTargeting = true;
        aimedAbility = ability;
    }
    private void ReleaseIndicator()
    {
        if (activeIndicator == null) return;          // nothing to release

        //activeIndicator.TargetChanged -= OnTargetChanged;
        linearTargetPool.Release(activeIndicator.gameObject);
        activeIndicator = null;                        // prevents double release
        isTargeting = false;
    }
    void Update()
    {
        if (!isTargeting) return;
        Ray ray = m_Camera.ScreenPointToRay(Pointer.current.position.ReadValue());
        //if (Physics.Raycast(ray, out var hit, 500f, groundMask))   // ground only
        if (Physics.Raycast(ray, out var hit))   // ground only
                activeIndicator.Tick(hit.point);
    }
    

    private void OnCommitCommand(InputAction.CallbackContext context)
    {
        Pointer pointer = Pointer.current;
        if (pointer == null) return;

        if (isTargeting)
        {
            castingSystem.TryCast(aimedAbility, playerUnit);
            isTargeting = false;
            ReleaseIndicator();
        }
    }
    private void OnMoveCommand(InputAction.CallbackContext context)
    {
        isTargeting = false;
        ReleaseIndicator();

        Pointer pointer = Pointer.current;
        if (pointer == null) return;

        Ray ray = m_Camera.ScreenPointToRay(pointer.position.ReadValue());
        if (Physics.Raycast(ray, out RaycastHit hit))
        {
            GameObject marker = moveClickPool.Get();
            StartCoroutine(ShowMarker(marker, hit));
            playerUnit.NavAgent.SetDestination(hit.point);

            if (playerUnit.actionState == UAState.PreCasting)
            {
                castingSystem.CancelCast();
            }
            playerUnit.actionState = UAState.Moving;
        }
    }

    private IEnumerator ShowMarker(GameObject marker, RaycastHit hit)
    {
        marker.GetComponent<MoveMarker>().Play(hit.point, hit.normal);

        yield return new WaitForSeconds(markerClickSec);

        moveClickPool.Release(marker);
    }
    private void OnStopCommand(InputAction.CallbackContext context)
    {
        switch (playerUnit.actionState)
        {
            case UAState.Moving:
                if (playerUnit.NavAgent.hasPath) { playerUnit.NavAgent.ResetPath(); }
                break;
            case UAState.PreCasting:
                castingSystem.CancelCast();
                break;
        }
    }

    #endregion

    #region Helper methods

    private void CreateClickPool()
    {
        moveClickPool = new ObjectPool<GameObject>(
                createFunc: () => Instantiate(moveClickPrefab),
                actionOnGet: go => go.SetActive(true),
                actionOnRelease: go => go.SetActive(false),
                actionOnDestroy: go => DestroyImmediate(go),
                defaultCapacity: 5, maxSize: 20);

        linearTargetPool = new ObjectPool<GameObject>(
                createFunc: () => Instantiate(linearTargetPrefab),
                actionOnGet: go => go.SetActive(true),
                actionOnRelease: go => go.SetActive(false),
                actionOnDestroy: go => DestroyImmediate(go),
                defaultCapacity: 1, maxSize: 2);
    }

    //ObjectPool<GameObject> GetPool(GameObject prefab)
    //{
    //    if (!poolByPrefab.TryGetValue(prefab, out var pool))
    //    {
    //        pool = new ObjectPool<GameObject>(
    //            createFunc: () => Instantiate(prefab),
    //            actionOnGet: go => go.SetActive(true),
    //            actionOnRelease: go => go.SetActive(false),
    //            actionOnDestroy: go => DestroyImmediate(go),
    //            defaultCapacity: 5, maxSize: 20);
    //        poolByPrefab[prefab] = pool;
    //    }
    //    return pool;
    //}


    #endregion

    #region Obsolete score count
    //private Rigidbody rb;
    private int scoreCount = 0;
    public TextMeshProUGUI scoreCountText;
    void Start()
    {
        //rb = GetComponent<Rigidbody>();
        SetCountText();
    }
    void SetCountText()
    {
        scoreCountText.text = "Score: " + scoreCount.ToString();
    }
    private void OnTriggerEnter(Collider other)
    {
        if (other.gameObject.CompareTag("PickUp"))
        {
            other.gameObject.SetActive(false);
            scoreCount = scoreCount + 1;
            SetCountText();
        }

    }
    #endregion

}
