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

    private Coroutine castRoutine;
    private (Unit caster, Coroutine castRoutine) castReference = new ();
    private Camera m_Camera;
    void Awake()
    {
        m_Camera = Camera.main;
    }
    public void TryCast(AbilityDefinition ability, Unit caster)
    {
        if (caster.actionState == UAState.PreCasting ||
            caster.actionState == UAState.CastingStart ||
            caster.actionState == UAState.CastingRecovery)
            return;

        if (caster.readyAt.TryGetValue(ability, out float t) && Time.time < t) return;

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
            Debug.Log($"Unit position: {target.unit.transform.position}");
            bool homing = ability.associatedProjectile.projectileType == ProjectileTargetType.Homing;
            if (homing && (target.unit == null || !target.unit.IsTargetable)) return;

            castRoutine = StartCoroutine(CastRoutine(ability, caster, target));
            castReference = (caster, castRoutine);
        }
    }
    private IEnumerator CastRoutine(AbilityDefinition ability, Unit caster, CastTarget target)
    {
        if (ability.associatedProjectile.projectileType == ProjectileTargetType.Homing && target.unit == null)
        {
            ExitCast(caster);
            yield break;
        }
        //isCasting = true;
        caster.actionState = UAState.PreCasting;
        caster.NavAgent.isStopped = true;

        yield return new WaitForSeconds(ability.windupTime);

        caster.actionState = UAState.CastingStart;

        yield return new WaitForSeconds(ability.castTime);

        bool homing = ability.associatedProjectile.projectileType == ProjectileTargetType.Homing;
        if (homing && (target.unit == null || !target.unit.IsTargetable))
        {
            ExitCast(caster);      // fizzle: no projectile, no cooldown spent
            yield break;
        }

        SpawnProjectile(ability, caster, target);
        caster.readyAt[ability] = Time.time + ability.cooldownTime;

        caster.actionState = UAState.CastingRecovery;
        yield return new WaitForSeconds(ability.recoveryTime);

        ExitCast(caster);
    }
    private void ExitCast(Unit caster)
    {
        caster.NavAgent.isStopped = false;
        caster.actionState = caster.NavAgent.hasPath == true ? UAState.Moving : UAState.Idle;
    }

    private void SpawnProjectile(AbilityDefinition ability, Unit caster, CastTarget target)
    {
        ProjectileDefinition projectileObject = ability.associatedProjectile;

        projectileSystem.Spawn(projectileObject, caster.transform.position, target, owner: caster);
    }
    public void CancelCast()
    {
        if (castRoutine != null) { StopCoroutine(castRoutine); }
        castRoutine = null;
        castReference.caster.actionState = UAState.Idle;
        castReference.caster.NavAgent.isStopped = false;
    }
}
