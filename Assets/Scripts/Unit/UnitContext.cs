using System.Collections.Generic;
using UnityEngine;

public enum Relation { Hostile, Ally }

public struct UnitInfo
{
    public Unit Unit;
    public Relation Relation;
    public float Distance;   // ground, center to center (matches TargetRules)
    public float Health01;
    public float Threat;     // aggro fence: always 0 for now (hook: UnitStatus.OnDamaged)
    // FUTURE: status tags/markers so ability-applied signals can influence ally-aware scoring
}

public struct AbilityInfo
{
    public int Slot;
    public AbilityDefinition Ability;
    public bool Ready;
    public float Remaining;
    public float Range;
    public float PickPriority;
}
/// Snapshot of one active order, as the brain sees it. Valid = false means no active order in that slot.
public struct OrderInfo
{
    public bool Valid;
    public OrderMode Mode;
    public int Version;
    public Vector3 Goal;          // ComeHere: the point. Follow: the issuer's current position.
    public Unit FollowUnit;       // Follow only
    public float Distance;        // ground distance from this unit to the goal
    public float Age;             // seconds since the goal was set
    public float Remaining;       // seconds until expiry
}

/// Reused snapshot (class, not struct) so snapshots don't allocate. Valid until the next Snapshot().
public class UnitContext
{
    // Self
    public Unit Self;
    public Vector3 Position;
    public float HealthPercent;
    public bool PlayerInvite;
    public bool HasAnchor;
    public Vector3 Anchor;
    public float DistanceFromAnchor;
    //public bool IsInvited;
    //public Unit InviteSource;
    //public float DistanceFromInviter;

    // NOTE: all current agent abilities are offensive. When non-offensive abilities
    // (heals, blinks) appear, tag them on AbilityDefinition and filter in candidate generation.
    public readonly List<AbilityInfo> Abilities = new();      // non-null slots only

    public readonly List<UnitInfo> Others = new();            // within sense radius, excludes self and dead
    public int NearestHostileIndex = -1;                      // index into Others, -1 if none
    public float NearestHostileDistance = float.PositiveInfinity;

    public readonly List<Vector3> SafePoints = new();         // filled only while a hostile is inside the probe radius

    public void Clear()
    {
        Self = null; HasAnchor = false; DistanceFromAnchor = 0f;
        Abilities.Clear(); Others.Clear(); SafePoints.Clear();
        NearestHostileIndex = -1; NearestHostileDistance = float.PositiveInfinity;
        //IsInvited = false;
        //InviteSource = null;
        //DistanceFromInviter = float.PositiveInfinity;

        ComeHere = default; Follow = default;
    }

    public OrderInfo ComeHere;
    public OrderInfo Follow;
    public OrderInfo GetOrder(OrderMode mode) => mode == OrderMode.ComeHere ? ComeHere : Follow;

}