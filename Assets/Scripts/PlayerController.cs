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
    public NavMeshAgent playerAgent;
    private ProjectileSystem projectileSystem;
    [SerializeField] private List<AbilityBinding> unitAbillities;

    //private readonly Dictionary<GameObject, ObjectPool<GameObject>> poolByPrefab = new();
    //private readonly Dictionary<GameObject, ObjectPool<GameObject>> poolByInstance = new();
    private readonly List<(InputAction action, Action<InputAction.CallbackContext> handler)> bindings = new();
    private readonly Dictionary<AbilityDefinition, float> readyAt = new();   // runtime state, separate from definitions
    private ObjectPool<GameObject> moveClickPool;
    private ObjectPool<GameObject> linearTargetPool;
    private GameObject linearTargetPoolInstance;


    [SerializeField] private GameObject moveClickPrefab;
    [SerializeField] private GameObject linearTargetPrefab;

    [SerializeField] private float markerClickSec = 0.2f;
    private Camera m_Camera;
    //private bool isCasting;
    private UAState playerActionState = UAState.Idle;
    //private Action<GameObject> destroyProjectile;
    private InputAction moveAction;
    private InputAction stopAction;
    private InputAction commitAction;

    void Awake()
    {
        m_Camera = Camera.main;
        moveAction = InputSystem.actions.FindAction("MoveCommand");
        stopAction = InputSystem.actions.FindAction("StopCommand");
        commitAction = InputSystem.actions.FindAction("CommitCommand");
        playerAgent = GetComponent<NavMeshAgent>();
        projectileSystem = GetComponent<ProjectileSystem>();
        CreateClickPool();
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
                : _ => TryCast(ability);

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
    private Coroutine castRoutine;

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
        // TODO: targeting display should only be available if the spell is castable (not on cooldown)
        if (playerActionState == UAState.PreCasting) return;

        activeIndicator = linearTargetPool.Get().GetComponent<LinearTargeting>();
        ProjectileDefinition p = ability.associatedProjectile;
        activeIndicator.Initialize(transform, p.projectileRange, p.projectileWidth, 0, p.collisionType);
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
    void TryCast(AbilityDefinition ability) 
    {
        if (playerActionState == UAState.PreCasting ||
            playerActionState == UAState.CastingStart ||
            playerActionState == UAState.CastingRecovery)
            return;

        if (readyAt.TryGetValue(ability, out float t) && Time.time<t) return;

        Pointer pointer = Pointer.current;
        if (pointer == null) return;

        Ray ray = m_Camera.ScreenPointToRay(pointer.position.ReadValue());
        //if (Physics.Raycast(ray, out RaycastHit hit, 200f, groundMask))
        if (Physics.Raycast(ray, out RaycastHit hit))
        {
            castRoutine = StartCoroutine(CastRoutine(ability, hit.point));
        }
    }
    private IEnumerator CastRoutine(AbilityDefinition ability, Vector3 target)
    {
        //isCasting = true;
        playerActionState = UAState.PreCasting;
        playerAgent.isStopped = true;

        yield return new WaitForSeconds(ability.windupTime);

        playerActionState = UAState.CastingStart;

        yield return new WaitForSeconds(ability.castTime);

        SpawnProjectile(ability, target);
        readyAt[ability] = Time.time + ability.cooldownTime;

        yield return new WaitForSeconds(ability.recoveryTime);

        playerAgent.isStopped = false;
        //isCasting = false;
        playerActionState = playerAgent.hasPath == true ? UAState.Moving : UAState.Idle;
    }
    private void SpawnProjectile(AbilityDefinition ability, Vector3 target)
    {
        ProjectileDefinition projectileObject = ability.associatedProjectile;
        Transform caster = transform;

        //var pool = GetPool(projectileObject.projectilePrefab);
        //GameObject projectileInstance = pool.Get();
        //poolByInstance[projectileInstance] = pool;

        //ProjectileController controller = projectileInstance.GetComponent<ProjectileController>();
        //projectileInstance.SetActive(true);
        //controller.CreateProjectile(projectileInstance, destroyProjectile, caster.position, target, projectileObject.projectileSpeed, projectileObject.projectileRange);

        projectileSystem.Spawn(projectileObject, caster.position, target, team: 0, owner: new object());
    }
    private void OnCommitCommand(InputAction.CallbackContext context)
    {
        Pointer pointer = Pointer.current;
        if (pointer == null) return;

        if (isTargeting)
        {
            TryCast(aimedAbility);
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
            playerAgent.SetDestination(hit.point);
            if (playerActionState == UAState.PreCasting)
            {
                CancelCast();
            }
            playerActionState = UAState.Moving;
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
        switch (playerActionState)
        {
            case UAState.Moving:
                if (playerAgent.hasPath) { playerAgent.ResetPath(); }
                break;
            case UAState.PreCasting:
                CancelCast();
                break;
        }
    }
    private void CancelCast()
    {
        if (castRoutine != null) { StopCoroutine(castRoutine); }
        castRoutine = null;
        playerActionState = UAState.Idle;
        playerAgent.isStopped = false;
    }
    
    //private void OnDestroyProjectile(GameObject objectInstance)
    //{
    //    if (poolByInstance.TryGetValue(objectInstance, out var pool)) pool.Release(objectInstance);
    //}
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
