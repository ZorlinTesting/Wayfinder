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
        GameObject prefab,
        Action<GameObject> onDestroyProjectile,
        Vector3 origin, Vector3 destination, float speed,
        float projectileRange, projectileType type = projectileType.maxRange)
    {
        Vector3 flatTarget = new Vector3(destination.x, origin.y, destination.z);
        // TODO: add handling for case flatTarget == origin, since LookRotation(zero) logs a warning.

        Quaternion rot = Quaternion.LookRotation(flatTarget - origin);
        transform.SetPositionAndRotation(origin, rot);   // immediate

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
