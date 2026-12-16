using NUnit.Framework.Internal;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq.Expressions;
using TMPro;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.Pool;
using UnityEngine.UIElements;
using UnityEngine.Windows;
using static UnityEngine.GraphicsBuffer;

[Serializable]
public struct CastTarget
{
    public Vector3 point;
    public Unit unit;
}

public class CastOp
{
    public Unit Caster;
    public ActionStatus Status = ActionStatus.Running;
    public FailReason Reason;
    public Coroutine Routine;
    public void End(ActionStatus s, FailReason r = FailReason.None)
    { if (Status == ActionStatus.Running) { Status = s; Reason = r; } }   // first outcome wins
}
public class CastingSystem : MonoBehaviour
{
    [SerializeField] private ProjectileSystem projectileSystem;
    [SerializeField] private AreaSystem areaSystem;
    [SerializeField] private MovementSystem movementSystem;

    private Coroutine castRoutine;
    private (Unit caster, Coroutine castRoutine) castReference = new ();
    private Camera m_Camera;

    void Awake()
    {
        m_Camera = Camera.main;
    }
#if changed_20261203
    public void TryCast(AbilityDefinition ability, Unit caster)
    {
        if (!caster.CanCast) return;

        //var cd = caster.Loadout.cooldowns.Find(c => c.abilityName == ability);
        //if (caster.Loadout.readyAt.TryGetValue(ability, out float t) && Time.time < t) return;
        //if (Time.time < cd.readyAt) return;

        int slot = caster.Loadout.IndexOf(ability);
        if (slot < 0 || !caster.Loadout.IsReady(slot)) return;      // TryCast

        Pointer pointer = Pointer.current;
        if (pointer == null) return;

        Ray ray = m_Camera.ScreenPointToRay(pointer.position.ReadValue());
        //if (Physics.Raycast(ray, out RaycastHit hit, 200f, groundMask))
        if (Physics.Raycast(ray, out RaycastHit hit))
        {
            CastTarget target = new CastTarget
            {
                point = hit.point,
                unit = hit.collider.GetComponentInParent<Unit>()
            };

            switch (TargetRules.Validate(ability, caster, target))
            {
                case CastCheck.Ok: break;
                case CastCheck.InvalidTarget:
                    Debug.Log($"Unit is not a valid target");
                    return;
                case CastCheck.OutOfRange:
                    Debug.Log($"Target unit is out of range");
                    if (ability.abilityRangeType == AbilityRangeType.MoveThenCast)
                    {
                        castRoutine = StartCoroutine(ApproachThenCast(ability, caster, target));
                        castReference = (caster, castRoutine);
                    }

                    return;   // note: return, never fall through                default: Debug.LogError($"{ability.name} misconfigured"); return;
            }
            castRoutine = StartCoroutine(CastRoutine(ability, caster, target));
            castReference = (caster, castRoutine);
        }
    }
#endif
    // Core: no input coupling. The AI calls this directly.
    public CastOp TryCast(AbilityDefinition ability, Unit caster, CastTarget target)
    {
        var op = new CastOp { Caster = caster };

        FailReason reason = CheckReady(ability, caster);
        if (reason != FailReason.None) { op.End(ActionStatus.Failed, reason); return op; }

        //if (!caster.CanCast) { op.End(ActionStatus.Failed, FailReason.CannotCast); return op; }

        //int slot = caster.Loadout.IndexOf(ability);
        //if (slot < 0 || !caster.Loadout.IsReady(slot)) { op.End(ActionStatus.Failed, FailReason.NotReady); return op; }

        switch (TargetRules.Validate(ability, caster, target))
        {
            case CastCheck.Ok:
                if (!CheckRequirements(ability, caster, target.unit)) { op.End(ActionStatus.Failed, FailReason.RequirementsNotMet); return op; }
                PayCosts(ability, caster);
                op.Routine = StartCoroutine(CastRoutine(ability, caster, target, op)); break;
            case CastCheck.OutOfRange when ability.abilityRangeType == AbilityRangeType.MoveThenCast:
                if (!CheckRequirements(ability, caster, target.unit)) { op.End(ActionStatus.Failed, FailReason.RequirementsNotMet); return op; }

                op.Routine = StartCoroutine(ApproachThenCast(ability, caster, target, op)); break;
            case CastCheck.OutOfRange: op.End(ActionStatus.Failed, FailReason.OutOfRange); break;
            case CastCheck.InvalidTarget: op.End(ActionStatus.Failed, FailReason.InvalidTarget); break;
            default: op.End(ActionStatus.Failed, FailReason.Misconfigured); break;
        }
        return op;
    }

