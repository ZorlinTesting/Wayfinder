using NUnit.Framework.Internal;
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

public struct CastTarget
{
    public Vector3 point;
    public Unit unit;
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
    IEnumerator ApproachThenCast(AbilityDefinition ability, Unit caster, CastTarget target)
    {
        var need = TargetRules.Resolve(ability);

        while (true)
        {
            // Refresh the target each frame so homing/unit targets are tracked
            var check = TargetRules.Validate(ability, caster, target);

            if (check == CastCheck.Ok) break;                       // in range: go cast
            if (check != CastCheck.OutOfRange) yield break;         // died, untargetable, etc.

            Vector3 dest = need == TargetNeed.Unit ? target.unit.transform.position : target.point;
            movementSystem.MoveTowards(caster, dest, ability.maxCastRange * 0.9f);
            caster.ActionState = UAState.MoveToCast;
            yield return null;
            if (!caster.CanCast) yield break;                       // stunned, new order issued, etc.
        }

        movementSystem.Stop(caster);
        yield return CastRoutine(ability, caster, target);
    }
    private IEnumerator CastRoutine(AbilityDefinition ability, Unit caster, CastTarget target)
    {

        caster.ActionState = UAState.PreCasting;
        caster.NavAgent.isStopped = true;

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
        }
        //caster.readyAt[ability] = Time.time + ability.cooldownTime;
        caster.Loadout.StartCooldown(ability);

        caster.ActionState = UAState.CastingRecovery;
        yield return new WaitForSeconds(ability.recoveryTime);

        ExitCast(caster);
        //caster.ExitCast();
    }

    public static void ExitCast(Unit caster)
    {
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
