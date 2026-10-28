using NUnit.Framework;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

public class NpcMover : MonoBehaviour
{
    [SerializeField] private List<Vector3> coordinates;
    [SerializeField] private Unit unit;
    private NavMeshAgent agent => unit.NavAgent;
    [SerializeField] private float waitAtPoint = 0f;   // optional pause per waypoint

    private int index;
    private float waitUntil;

    void Start()
    {
        if (coordinates.Count == 0) { enabled = false; return; }
        GoToCurrent();
    }

    void Update()
    {
        // don't override a cast in progress
        if (unit.actionState != UAState.Moving && unit.actionState != UAState.Idle) return;
        if (!unit.CanMove) return;

        bool arrived = !agent.pathPending
                       && agent.remainingDistance <= agent.stoppingDistance
                       && (!agent.hasPath || agent.velocity.sqrMagnitude < 0.01f);

        if (!arrived || Time.time < waitUntil) return;

        index = (index + 1) % coordinates.Count;
        GoToCurrent();
    }

    void GoToCurrent()
    {
        if (unit.NavAgent.SetDestination(coordinates[index]))
            unit.actionState = UAState.Moving;
        waitUntil = Time.time + waitAtPoint;
    }

}
