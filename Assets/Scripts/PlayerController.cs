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

[Serializable]
public class AbilityBinding
{
    public InputActionReference input;
    public AbilityDefinition ability;
}
public class PlayerController : MonoBehaviour
{
    public NavMeshAgent playerAgent;
    [SerializeField] private List<AbilityBinding> unitAbillities;

    private readonly Dictionary<GameObject, ObjectPool<GameObject>> poolByPrefab = new();
    private readonly Dictionary<GameObject, ObjectPool<GameObject>> poolByInstance = new();
    private readonly List<(InputAction action, Action<InputAction.CallbackContext> handler)> bindings = new();
    private readonly Dictionary<AbilityDefinition, float> readyAt = new();   // runtime state, separate from definitions

    private Camera m_Camera;
    private bool isCasting;
    private Action<GameObject> destroyProjectile;
    private InputAction moveAction;

    void Awake()
    {

        m_Camera = Camera.main;
        moveAction = InputSystem.actions.FindAction("MoveCommand");
        playerAgent = GetComponent<NavMeshAgent>();
    }
    void OnEnable()
    {
        moveAction.performed += OnMoveCommand;
        destroyProjectile += OnDestroyProjectile;

        foreach (AbilityBinding item in unitAbillities)
        {
            InputAction newAction = item.input.action;
            AbilityDefinition ability = item.ability;
            Action<InputAction.CallbackContext> handler = _ => TryCast(ability);

            newAction.performed += handler;
            bindings.Add((newAction, handler));
        }
    }
    void OnDisable()
    {
        moveAction.performed -= OnMoveCommand;
        destroyProjectile -= OnDestroyProjectile;

        foreach (var (action, handler) in bindings)
            action.performed -= handler;
        bindings.Clear();
    }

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
    #region Event Handlers    
    void TryCast(AbilityDefinition ability) 
    {
        if (isCasting) return;
        if (readyAt.TryGetValue(ability, out float t) && Time.time<t) return;

        Pointer pointer = Pointer.current;
        if (pointer == null) return;

        Ray ray = m_Camera.ScreenPointToRay(pointer.position.ReadValue());
        //if (Physics.Raycast(ray, out RaycastHit hit, 200f, groundMask))
        if (Physics.Raycast(ray, out RaycastHit hit))
        {
            StartCoroutine(CastRoutine(ability, hit.point));
}

    }
    private void OnMoveCommand(InputAction.CallbackContext context)
    {
        Pointer pointer = Pointer.current;
        if (pointer == null) return;

        Ray ray = m_Camera.ScreenPointToRay(pointer.position.ReadValue());
        if (Physics.Raycast(ray, out RaycastHit hit))
        {
            playerAgent.SetDestination(hit.point);
        }
    }
    private void OnDestroyProjectile(GameObject objectInstance)
    {
        if (poolByInstance.TryGetValue(objectInstance, out var pool)) pool.Release(objectInstance);
    }
    #endregion

    private IEnumerator CastRoutine(AbilityDefinition ability, Vector3 target)
    {
        isCasting = true;
        playerAgent.isStopped = true;
        ProjectileDefinition projectileObject = ability.associatedProjectile;
        Transform caster = transform;

        yield return new WaitForSeconds(ability.castTime);

        var pool = GetPool(projectileObject.projectilePrefab);
        GameObject projectileInstance = pool.Get();
        poolByInstance[projectileInstance] = pool;
        //if (projectileInstance != null)
        //{

        ProjectileController controller = projectileInstance.GetComponent<ProjectileController>();
        //projectileInstance.transform.SetPositionAndRotation(caster.position, caster.rotation);
        projectileInstance.SetActive(true);
        controller.CreateProjectile(projectileInstance, destroyProjectile, caster.position, target, projectileObject.projectileSpeed, projectileObject.projectileRange);
        
        //}

        yield return new WaitForSeconds(ability.recoveryTime);

        playerAgent.isStopped = false;
        isCasting = false;
        readyAt[ability] = Time.time + ability.cooldownTime;
    }
    ObjectPool<GameObject> GetPool(GameObject prefab)
    {
        if (!poolByPrefab.TryGetValue(prefab, out var pool))
        {
            pool = new ObjectPool<GameObject>(
                createFunc: () => Instantiate(prefab),
                actionOnGet: go => go.SetActive(true),
                actionOnRelease: go => go.SetActive(false),
                actionOnDestroy: go => Destroy(go),
                defaultCapacity: 5, maxSize: 20);
            poolByPrefab[prefab] = pool;
        }
        return pool;
    }
}
