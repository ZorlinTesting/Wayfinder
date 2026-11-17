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
public enum UAState { Idle, Moving, PreCasting, CastingStart, CastingRecovery, Dead }

public class PlayerController : MonoBehaviour
{
    [SerializeField] private UnitDefinition unitDef;
    private Unit playerUnit;

    [SerializeField] private ProjectileSystem projectileSystem;
    [SerializeField] private CastingSystem castingSystem;

    //[SerializeField] private List<AbilityBinding> unitAbillities;

    private readonly List<(InputAction action, Action<InputAction.CallbackContext> handler)> bindings = new();
    private readonly Dictionary<AbilityDefinition, float> readyAt = new();   // runtime state, separate from definitions
    private ObjectPool<GameObject> moveClickPool;
    private ObjectPool<GameObject> linearTargetPool;


    [SerializeField] private GameObject moveClickPrefab;
    [SerializeField] private GameObject linearTargetPrefab;

    [SerializeField] private float markerClickSec = 0.2f;
    private Camera m_Camera;
    private InputAction moveAction;
    private InputAction stopAction;
    private InputAction commitAction;


    void Awake()
    {
        m_Camera = Camera.main;
        moveAction = InputSystem.actions.FindAction("MoveCommand");
        stopAction = InputSystem.actions.FindAction("StopCommand");
        commitAction = InputSystem.actions.FindAction("CommitCommand");
        CreateClickPool();

        playerUnit = gameObject.GetComponent<Unit>();
        playerUnit.def = unitDef;
    }

    [SerializeField] CastMode[] slotModes;   // runtime state, one per slot

    void OnEnable()
    {
        moveAction.performed += OnMoveCommand;
        stopAction.performed += OnStopCommand;
        commitAction.performed += OnCommitCommand;

        var bootstrapper = GetComponent<PlayerLoadoutBootstrapper>();
        var slotBindings = bootstrapper.entries;

        if (slotModes == null || slotModes.Length != slotBindings.Length)
        {
            slotModes = new CastMode[slotBindings.Length];
            for (int i = 0; i < slotModes.Length; i++)
                slotModes[i] = slotBindings[i].defaultCastMode;
        }
        for (int i = 0; i < slotBindings.Length; i++)
        {
            int slot = i;                                   // capture the index, not the ability
            CastMode mode = slotBindings[i].defaultCastMode;
            InputAction action = slotBindings[i].input.action;

            Action<InputAction.CallbackContext> handler = _ =>
            {
                AbilityDefinition ability = playerUnit.Loadout.Get(slot);   // resolved at press time
                if (ability == null) return;

                if (slotModes[slot] == CastMode.ShowIndicator) ShowIndicator(ability);
                else castingSystem.TryCast(ability, playerUnit);
            };

            action.performed += handler;
            bindings.Add((action, handler));
        }

    }
    void OnDisable()
    {
        moveAction.performed -= OnMoveCommand;
        stopAction.performed -= OnStopCommand;
        commitAction.performed -= OnCommitCommand;

        foreach (var (action, handler) in bindings)
            action.performed -= handler;
        bindings.Clear();
    }

   
    #region Event Handlers 
    private bool isTargeting;
    private AbilityDefinition aimedAbility;

    // TODO: change from LinearTargeting to general targeting to accommodate future targeting types.
    private LinearTargeting activeIndicator;
    void ShowIndicator(AbilityDefinition ability)
    {
        if (isTargeting) return;
        // TODO: targeting display should only be available if the spell is castable (not on cooldown)
        if (playerUnit.ActionState == UAState.PreCasting) return;

        activeIndicator = linearTargetPool.Get().GetComponent<LinearTargeting>();
        ProjectileDefinition p = ability.associatedProjectile;
        activeIndicator.Initialize(transform, playerUnit, p.projectileRange, p.projectileWidth, 0, p.collisionType);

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

            if (playerUnit.ActionState == UAState.PreCasting)
            {
                castingSystem.CancelCast();
            }
            playerUnit.ActionState = UAState.Moving;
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
        switch (playerUnit.ActionState)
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


    #endregion

    #region Obsolete score count
    //private Rigidbody rb;
    private int scoreCount = 0;
    public TextMeshProUGUI scoreCountText;
    //void Start()
    //{
    //    //rb = GetComponent<Rigidbody>();
    //    SetCountText();
    //}
    //void SetCountText()
    //{
    //    scoreCountText.text = "Score: " + scoreCount.ToString();
    //}
    private void OnTriggerEnter(Collider other)
    {
        if (other.gameObject.CompareTag("PickUp"))
        {
            other.gameObject.SetActive(false);
            scoreCount = scoreCount + 1;
            //SetCountText();
        }

    }
    #endregion

}
