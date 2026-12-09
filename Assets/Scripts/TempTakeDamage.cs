using System;
using Unity.VisualScripting;
using UnityEngine;

public class TempTakeDamage : MonoBehaviour
{
    [SerializeField] private float damageAmount;
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        Unit u = gameObject.GetComponent<Unit>();
        u.Status.ApplyDamage(new HitInfo { amount = damageAmount, type = DamageType.HpChange });
    }

}
