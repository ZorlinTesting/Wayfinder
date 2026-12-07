using UnityEngine;

public enum ExecutorKind { Cast, Move, Idle }
public struct ActionRequest
{
    public ExecutorKind Kind;
    public AbilityDefinition Ability; public CastTarget Target;   // Cast
    public Vector3 Position; public float StopDistance;           // Move
    public float Duration;   // Idle
}
public enum ActionStatus { Running, Success, Failed, Interrupted }
public enum FailReason { None, CannotCast, NotReady, InvalidTarget, OutOfRange, Misconfigured, PathInvalid, RequirementsNotMet }  // + PathInvalid

public class ActionRunner : MonoBehaviour
{
    [SerializeField] Unit unit;
    [SerializeField] CastingSystem casting;
    [SerializeField] MovementSystem movement;

    CastOp castOp;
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
            case ExecutorKind.Move: movement.MoveTowards(unit, r.Position, r.StopDistance); unit.ActionState = UAState.Moving; break;
            case ExecutorKind.Idle: movement.Stop(unit); unit.ActionState = UAState.Idle; idleUntil = Time.time + r.Duration; break;
        }
    }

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
            case ExecutorKind.Move:
                s = movement.MoveStatus(unit);
                if (s == ActionStatus.Failed) reason = FailReason.PathInvalid;
                break;
            default: s = Time.time >= idleUntil ? ActionStatus.Success : ActionStatus.Running; break;
        }
        if (s == ActionStatus.Running) return;
        if (Current.Kind == ExecutorKind.Move) { movement.Stop(unit); unit.ActionState = UAState.Idle; }
        Finish(s, reason);
    }

    void Finish(ActionStatus s, FailReason r)
    {
        IsBusy = false; LastStatus = s; LastFailReason = r;
        Finished?.Invoke(s, r);
    }
}