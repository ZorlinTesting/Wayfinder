using Unity.Collections.Tests.CoreCLR.TestJobs;
using Unity.VisualScripting;
using UnityEngine;

public class HealthPickup : MonoBehaviour
{
    [SerializeField] private Transform cube;
    [SerializeField] private Vector3 rotation;
    [SerializeField] private float healAmount;

    // Update is called once per frame
    void Update()
    {
        cube.Rotate(new Vector3(rotation.x, rotation.y, rotation.z) * Time.deltaTime);
    }
    private void OnTriggerEnter(Collider other)
    {
        Unit u = other.GetComponentInParent<Unit>();
        if (u == null) return;
        HitInfo hit = new HitInfo { amount = healAmount, type = DamageType.HpChange };
        u.Status.ApplyHeal(hit);
        gameObject.SetActive(false);
    }
}
