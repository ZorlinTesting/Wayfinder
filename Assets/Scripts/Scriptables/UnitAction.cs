using System.Collections.Generic;
using UnityEngine;

public enum CandidateSource { PerAbilityTarget, PerPosition, None }
public enum PositionKind { SafePoint, PatrolPoint, Order }          // used when CandidateSource.PerPosition
public enum AnchorMode { None, SpawnPosition }             // scene override = call Unit.SetAnchor()

/// One thing the brain could do, scored by its action's considerations. Built by the brain (batch 3).
public struct Candidate
{
    public UnitAction Action;
    public AbilityInfo Ability;   // PerAbilityTarget only
    public UnitInfo Target;       // PerAbilityTarget only
    public Vector3 Position;      // PerPosition only
    public OrderInfo Order;    // Order candidates only
}
[CreateAssetMenu(menuName = "AI/Unit Action")]
public class UnitAction : ScriptableObject
{
    public CandidateSource candidateSource;
    public PositionKind positionKind;                 // only for PerPosition
    public OrderMode orderMode;     // only used when positionKind == Order
    public ExecutorKind executor;                     // Cast / Move (Idle added in batch 3)
    public float moveStopDistance = 0.5f;             // Move executor
    public float weight = 1f;                         // overall priority scale
    public List<Consideration> considerations = new();

    /// Product of consideration scores with the standard compensation, so actions
    /// with more considerations aren't penalized. Any 0 vetoes the candidate.
    public float Score(UnitContext ctx, in Candidate c)
    {
        float result = 1f;
        for (int i = 0; i < considerations.Count; i++)
        {
            result *= considerations[i].Evaluate(ctx, c);
            if (result <= 0f) return 0f;
        }
        int n = considerations.Count;
        if (n > 1) result += (1f - result) * (1f - 1f / n) * result;
        return result * weight;
    }
    void OnValidate()               // catches source/executor mismatches (a null-reference trap otherwise)
    {
        bool ok = candidateSource switch
        {
            CandidateSource.PerAbilityTarget => executor == ExecutorKind.Cast,
            CandidateSource.PerPosition => executor == ExecutorKind.Move,
            _ => executor == ExecutorKind.Idle
        };
        if (!ok) Debug.LogWarning($"{name}: executor {executor} doesn't match candidateSource {candidateSource}", this);
    }
}