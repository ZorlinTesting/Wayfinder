using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Linq.Expressions;
using TMPro;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.Pool;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using UnityEngine.Windows;
using static UnityEditor.Rendering.CameraUI;
using static UnityEngine.GraphicsBuffer;

[Serializable]
public class AbilityBinding
{
    public InputActionReference input;
    public AbilityDefinition ability;
    //public CastMode defaultCastMode;
}
public enum CastMode { ShowIndicator, QuickCast }

// Unit Action State
// TODO: MoveToCast to index 2; Adjust AnimatorControllers accordingly.
public enum UAState { Idle, Moving, PreCasting, CastingStart, CastingRecovery, Dead, Spawn, MoveToCast, Stunned }

public class UnitController : MonoBehaviour
{
    public Unit SelectedUnit => selectedUnit;
    private Camera m_Camera; private GameObject unitCircle;

    //[SerializeField] private UnitDefinition unitDef;
    [SerializeField] private ProjectileSystem projectileSystem;
    [SerializeField] private CastingSystem castingSystem;
    [SerializeField] private MovementSystem movementSystem;
    [SerializeField] private bool canSelectUnit = true;
    [SerializeField] private Unit selectedUnit; // defaults to Player
    private ObjectPool<GameObject> moveClickPool;
    [SerializeField] private GameObject moveClickPrefab;
    //[SerializeField] private GameObject linearTargetPrefab;
    [SerializeField] private GameObject unitCirclePrefab;
    //private ObjectPool<GameObject> linearTargetPool;
    [SerializeField] LayerMask groundMask;     // tick only Ground in the Inspector
    [SerializeField] LayerMask selectableMask; // tick only Units/Player

    [SerializeField] private float groundOffset = -0.5f;
    [SerializeField] private float markerClickSec = 0.35f;
    [SerializeField] CastMode[] slotModes;   // runtime state, one per slot
    [SerializeField] InputActionReference[] inputActionSlots;   // non-runtime state, one per slot

    void Awake()
    {
        m_Camera = Camera.main;
        moveAction = InputSystem.actions.FindAction("MoveCommand");
        stopAction = InputSystem.actions.FindAction("StopCommand");
        commitAction = InputSystem.actions.FindAction("CommitCommand");
        restartAction = InputSystem.actions.FindAction("RestartCommand");

        CreateClickPool();

        unitCircle = Instantiate(unitCirclePrefab);
        if (selectedUnit != null) SetSelected(selectedUnit);
    }
    void OnEnable()
    {
        moveAction.performed += OnMoveCommand;
        stopAction.performed += OnStopCommand;
        commitAction.performed += OnCommitCommand;
        restartAction.performed += OnResetCommand;
        if (bossUnit != null) bossUnit.OnUnitDies += SetRestartable;
        for (int i = 0; i < inputActionSlots.Length; i++)
        {
            int slot = i;                                   // capture the index, not the ability
            InputAction action = inputActionSlots[i].action;

            Action<InputAction.CallbackContext> handler = _ =>
            {
                if (selectedUnit == null) return;

                AbilityDefinition ability = selectedUnit.Loadout.Get(slot);   // resolved at press time
                if (ability == null) return;

                FailReason reason = FailReason.None;
                if (!CastRules.AllMet(ability, selectedUnit, null))
                {
                    reason = FailReason.RequirementsNotMet;
                    OnCastRejected?.Invoke(reason);
                    return;
                }

                if (slotModes[slot] == CastMode.ShowIndicator) ShowIndicator(ability);
                else
                {
                    reason = castingSystem.TryCast(ability, selectedUnit);
                    if (reason != FailReason.None && reason != FailReason.Misconfigured) OnCastRejected?.Invoke(reason);
                }
            };

            action.performed += handler;
            abilityBindings.Add((action, handler));
        }

    }
    void OnDisable()
    {
        moveAction.performed -= OnMoveCommand;
        stopAction.performed -= OnStopCommand;
        commitAction.performed -= OnCommitCommand;
        restartAction.performed -= OnResetCommand;
        if (bossUnit != null) bossUnit.OnUnitDies -= SetRestartable;

        foreach (var (action, handler) in abilityBindings)
            action.performed -= handler;
        abilityBindings.Clear();

        SetSelected(null);
    }

