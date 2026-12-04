using System;
using UnityEngine;

public enum projectileType { maxRange, clampedMaxRange}
public class ProjectileController : MonoBehaviour
{
    private GameObject _prefab;
    private Vector3 _destination;
    private float _speed = 4;
    private Rigidbody rb;
    private bool created;
    private Action<GameObject> destroyProjectile;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
    }

    public void CreateProjectile(
    GameObject prefab, Action<GameObject> onDestroyProjectile,
    Vector3 origin, Vector3 destination, float speed,
    float projectileRange,
    float casterRadius = 0.5f, float projectileRadius = 0.1f,
    projectileType type = projectileType.maxRange)
    {
        Vector3 flatDelta = new(destination.x - origin.x, 0f, destination.z - origin.z);
        float targetDist = flatDelta.magnitude;

        if (targetDist < 0.0001f)
        {
            Console.WriteLine("CreateProjectile: no direction (destination equals origin); cast cancelled.", this);
            return;
        }

        Vector3 flatDir = flatDelta / targetDist;
        Quaternion rot = Quaternion.LookRotation(flatDir);
        Vector3 spawnPos = origin + flatDir * (casterRadius + projectileRadius + 0.05f);

        transform.SetPositionAndRotation(spawnPos, rot);
        rb.position = spawnPos;
        rb.rotation = rot;
        Physics.SyncTransforms();

        destroyProjectile = onDestroyProjectile;
        _prefab = prefab;
        _speed = speed;

        switch (type)
        {
            case projectileType.clampedMaxRange:
                _destination = origin + flatDir * Mathf.Min(targetDist, projectileRange);
                break;
            case projectileType.maxRange:
                _destination = origin + flatDir * projectileRange;
                break;
        }

        created = true;
    }
#if changed_20261009
    public void CreateProjectile(
        GameObject prefab,
        Action<GameObject> onDestroyProjectile,
        Vector3 origin, Vector3 destination, float speed,
        float projectileRange, projectileType type = projectileType.maxRange)
    {
        Vector3 flatTarget = new Vector3(destination.x, origin.y, destination.z);
        // TODO: add handling for case flatTarget == origin, since LookRotation(zero) logs a warning.

        Quaternion rot = Quaternion.LookRotation(flatTarget - origin);
        transform.SetPositionAndRotation(origin, rot);   // immediate
        // TODO: create projectile outside the body of the caster unit
        // this transform should not spawn in caster.origin

        rb.position = origin;
        rb.rotation = rot;
        Physics.SyncTransforms();                        // optional, if still stale

        //rb.rotation = Quaternion.LookRotation(destination - origin);
        destroyProjectile = onDestroyProjectile;

        //_destination = new Vector3 (destination.x, origin.y, destination.z);
        _prefab = prefab;
        _speed = speed;


        switch (type)
        {
            case projectileType.clampedMaxRange:
                Vector3 toTarget = flatTarget - origin;
                float dist = Mathf.Min(toTarget.magnitude, projectileRange);
                _destination = origin + toTarget.normalized * dist;

                break;
            case projectileType.maxRange:
                Vector3 dir = (flatTarget - origin).normalized;
                _destination = origin + dir * projectileRange;
                break;
        }
        created = true;
    }
#endif
    private void FixedUpdate()
    {
        Vector3 next = Vector3.MoveTowards(rb.position, _destination, _speed * Time.fixedDeltaTime);
        if (created)
        {
            rb.MovePosition(next);
        }
        if (next == _destination) // Comment: This is brittle, might need to change in the future.
        {
            created = false;
            destroyProjectile.Invoke(_prefab);
            //_prefab.SetActive(false);
        }
    }

}
