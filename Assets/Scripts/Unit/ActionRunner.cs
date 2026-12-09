using UnityEngine;

public enum ExecutorKind { Cast, Move, Idle }
public struct ActionRequest
{
    public ExecutorKind Kind;
    public AbilityDefinition Ability; public CastTarget Target;   // Cast
    public Vector3 Position; public float StopDistance;           // Move
    public float Duration;   // Idle
    public MoveGoal Goal;     // Move
}
public struct MoveGoal
{
    public Vector3 Point;
    public Unit FollowUnit;          // when set, the destination tracks this unit
    public float StopDistance;
    public bool CompleteOnArrival;   // false: stay Running at the goal (Follow)

    public bool WantsFollow => (object)FollowUnit != null;   // was a follow goal (even if since destroyed)
    public bool IsLive => FollowUnit != null;                // follow goal and still alive (Unity null check)

    public static MoveGoal ToPoint(Vector3 p, float stop) =>
        new MoveGoal { Point = p, StopDistance = stop, CompleteOnArrival = true };

    public static MoveGoal Following(Unit u, float stop) =>
        new MoveGoal { FollowUnit = u, StopDistance = stop, CompleteOnArrival = false };
}
public enum ActionStatus { Running, Success, Failed, Interrupted }
public enum FailReason { None, CannotCast, NotReady, InvalidTarget, OutOfRange, Misconfigured, PathInvalid, RequirementsNotMet, TargetLost }  // + PathInvalid

public class ActionRunner : MonoBehaviour
{
    [SerializeField] Unit unit;
    [SerializeField] CastingSystem casting;
    [SerializeField] MovementSystem movement;

    CastOp castOp;
    const float FollowRepathInterval = 0.2f;
    float nextRepathAt;

    public bool IsBusy { get; private set; }
    public ActionRequest Current { get; private set; }
    public ActionStatus LastStatus { get; private set; }

    public bool Interruptible => unit.ActionState != UAState.PreCasting
                              && unit.ActionState != UAState.CastingStart
                              && unit.ActionState != UAState.CastingRecovery;

    public event System.Action<ActionStatus, FailReason> Finished;    // was Action<ActionStatus>
    public FailReason LastFailReason { get; private set; }
    float idleUntil;
    void Awake()
    {
        var obj = GameObject.Find("SystemsGO");
        casting = obj.GetComponent<CastingSystem>();
        movement = obj.GetComponent<MovementSystem>();
    }
    public void Begin(ActionRequest r)
    {
        if (IsBusy) Interrupt();
        Current = r; IsBusy = true;
        switch (r.Kind)
        {
            case ExecutorKind.Cast: castOp = casting.TryCast(r.Ability, unit, r.Target); break;
            //case ExecutorKind.Move: movement.MoveTowards(unit, r.Position, r.StopDistance); unit.ActionState = UAState.Moving; break;
            case ExecutorKind.Move:
                nextRepathAt = Time.time + FollowRepathInterval;
                movement.MoveTowards(unit, GoalPoint(r.Goal), r.Goal.StopDistance);
                unit.ActionState = UAState.Moving; break;

            case ExecutorKind.Idle: movement.Stop(unit); unit.ActionState = UAState.Idle; idleUntil = Time.time + r.Duration; break;
        }
    }
    static Vector3 GoalPoint(in MoveGoal g) => g.IsLive ? g.FollowUnit.transform.position : g.Point;

    public void Interrupt()
    {
        if (!IsBusy) return;
        switch (Current.Kind)
        {
            case ExecutorKind.Cast: casting.Cancel(castOp); break;
            case ExecutorKind.Move: movement.Stop(unit); unit.ActionState = UAState.Idle; break;
        }
        Finish(ActionStatus.Interrupted, FailReason.None);
    }

    void Update()
    {
        if (!IsBusy) return;
        ActionStatus s; FailReason reason = FailReason.None;
        switch (Current.Kind)
        {
            case ExecutorKind.Cast: s = castOp.Status; reason = castOp.Reason; break;
            //case ExecutorKind.Move:
            //    s = movement.MoveStatus(unit);
            //    if (s == ActionStatus.Failed) reason = FailReason.PathInvalid;
            //    break;
            case ExecutorKind.Move: s = TickMove(out reason); break;

            default: s = Time.time >= idleUntil ? ActionStatus.Success : ActionStatus.Running; break;
        }
        if (s == ActionStatus.Running) return;
        if (Current.Kind == ExecutorKind.Move) { movement.Stop(unit); unit.ActionState = UAState.Idle; }
        Finish(s, reason);
    }
    ActionStatus TickMove(out FailReason reason)
    {
        reason = FailReason.None;
        var g = Current.Goal;

        if (g.WantsFollow)
        {
            if (!g.IsLive || g.FollowUnit.Status.IsDead) { reason = FailReason.TargetLost; return ActionStatus.Failed; }
            if (Time.time >= nextRepathAt)
            {
                nextRepathAt = Time.time + FollowRepathInterval;
                movement.MoveTowards(unit, g.FollowUnit.transform.position, g.StopDistance);   // skips if barely changed
            }
        }

        var ms = movement.MoveStatus(unit);
        if (ms == ActionStatus.Failed) { reason = FailReason.PathInvalid; return ActionStatus.Failed; }

        if (g.WantsFollow)   // standing at the goal should look idle, not walking
            unit.ActionState = ms == ActionStatus.Success ? UAState.Idle : UAState.Moving;

        return (ms == ActionStatus.Success && g.CompleteOnArrival) ? ActionStatus.Success : ActionStatus.Running;
    }

    void Finish(ActionStatus s, FailReason r)
    {
        IsBusy = false; LastStatus = s; LastFailReason = r;
        Finished?.Invoke(s, r);
    }
}