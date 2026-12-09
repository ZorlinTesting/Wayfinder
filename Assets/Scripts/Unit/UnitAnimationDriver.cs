using System;
using System.Collections.Generic;
using UnityEngine;

public class UnitAnimationDriver : MonoBehaviour
{
    [SerializeField] private Unit unit;
    [SerializeField] Animator anim;
    [SerializeField] UnitAnimationSet animSet;
    [SerializeField] AnimationClip[] placeholderCast, placeholderRecover;   // the base controller's clips, per slot
    AnimatorOverrideController ovr;
    static readonly int SpeedHash = Animator.StringToHash("Speed");
    static readonly int StateHash = Animator.StringToHash("State");
    static readonly int CastSpeedHash = Animator.StringToHash("CastSpeed");
    static readonly int StunSpeedHash = Animator.StringToHash("StunSpeed");

    [SerializeField] float stunDuration = 2.0f;
    [SerializeField] float stunAnimLength = 2.0f;

    void Update()
    {
        float speed = unit.NavAgent.velocity.magnitude;
        anim.SetFloat(SpeedHash, speed, 0.1f, Time.deltaTime);
    }

    void OnDestroy()
    {
        if (unit == null) return;
        unit.OnStateChanged -= HandleStateChanged;
        unit.Loadout.OnSlotChanged -= BindSlot;

    }
    private void HandleStateChanged(UAState state)
    {
        if (state == UAState.Spawn)
        {
            anim.CrossFadeInFixedTime("Respawn", 0.1f);
        }
        else if (state == UAState.Idle || state == UAState.Moving)
        {
            anim.CrossFadeInFixedTime("Locomotion", 0.1f);
        }
        else if (state == UAState.Stunned)
        {
            //anim.SetFloat(StunSpeedHash, stunAnimLength / stunDuration);
            anim.CrossFadeInFixedTime("Stunned", 1.0f );
        }
        else
        {
            anim.SetInteger(StateHash, (int)state);
        }
    }

    float[] castLength;
    int[] CastStateHash, RecoverStateHash;
    static int[] BuildHashes(string prefix, int count)
    {
        var h = new int[count];
        for (int i = 0; i < h.Length; i++) h[i] = Animator.StringToHash(prefix + i);
        return h;
    }

    void Awake()
    {
        if (anim == null || unit == null) { Debug.LogError($"{name}: anim/unit missing", this); return; }

        int n = unit.Loadout.SlotCount;
        castLength = new float[n];
        CastStateHash = BuildHashes("Cast_", n);
        RecoverStateHash = BuildHashes("Recover_", n);

        ovr = new AnimatorOverrideController(anim.runtimeAnimatorController); // one instance per unit, never shared
        anim.runtimeAnimatorController = ovr;
        unit.Loadout.OnSlotChanged += BindSlot;

        unit.OnStateChanged += HandleStateChanged;

        //Validate(n);
    }

    // TODO(anim-swap): Set() is startup-only today. Before calling it in-game, or swapping a unit's
    // UnitAnimationSet / clips at runtime, handle:
    //  1. Mid-cast: applying overrides rebinds the animator and can pop the pose. Defer the swap
    //     until the unit is outside Cast_*/Recover_* (queue it, apply on state change), or block
    //     swaps while casting.
    //  2. Batch all slot changes via GetOverrides/ApplyOverrides (one rebind instead of one per slot).
    //  3. Rebuild castLength[] for every affected slot, not just the one that changed.
    //  4. UnitAnimationSet swap = rebind all slots from Loadout (this is where Rebind() returns).
    //  5. Re-run Validate() after any swap.
    //  6. Rebinding on late-spawned units (see pinned no-Rebind decision) lands in the same place.
    void BindSlot(int slot, AbilityDefinition a)
    {
        // TODO(anim-swap): see note below. Safe only while Set is startup-only.
        var c = animSet.TryGet(a, out var found) ? found : animSet.fallback;
        if (c.cast == null || c.recover == null)
        {
            Debug.LogError($"{name}: no clips for '{(a ? a.name : "null")}' in slot {slot} and fallback is empty", this);
            return;
        }

        ovr[placeholderCast[slot]] = c.cast;          // indexer = replace by original-clip identity
        ovr[placeholderRecover[slot]] = c.recover;
        castLength[slot] = c.cast.length;
    }

    public void PlayCast(AbilityDefinition a, float duration)
    {
        int slot = unit.Loadout.IndexOf(a);

        anim.SetFloat(CastSpeedHash, castLength[slot] / duration);
        anim.CrossFadeInFixedTime(CastStateHash[slot], 0.1f);
    }


    // Recovery plays at speed 1 on purpose: it is cancelled by gameplay.

    //[System.Diagnostics.Conditional("UNITY_EDITOR")]
    //[System.Diagnostics.Conditional("DEVELOPMENT_BUILD")]
    //void Validate(int n)
    //{
    //    if (placeholderCast.Length != n || placeholderRecover.Length != n)
    //        Debug.LogError($"{name}: placeholder arrays must have {n} entries", this);

    //    var seen = new HashSet<AnimationClip>();
    //    foreach (var arr in new[] { placeholderCast, placeholderRecover })
    //        foreach (var clip in arr)
    //        {
    //            if (clip == null) Debug.LogError($"{name}: null placeholder", this);
    //            else if (!seen.Add(clip)) Debug.LogError($"{name}: duplicate placeholder '{clip.name}'", this);
    //        }

    //    for (int i = 0; i < n; i++)
    //    {
    //        if (!anim.HasState(0, CastStateHash[i])) Debug.LogError($"{name}: controller lacks state Cast_{i}", this);
    //        if (!anim.HasState(0, RecoverStateHash[i])) Debug.LogError($"{name}: controller lacks state Recover_{i}", this);
    //    }

    //    bool hasCastSpeed = false;
    //    foreach (var p in anim.parameters) if (p.nameHash == CastSpeedHash) hasCastSpeed = true;
    //    if (!hasCastSpeed) Debug.LogError($"{name}: controller lacks CastSpeed parameter", this);

    //    // The override only works if each placeholder is the clip a state actually references.
    //    var baseClips = new HashSet<AnimationClip>(ovr.runtimeAnimatorController.animationClips);
    //    foreach (var arr in new[] { placeholderCast, placeholderRecover })
    //        foreach (var clip in arr)
    //            if (clip != null && !baseClips.Contains(clip))
    //                Debug.LogError($"{name}: placeholder '{clip.name}' is not used by the base controller", this);
    //}
}
