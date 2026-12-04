using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(menuName = "AI/Unit Action")]
public class UnitAction : ScriptableObject
{
    public CandidateSource candidateSource;
    public PositionKind positionKind;                 // only for PerPosition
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
}