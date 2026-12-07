using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.AI;

public class UnitBrain : MonoBehaviour
{
    [SerializeField] Unit unit;
    [SerializeField] UnitSensor sensor;
    [SerializeField] ActionRunner runner;
    [SerializeField] bool debugOverlay = true;
    private bool alive = true;
    struct Choice
    {
        public UnitAction Action; public AbilityDefinition Ability; public Unit Target; public Vector3 Position;
        public bool Matches(in Choice o, float tol) =>
            Action == o.Action && Ability == o.Ability && Target == o.Target
            && DistanceUtil.GroundSqrDistance(Position, o.Position) <= tol * tol;
    }

    BrainProfile profile;
    Choice current; bool hasCurrent;
    float nextDecisionAt;

    // per-decision scratch
    Candidate best; float bestScore;
    readonly List<Vector3> posBuffer = new();
    readonly List<(Choice choice, float until)> blacklist = new();

    // debug
    readonly List<(string label, float score)> trace = new();
    string debugText = "";
    readonly StringBuilder sb = new();

    void Reset()
    {
        unit = GetComponentInParent<Unit>();
        sensor = GetComponentInParent<UnitSensor>();
        runner = GetComponentInParent<ActionRunner>();
    }

    void OnEnable() => runner.Finished += OnActionFinished;
    void OnDisable() => runner.Finished -= OnActionFinished;

    void Start()
    {
        profile = unit.def.brainProfile;
        unit.Brain = this;
        if (profile == null) { enabled = false; return; }                         // player units have no brain
        nextDecisionAt = Time.time + Random.value * profile.decisionInterval;     // jitter so agents don't tick together
    }

    void Update()
    {
        if (!alive) return;
        if (Time.time < nextDecisionAt) return;
        nextDecisionAt = Time.time + profile.decisionInterval;
        if (runner.IsBusy && !runner.Interruptible) return;                       // never cut off a cast
        Decide();
    }

    void OnActionFinished(ActionStatus status, FailReason reason)
    {
        if (status == ActionStatus.Interrupted) return;
        if (status == ActionStatus.Failed && hasCurrent)
            blacklist.Add((current, Time.time + profile.failureBlacklistTime));
        hasCurrent = false;
        nextDecisionAt = 0f;                                                      // re-decide next frame
    }

    void Decide()
    {
        blacklist.RemoveAll(b => b.until <= Time.time);
        trace.Clear();
        bestScore = 0f; best = default;

        var ctx = sensor.Snapshot();
        foreach (var a in profile.actions)
        {
            switch (a.candidateSource)
            {
                case CandidateSource.PerAbilityTarget: GenAbilityCandidates(a, ctx); break;
                case CandidateSource.PerPosition: GenPositionCandidates(a, ctx); break;
                default: Consider(new Candidate { Action = a }, ctx); break;
            }
        }

        if (bestScore <= 0f)                                                      // nothing worth doing
        {
            if (runner.IsBusy) runner.Interrupt();
            hasCurrent = false;
            BuildDebug(ctx);
            return;
        }

        var choice = ToChoice(best);
        BuildDebug(ctx);
        if (hasCurrent && runner.IsBusy && choice.Matches(current, profile.positionTolerance)) return;   // keep going

        current = choice; hasCurrent = true;
        runner.Begin(ToRequest(best));
    }
    public void Dies()
    {
        alive = !alive;
    }

    // ---- candidate generation ----

    void GenAbilityCandidates(UnitAction a, UnitContext ctx)
    {
        foreach (var ab in ctx.Abilities)
        {
            if (!ab.Ready) continue;   // the executor refuses unready abilities, so don't generate them
            foreach (var t in ctx.Others)
            {
                if (t.Relation != Relation.Hostile) continue;
                var target = new CastTarget { unit = t.Unit, point = t.Unit.transform.position };   // no lead prediction (yet)
                var check = TargetRules.Validate(ab.Ability, unit, target);
                bool ok = check == CastCheck.Ok
                       || (check == CastCheck.OutOfRange && ab.Ability.abilityRangeType == AbilityRangeType.MoveThenCast);
                if (!ok) continue;
                Consider(new Candidate { Action = a, Ability = ab, Target = t }, ctx);
            }
        }
    }

