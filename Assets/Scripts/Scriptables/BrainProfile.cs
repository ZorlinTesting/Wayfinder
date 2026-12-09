using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(menuName = "AI/Brain Profile")]
public class BrainProfile : ScriptableObject
{
    public List<UnitAction> actions = new();

    [Header("Perception")]
    public float senseRadius = 20f;
    public float probeRadius = 8f;        // hostile inside this -> safe points computed
    public float safePointRing = 6f;
    public int safePointCount = 8;

    [Header("Anchor")]
    public AnchorMode anchorMode = AnchorMode.None;
    public float patrolRadius = 10f;
    public float leashRadius = 15f;

    [Header("Orders")]
    public float orderArrivalRadius = 1.5f;   // ComeHere resolves when the unit is this close to the point
    
    [Header("Decision")]
    public float decisionInterval = 0.15f;
    [Tooltip("Current choice's score is multiplied by (1 + this) when compared.")]
    public float commitBonus = 0.15f;
    public float positionTolerance = 1.5f;     // two position candidates this close count as the same choice
    public float failureBlacklistTime = 0.5f;
}