using System;
using UnityEngine;

[CreateAssetMenu(fileName = "UnitAnimationSet", menuName = "Game/AnimSet")]
public class UnitAnimationSet : ScriptableObject
{
    [Serializable] public struct CastClips { public AbilityDefinition ability; public AnimationClip cast, recover; }
    public CastClips[] entries;
    public CastClips fallback;
    public bool TryGet(AbilityDefinition a, out CastClips c)
    {
        // placeholder, fix this.
        c = new CastClips();
        return true;
    }

}

public class Loadout
{
    public const int SlotCount = 5;                       // AA, Q, W, E, R
    readonly AbilityDefinition[] slots = new AbilityDefinition[SlotCount];
    public event Action<int, AbilityDefinition> OnSlotChanged;
    public AbilityDefinition Get(int i) => slots[i];
    public void Set(int i, AbilityDefinition a) { slots[i] = a; OnSlotChanged?.Invoke(i, a); }
}