    void GenPositionCandidates(UnitAction a, UnitContext ctx)
    {
        posBuffer.Clear();
        bool keepCurrent = hasCurrent && runner.IsBusy && current.Action == a;
        if (keepCurrent) posBuffer.Add(current.Position);       // re-score the in-progress destination so commitment holds

        if (a.positionKind == PositionKind.SafePoint) posBuffer.AddRange(ctx.SafePoints);
        else if (!keepCurrent) GatherPatrolPoints(ctx);          // keep the current patrol point until reached

        foreach (var p in posBuffer) Consider(new Candidate { Action = a, Position = p }, ctx);
    }

    void GatherPatrolPoints(UnitContext ctx)
    {
        if (!ctx.HasAnchor) return;
        for (int i = 0; i < 4; i++)
        {
            Vector2 r = Random.insideUnitCircle * profile.patrolRadius;
            Vector3 p = ctx.Anchor + new Vector3(r.x, 0f, r.y);
            if (NavMesh.SamplePosition(p, out var hit, 2f, NavMesh.AllAreas)
                && DistanceUtil.GroundDistance(ctx.Position, hit.position) > 2f)
                posBuffer.Add(hit.position);
        }
    }

    // ---- scoring ----

    void Consider(in Candidate c, UnitContext ctx)
    {
        var choice = ToChoice(c);
        foreach (var b in blacklist) if (b.choice.Matches(choice, profile.positionTolerance)) return;

        float s = c.Action.Score(ctx, c);
        if (hasCurrent && runner.IsBusy && choice.Matches(current, profile.positionTolerance))
            s *= 1f + profile.commitBonus;

        if (debugOverlay) trace.Add((Label(c), s));
        if (s > bestScore) { bestScore = s; best = c; }
    }

    static Choice ToChoice(in Candidate c) => new Choice
    { Action = c.Action, Ability = c.Ability.Ability, Target = c.Target.Unit, Position = c.Position };

    ActionRequest ToRequest(in Candidate c)
    {
        switch (c.Action.executor)
        {
            case ExecutorKind.Cast:
                return new ActionRequest
                {
                    Kind = ExecutorKind.Cast,
                    Ability = c.Ability.Ability,
                    Target = new CastTarget { unit = c.Target.Unit, point = c.Target.Unit.transform.position }
                };
            case ExecutorKind.Move:
                return new ActionRequest { Kind = ExecutorKind.Move, Position = c.Position, StopDistance = c.Action.moveStopDistance };
            default:
                return new ActionRequest { Kind = ExecutorKind.Idle, Duration = profile.decisionInterval };
        }
    }

    // ---- debug ----

    static string Label(in Candidate c) =>
        c.Ability.Ability != null ? $"{c.Action.name}: {c.Ability.Ability.name} -> {c.Target.Unit.name}"
        : c.Action.candidateSource == CandidateSource.PerPosition ? $"{c.Action.name}: ({c.Position.x:0},{c.Position.z:0})"
        : c.Action.name;

    void BuildDebug(UnitContext ctx)
    {
        if (!debugOverlay) return;
        sb.Clear();
        trace.Sort((x, y) => y.score.CompareTo(x.score));
        for (int i = 0; i < Mathf.Min(4, trace.Count); i++)
            sb.AppendLine($"{(i == 0 && bestScore > 0f ? "> " : "  ")}{trace[i].score:0.00}  {trace[i].label}");
        if (bestScore > 0f)                                    // consideration scores for the winner
            foreach (var cons in best.Action.considerations)
                sb.AppendLine($"     {cons.input}: {cons.Evaluate(ctx, best):0.00}");
        debugText = sb.ToString();
    }

    void OnGUI()
    {
        if (!debugOverlay || Camera.main == null || string.IsNullOrEmpty(debugText)) return;
        Vector3 sp = Camera.main.WorldToScreenPoint(unit.transform.position + Vector3.up * 2.5f);
        if (sp.z < 0f) return;
        GUI.Label(new Rect(sp.x - 120f, Screen.height - sp.y - 60f, 360f, 120f), debugText);
    }
}