    // Player wrapper: same behavior as before.
    public FailReason TryCast(AbilityDefinition ability, Unit caster)
    {
        Pointer pointer = Pointer.current;
        if (pointer == null) return FailReason.Misconfigured;
        Ray ray = m_Camera.ScreenPointToRay(pointer.position.ReadValue());
        if (!Physics.Raycast(ray, out RaycastHit hit)) return FailReason.InvalidTarget;

        var op = TryCast(ability, caster, new CastTarget { point = hit.point, unit = hit.collider.GetComponentInParent<Unit>() });
        if (op.Routine != null) { castRoutine = op.Routine; castReference = (caster, op.Routine); }
        else Debug.Log($"Cast failed: {op.Reason}");

        return op.Reason;
    }
    public FailReason CheckReady(AbilityDefinition ability, Unit caster)
    {
        if (ability == null || caster == null) return FailReason.Misconfigured;
        if (!caster.CanCast) return FailReason.CannotCast;

        int slot = caster.Loadout.IndexOf(ability);
        if (slot < 0) return FailReason.Misconfigured;   // was NotReady
        return caster.Loadout.IsReady(slot) ? FailReason.None : FailReason.NotReady;
    }
    public void Cancel(CastOp op)
    {
        if (op.Status != ActionStatus.Running) return;
        if (op.Routine != null) StopCoroutine(op.Routine);
        op.End(ActionStatus.Interrupted);
        ExitCast(op.Caster);
    }

    IEnumerator ApproachThenCast(AbilityDefinition ability, Unit caster, CastTarget target, CastOp op)
    {
        var need = TargetRules.Resolve(ability);

        while (true)
        {
            // Refresh the target each frame so homing/unit targets are tracked
            var check = TargetRules.Validate(ability, caster, target);

            if (check == CastCheck.Ok) break;                       // in range: go cast
            //if (check != CastCheck.OutOfRange) yield break;         // died, untargetable, etc.
            if (check != CastCheck.OutOfRange) { op.End(ActionStatus.Failed, FailReason.InvalidTarget); yield break; }

            Vector3 dest = need == TargetNeed.Unit ? target.unit.transform.position : target.point;
            movementSystem.MoveTowards(caster, dest, ability.maxCastRange * 0.9f);
            caster.ActionState = UAState.MoveToCast;
            yield return null;
            //if (!caster.CanCast) yield break;                       
            // stunned, new order issued, etc.
            if (!caster.CanCast) { op.End(ActionStatus.Interrupted); yield break; }
        }

        movementSystem.Stop(caster);
        PayCosts(ability, caster);
        yield return CastRoutine(ability, caster, target, op);
    }
    private IEnumerator CastRoutine(AbilityDefinition ability, Unit caster, CastTarget target, CastOp op)
    {

        caster.ActionState = UAState.PreCasting;
        caster.NavAgent.isStopped = true;

        caster.NavAgent.updateRotation = false;   // we own rotation until ExitCast
        yield return FaceTarget(caster, target, ability.windupTime);

        // Gameplay owns timing; animation is scaled to fit it.
        float totalDuration = ability.windupTime + ability.castTime; // adjust to your definition
        caster.Animation.PlayCast(ability, totalDuration);

        yield return new WaitForSeconds(ability.windupTime);

        caster.ActionState = UAState.CastingStart;

        yield return new WaitForSeconds(ability.castTime);

        var check = TargetRules.Validate(ability, caster, target);
        if (check == CastCheck.InvalidTarget)
        {
            //caster.ExitCast();
            ExitCast(caster);   // fizzle: no projectile, no cooldown spent
            op.End(ActionStatus.Failed, FailReason.InvalidTarget);
            yield break;
        }

        // COMMENT: this should not be here permanently
        // Ability effects should be its own system to allow for compound abilities
        switch (ability.abilityTargetType)
        {
            case AbilityTargetType.Linear:
                SpawnProjectile(ability, caster, target);
                break;
            case AbilityTargetType.Area:
                SpawnArea(ability, caster, target);
                break;
            case AbilityTargetType.Flash:
                BlinkUnit(ability, caster, target);
                break;
            case AbilityTargetType.Targeted:
                ApplyTargeted(ability, caster, target);
                break;
        }
        //caster.readyAt[ability] = Time.time + ability.cooldownTime;
        caster.Loadout.StartCooldown(ability);

        caster.ActionState = UAState.CastingRecovery;
        yield return new WaitForSeconds(ability.recoveryTime);

        ExitCast(caster);
        op.End(ActionStatus.Success);
    }
    IEnumerator FaceTarget(Unit caster, CastTarget target, float maxTime)
    {
        float turnTime = Mathf.Min(0.12f, maxTime);
        Vector3 dir = SpatialUtil.AimDirection(caster.transform.position, target.point);
        if (dir == Vector3.zero) yield break; if (dir.sqrMagnitude < 0.0001f) yield break;
        var from = caster.transform.rotation;
        var to = Quaternion.LookRotation(dir);
        for (float t = 0f; t < turnTime; t += Time.deltaTime)
        {
            caster.transform.rotation = Quaternion.Slerp(from, to, t / turnTime);
            yield return null;
        }
        caster.transform.rotation = to;
    }

