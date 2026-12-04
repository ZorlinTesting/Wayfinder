using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "UnitAnimationSet", menuName = "Game/AnimSet")]
public class UnitAnimationSet : ScriptableObject
{
    [Serializable] public struct CastClips { public AbilityDefinition ability; public AnimationClip cast, recover; }
    public CastClips[] entries;
    public CastClips fallback;
    private Dictionary<AbilityDefinition, CastClips> lookup;

    public bool TryGet(AbilityDefinition a, out CastClips c)
    {
        c = default;
        if (a == null) return false;

        lookup ??= BuildLookup();
        return lookup.TryGetValue(a, out c);
    }

    private Dictionary<AbilityDefinition, CastClips> BuildLookup()
    {
        var map = new Dictionary<AbilityDefinition, CastClips>(entries?.Length ?? 0);
        if (entries == null) return map;

        foreach (var e in entries)
        {
            if (e.ability == null) continue;
            if (!map.TryAdd(e.ability, e))
                Debug.LogWarning($"{name}: duplicate entry for ability '{e.ability.name}', ignoring the later one.", this);
        }
        return map;
    }

    // Drop the cache whenever the asset changes or reloads (edit mode, domain reload off).
    private void OnEnable() => lookup = null;
    private void OnValidate() => lookup = null;

}

