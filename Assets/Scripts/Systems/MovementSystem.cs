using System.Collections;
using UnityEngine;
using UnityEngine.AI;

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
    public ActionStatus MoveStatus(Unit unit)
    {
        var a = unit.NavAgent;
        if (a.pathPending) return ActionStatus.Running;
        if (a.pathStatus == NavMeshPathStatus.PathInvalid) return ActionStatus.Failed;
        return a.remainingDistance <= a.stoppingDistance + 0.1f ? ActionStatus.Success : ActionStatus.Running;
    }
}