    #region Event Handlers 
    private readonly List<(InputAction action, Action<InputAction.CallbackContext> handler)> abilityBindings = new();
    private (Unit unit, Action<UAState> handler) controlBindings;
    public event Action<FailReason> OnCastRejected;
    public event Action OnUnitDies;
    private bool hasPendingMove;
    private Vector3 pendingMovePoint;
    private InputAction moveAction;
    private InputAction stopAction;
    private InputAction commitAction;
    private InputAction restartAction;

    private void OnCommitCommand(InputAction.CallbackContext context)
    {
        Pointer pointer = Pointer.current;
        if (pointer == null) return;

        if (isTargeting)
        {
            if (selectedUnit == null) return;

            var reason = castingSystem.TryCast(aimedAbility, selectedUnit);
            if (reason != FailReason.None && reason != FailReason.Misconfigured) OnCastRejected?.Invoke(reason);

            ReleaseIndicator();
            isTargeting = false;
        }
        else
        {
            if (!canSelectUnit) return;
            SetSelected(SelectUnit());
        }
    }
    private void OnMoveCommand(InputAction.CallbackContext context)
    {
        ReleaseIndicator();
        isTargeting = false;

        Pointer pointer = Pointer.current;
        if (pointer == null) return;
        if (selectedUnit == null) return;

        Ray ray = m_Camera.ScreenPointToRay(pointer.position.ReadValue());
        if (Physics.Raycast(ray, out RaycastHit hit, 1000f, groundMask))
        {
            GameObject marker = moveClickPool.Get();
            StartCoroutine(ShowMarker(marker, hit));

            // changed: Move cannot interrupt cast, only Stop
            if (selectedUnit.ActionState == UAState.MoveToCast)
            {
                castingSystem.CancelCast();
            }
            if (!selectedUnit.CanMove)
            {
                // Buffer the order; Update applies it when movement is allowed again
                pendingMovePoint = hit.point;
                hasPendingMove = true;
                return;
            }

            hasPendingMove = false;
            movementSystem.MoveTowards(selectedUnit, hit.point);
            selectedUnit.ActionState = UAState.Moving;
        }
    }
    private void OnStopCommand(InputAction.CallbackContext context)
    {
        if (selectedUnit == null) return;

        switch (selectedUnit.ActionState)
        {
            case UAState.Moving:
                //if (playerUnit.NavAgent.hasPath) { playerUnit.NavAgent.ResetPath(); }
                movementSystem.Stop(selectedUnit);
                break;
            case UAState.PreCasting:
                castingSystem.CancelCast();
                break;
            case UAState.MoveToCast:
                movementSystem.Stop(selectedUnit);
                castingSystem.CancelCast();
                break;
        }
    }
    #endregion

    #region Test Demo
    // 16/12: temp for demo
    [SerializeField] Unit bossUnit;
    private bool restartable;
    void SetRestartable()
    {
        restartable = true;
    }
    private void OnResetCommand(InputAction.CallbackContext context)
    {
        if (restartable) SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }
    #endregion

    #region Indicator related
    private readonly Dictionary<TargetingIndicator, TargetingIndicator> indicators = new();
    private bool isTargeting;
    private AbilityDefinition aimedAbility;

    // TODO: change from LinearTargeting to general targeting to accommodate future targeting types.
    //private LinearTargeting activeIndicator;
    private TargetingIndicator activeIndicator;

