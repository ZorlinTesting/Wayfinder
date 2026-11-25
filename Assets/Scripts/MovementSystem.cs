using UnityEngine;
using System.Collections;

public class MovementSystem : MonoBehaviour
{
    [SerializeField] private float defaultStoppingDistance = 0f;   // whatever your normal move-order value is

    public void MoveTowards(Unit unit, Vector3 point, float stopDistance = 0f )
    {
        var agent = unit.NavAgent;
        agent.isStopped = false;
        agent.stoppingDistance = stopDistance;

        // Avoid recomputing the path every frame if the destination barely changed
        if ((agent.destination - point).sqrMagnitude > 0.01f)
            agent.SetDestination(point);
    }

    public void Stop(Unit unit)
    {
        var agent = unit.NavAgent;
        agent.isStopped = true;
        agent.ResetPath();
        agent.stoppingDistance = defaultStoppingDistance;   // restore for ordinary moves
    }
}
