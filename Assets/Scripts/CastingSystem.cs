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
            castRoutine = StartCoroutine(CastRoutine(ability, caster, hit.point));
            castReference = (caster, castRoutine);
        }
    }
    private IEnumerator CastRoutine(AbilityDefinition ability, Unit caster, Vector3 target)
    {
        //isCasting = true;
        caster.actionState = UAState.PreCasting;
        caster.NavAgent.isStopped = true;

        yield return new WaitForSeconds(ability.windupTime);

        caster.actionState = UAState.CastingStart;

        yield return new WaitForSeconds(ability.castTime);

        SpawnProjectile(ability, caster, target);
        caster.readyAt[ability] = Time.time + ability.cooldownTime;

        yield return new WaitForSeconds(ability.recoveryTime);

        caster.NavAgent.isStopped = false;
        //isCasting = false;
        caster.actionState = caster.NavAgent.hasPath == true ? UAState.Moving : UAState.Idle;
    }

    private void SpawnProjectile(AbilityDefinition ability, Unit caster, Vector3 target)
    {
        ProjectileDefinition projectileObject = ability.associatedProjectile;

        projectileSystem.Spawn(projectileObject, caster.transform.position, target,
            casterRadius: 0.5f, owner: caster);
    }
    public void CancelCast()
    {
        if (castRoutine != null) { StopCoroutine(castRoutine); }
        castRoutine = null;
        castReference.caster.actionState = UAState.Idle;
        castReference.caster.NavAgent.isStopped = false;
    }
}
