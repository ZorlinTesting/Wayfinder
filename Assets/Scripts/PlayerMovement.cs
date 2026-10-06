using System;
using System.Collections;
using System.Linq.Expressions;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

public class PlayerMovement : MonoBehaviour
{
    private ObjectPool objectPool;
    private Camera m_Camera;
    private InputAction moveAction;
    private InputAction castAction;

    public NavMeshAgent playerAgent;
    public GameObject projectilePrefab;

    void Awake()
    {
        m_Camera = Camera.main;
        moveAction = InputSystem.actions.FindAction("MoveCommand");
        castAction = InputSystem.actions.FindAction("CastCommand");
        playerAgent = GetComponent<NavMeshAgent>();
        objectPool = gameObject.AddComponent<ObjectPool>();
        objectPool.objectToPool = projectilePrefab;
    }
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
    }
    void OnEnable()
    {
        moveAction.performed += OnMoveCommand;
        castAction.performed += OnCastCommand;
        destroyProjectile += OnDestroyProjectile;
    }

    void OnDisable()
    {
        moveAction.performed -= OnMoveCommand;
        castAction.performed -= OnCastCommand;
        destroyProjectile -= OnDestroyProjectile;
    }

    private Action<GameObject> destroyProjectile;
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
    private bool isCasting;
    [SerializeField] private float castTime = 0.5f;
    [SerializeField] private float projectileSpeed = 4f;
    [SerializeField] private float projectileRange = 15f;


    void OnCastCommand(InputAction.CallbackContext context)
    {
        if (isCasting) return;

        Pointer pointer = Pointer.current;
        if (pointer == null) return;

        Ray ray = m_Camera.ScreenPointToRay(pointer.position.ReadValue());
        if (Physics.Raycast(ray, out RaycastHit hit))
        {
            StartCoroutine(CastRoutine(hit.point));
        }
    }
    private IEnumerator CastRoutine(Vector3 target)
    {
        isCasting = true;
        playerAgent.isStopped = true;

        yield return new WaitForSeconds(castTime);

        GameObject newProjectile = objectPool.GetPooledObject();
        if (newProjectile != null)
        {
            ProjectileController controller = newProjectile.GetComponent<ProjectileController>();
            newProjectile.transform.SetPositionAndRotation(transform.position, transform.rotation);
            newProjectile.SetActive(true);
            controller.CreateProjectile(newProjectile, destroyProjectile, transform.position, target, projectileSpeed, projectileRange);
        }

        playerAgent.isStopped = false;
        isCasting = false;
    }
    private void OnDestroyProjectile(GameObject objectInstance)
    {
        objectInstance.SetActive(false);
    }
}
