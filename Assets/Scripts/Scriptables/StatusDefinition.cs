using UnityEngine;
using System;

[Flags]
public enum EffectFlag
{
    None = 0,
    Stunned = 1 << 0,
    Rooted = 1 << 1,
    Slowed = 1 << 2,
    Silenced = 1 << 3,
    Disarmed = 1 << 4,
    Untargetable = 1 << 5,
    Invulnerable = 1 << 6,
    Invited = 1 << 7,
}
public enum StackPolicy { Independent, Refresh }
public enum MagnitudeMode { Max, Sum, Replace }

[CreateAssetMenu(fileName = "StatusDefinition", menuName = "Game/Status")]
public class StatusDefinition : ScriptableObject
{
    public EffectFlag flags;                 // [Flags] enum, see 2
    public float baseDuration, tickLength, firstTickDelay;
    public StackPolicy stacking;             // Independent (default), Refresh
    public int maxStacks = 1;
    public PayloadEntry[] onTick;           // periodic payloads (DoT/HoT)
    public bool removeOnSourceDeath;

    public MagnitudeMode magnitudeMode = MagnitudeMode.Max;
    public float maxMagnitude = float.PositiveInfinity;   // cap for Sum
}
[Serializable]
public class StatusInstance                  // plain class, pooled like Area
{
    public StatusDefinition def;
    public Unit target;                      // who carries it
    public Unit source;                      // who applied it (credit, remove-on-death)
    public float magnitude, duration, elapsed, nextTickAt;
    public int stacks, rank;
}