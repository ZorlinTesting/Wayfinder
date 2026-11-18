using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Holds reference to slot ↔ abilities and cooldown
/// Bound on awake; Set on start
/// </summary>
[Serializable]
public class Loadout
{
    public int SlotCount => slots.Length;                       // Q, W, E, R
    [SerializeField] AbilityDefinition[] slots = new AbilityDefinition[4];
    public event Action<int, AbilityDefinition> OnSlotChanged;
    public event Action<int, float, float> OnCooldownStarted;   // slot, readyAt, duration

    // runtime state, indexed by slot; allocated in Init()
    float[] readyAt;
    float[] duration;

    public void Init()   // call from Unit.Awake, before any view binds
    {
        readyAt = new float[slots.Length];
        duration = new float[slots.Length];
    }

    public AbilityDefinition Get(int i) => slots[i];
    public int IndexOf(AbilityDefinition a) => Array.IndexOf(slots, a);

    public void Set(int i, AbilityDefinition a)
    {
        readyAt[i] = 0f; duration[i] = 0f;      // policy: swapping resets the cooldown

        slots[i] = a;
        OnSlotChanged?.Invoke(i, a);
    }

    public bool IsReady(int i) => Time.time >= readyAt[i];
    public float Remaining(int i) => Mathf.Max(0f, readyAt[i] - Time.time);
    public float Duration(int i) => duration[i];

    public void StartCooldown(AbilityDefinition ability)
    {
        int i = IndexOf(ability);
        float seconds = ability.cooldownTime;

        duration[i] = seconds;
        readyAt[i] = Time.time + seconds;
        OnCooldownStarted?.Invoke(i, readyAt[i], seconds);
    }



    //public readonly Dictionary<AbilityDefinition, float> readyAt = new();   // runtime state, separate from definitions

    //public List<Cooldown> cooldowns = new();

    //[Serializable]
    //public class Cooldown
    //{
    //    public AbilityDefinition abilityName;
    //    public float readyAt;
    //    private float _remainingTime;
    //    public float RemainingTime
    //    {
    //        get => _remainingTime;
    //        set
    //        {
    //            if (_remainingTime != value)
    //            {
    //                _remainingTime = value;
    //                OnCooldownUpdated?.Invoke(value, abilityName.cooldownTime);
    //            }
    //        }
    //    }
    //    public Action<float, float> OnCooldownUpdated;

    //    void Update()
    //    {
    //        RemainingTime = readyAt - Time.time;
    //    }
    //}
}