    private bool CheckRequirements(AbilityDefinition ability, Unit caster, Unit target)
        => CastRules.AllMet(ability, caster, target);

    private void PayCosts(AbilityDefinition ability, Unit caster)
    {
        if (ability.castRequirements == null) return;
        foreach (var req in ability.castRequirements)
        {
            switch (req.reqType)
            {
                case RequirementType.healthCost:
                    caster.Status.ApplyDamage(new HitInfo
                    { source = caster, amount = req.health, type = DamageType.HpChange });
                    break;
                    // TODO(mana): case RequirementType.manaCost: caster.Status.Mana -= req.mana; break;
            }
        }
    }
    public static void ExitCast(Unit caster)
    {
        caster.NavAgent.updateRotation = true;
        caster.NavAgent.isStopped = false;
        caster.ActionState = caster.NavAgent.hasPath == true ? UAState.Moving : UAState.Idle;
    }

    private void SpawnProjectile(AbilityDefinition ability, Unit caster, CastTarget target)
    {
        projectileSystem.Spawn(ability, caster, target);
    }
    private void SpawnArea(AbilityDefinition ability, Unit caster, CastTarget target)
    {
        areaSystem.Spawn(ability, caster, target);
    }
    private void ApplyTargeted(AbilityDefinition ability, Unit caster, CastTarget target)
    {
        var p = ability.associatedTargeted;
        //if (valid && TargetRules.IsValid(p.target, p.team, p.Friendly)) TargetRules.ApplyHit(p, p.target);  // revalidate team at impact
        if (TargetRules.IsValid(target.unit, caster.Team, ability.associatedTargeted.targetUnit))
        {
            var ctx = new EffectContext
            {
                owner = caster,
                targetUnit = target.unit,
                chainDepth = 0,
                castPoint = caster.transform.position,

                // TODO: update level → rank logic
                abilityRank = caster.Status.Level
            };
            EffectRunner.ApplyAll(ability.associatedTargeted.onHit, ctx);
        }
    }

    // temporary test
    private void BlinkUnit(AbilityDefinition ability, Unit caster, CastTarget target)
    {
        //caster.NavAgent.SetDestination(target.point);
        caster.transform.position = target.point;
        caster.NavAgent.SetDestination(target.point);
    }
    public void CancelCast()
    {
        if (castRoutine != null) { StopCoroutine(castRoutine); }
        castRoutine = null;
        castReference.caster.ActionState = UAState.Idle;
        castReference.caster.NavAgent.isStopped = false;
    }

    //bool HasValidTarget(AbilityDefinition ability, CastTarget target)
    //{
    //    if (ability.abilityTargetType != AbilityTargetType.Linear) return true;   // Area: point or unit both fine
    //    var proj = ability.associatedProjectile;
    //    if (proj == null) return false;                                           // misconfigured asset
    //    if (proj.projectileType != ProjectileTargetType.Homing) return true;
    //    return target.unit != null && target.unit.IsTargetable;
    //}


}