    void ShowIndicator(AbilityDefinition ability)
    {
        if (isTargeting) return;
        // TODO: targeting display should only be available if the spell is castable (not on cooldown)
        if (selectedUnit.ActionState == UAState.PreCasting) return;

        float radius = ability.maxCastRange;
        TargetingIndicator prefab = ability.indicatorPrefab;

        if (prefab != null)
        {
            if (!indicators.TryGetValue(prefab, out activeIndicator))
                indicators[prefab] = activeIndicator = Instantiate(prefab);

            activeIndicator.gameObject.SetActive(true);
            activeIndicator.Initialize(selectedUnit, ability, selectableMask);
            radius = activeIndicator.RingRadius(ability);
        }

        rangeRing.Show(selectedUnit.transform, radius);
        isTargeting = true;
        aimedAbility = ability;
    }
    private void ReleaseIndicator()
    {
        if (!isTargeting) return;   // targeted abilities have no activeIndicator

        if (activeIndicator != null) activeIndicator.gameObject.SetActive(false);
        activeIndicator = null;
        rangeRing.Hide();
        isTargeting = false;
    }
    void Update()
    {
        // Flush buffered move once the unit can move again
        if (hasPendingMove)
        {
            if (selectedUnit == null)
            {
                hasPendingMove = false;
            }
            else if (selectedUnit.CanMove)
            {
                hasPendingMove = false;
                movementSystem.MoveTowards(selectedUnit, pendingMovePoint);
                selectedUnit.ActionState = UAState.Moving;
            }
        }
        if (!isTargeting || activeIndicator == null) return;
        Ray ray = m_Camera.ScreenPointToRay(Pointer.current.position.ReadValue());
        if (Physics.Raycast(ray, out var hit, 500f, groundMask))
            //if (Physics.Raycast(ray, out var hit))
            activeIndicator.Tick(hit.point);
    }

    [SerializeField] private RangeIndicator rangeRing;   // scene instance, starts inactive

    #endregion

    #region Helper methods
    private IEnumerator ShowMarker(GameObject marker, RaycastHit hit)
    {
        marker.GetComponent<MoveMarker>().Play(hit.point, hit.normal);

        yield return new WaitForSeconds(markerClickSec);

        moveClickPool.Release(marker);
    }
    private void SetSelected(Unit unit)
    {
        // Unsubscribe from previous
        if (controlBindings.unit != null)
            controlBindings.unit.OnStateChanged -= controlBindings.handler;
        controlBindings = default;

        selectedUnit = unit;

        if (unit == null)
        {
            if (unitCircle != null)
                unitCircle.SetActive(false);
            return;
        }

        UpdateSelection(unit);

        Action<UAState> handler = state =>
        {
            if (state != UAState.Dead) return;
            SetSelected(null);          // also unsubscribes + hides circle

            // 09/12: added for demo
            restartable = true;
            OnUnitDies?.Invoke();
        };
        unit.OnStateChanged += handler;
        controlBindings = (unit, handler);
    }
    private Unit SelectUnit()
    {
        Pointer pointer = Pointer.current;
        if (pointer == null) return null;

        Ray ray = m_Camera.ScreenPointToRay(pointer.position.ReadValue());
        if (Physics.Raycast(ray, out RaycastHit hit, 1000f, selectableMask))
        {
            return hit.collider.GetComponentInParent<Unit>();
        }
        else { return null; }
    }
    private void UpdateSelection(Unit picked)
    {
        unitCircle.SetActive(true);
        unitCircle.transform.SetParent(picked.transform, false);
        unitCircle.transform.localPosition = new Vector3(0f, groundOffset, 0f);
        unitCircle.transform.localRotation = Quaternion.identity;
    }

    private void CreateClickPool()
    {
        moveClickPool = new ObjectPool<GameObject>(
                createFunc: () => Instantiate(moveClickPrefab),
                actionOnGet: go => go.SetActive(true),
                actionOnRelease: go => go.SetActive(false),
                actionOnDestroy: go => DestroyImmediate(go),
                defaultCapacity: 5, maxSize: 20);

        //linearTargetPool = new ObjectPool<GameObject>(
        //        createFunc: () => Instantiate(linearTargetPrefab),
        //        actionOnGet: go => go.SetActive(true),
        //        actionOnRelease: go => go.SetActive(false),
        //        actionOnDestroy: go => DestroyImmediate(go),
        //        defaultCapacity: 1, maxSize: 2);
    }
    #endregion
}
