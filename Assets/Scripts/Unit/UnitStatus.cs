using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using UnityEngine;
public class UnitStatus : MonoBehaviour
{
    public const float DefaultCombatWindow = 5f;
    [SerializeField] private StatusSystem statusSystem;
    public Unit unit;

    #region runtime properties & flags
    public float Exp, Armor, MagicResist;
    public float MovementSpeed; // ties with Unit.NavAgent movement speed, maybe parameterized value.
    public int Level;
    
    [field:SerializeField][Tooltip("Inspector: readonly")] public float MaxHealth { get; private set; }
    //public float Health { get; private set; }
    [Tooltip("Inspector: readonly")]
    [SerializeField] private float _health;
    public float Health
    {
        get => _health;
        set
        {
            if (_health != value)
            {
                _health = value;
                OnHealthChanged?.Invoke(value, MaxHealth);
                OnCastStateDirty?.Invoke();
            }
        }
    }

    public List<StatusInstance> ActiveStatus;
    public float MoveSpeedMultiplier { get; private set; } = 1f;
    public bool IsDead { get; private set; }
    public EffectFlag Flags { get; private set; }
    public float TimeSinceCombat => Time.time - lastCombatTime;
    float lastCombatTime = float.NegativeInfinity;           // starts out of combat
    public bool InCombat(float window) => TimeSinceCombat < window;

    #endregion

    #region Events
    public event Action<HitInfo, float> OnDamaged;   // (hit, final damage dealt)
    public event Action<Unit> OnDied;                // killer, nullable
    public event Action OnSpawn;
    public event Action<EffectFlag, EffectFlag> OnFlagsChanged;   // (added, removed)
    public event Action<float, float> OnHealthChanged;
    public event Action<Unit, float> OnDealtDamage;          // (victim, final damage), raised on the attacker
    public event Action OnCastStateDirty;   // health / flags (later: mana, max values) changed
    #endregion


    void Awake()
    {
        unit = GetComponent<Unit>();                  // cache once

        if (statusSystem != null)
        {
            statusSystem.Register(this);
        }

        MaxHealth = unit.def.baseHealth;
        _health = MaxHealth;
        Armor = unit.def.baseArmor;
        MagicResist = unit.def.baseMagicResist;

        OnFlagsChanged += unit.HandleFlags;
        OnDied += unit.UnitDies;
        OnSpawn += unit.UnitSpawn;
        OnFlagsChanged += RaiseCastDirty;

    }
    void OnDestroy()
    {
        OnFlagsChanged -= unit.HandleFlags;
        OnDied -= unit.UnitDies;
        OnSpawn -= unit.UnitSpawn;
        OnFlagsChanged -= RaiseCastDirty;
    }
    void RaiseCastDirty(EffectFlag added, EffectFlag removed) => OnCastStateDirty?.Invoke();

    #region public methods
    public void SetStatusSystem(StatusSystem system)
    {
        statusSystem = system;
        statusSystem.Register(this);
    }

    public void MarkCombat() => lastCombatTime = Time.time;
    public bool CombatMatches(float window, bool wantOutOfCombat)
    {
        if (window <= 0f) window = DefaultCombatWindow;     // unset in the Inspector, so use the default
        bool inCombat = TimeSinceCombat < window;
        return wantOutOfCombat ? !inCombat : inCombat;
    }
    public void SpawnTrigger()
    {
        OnSpawn?.Invoke();
    }
    public float ApplyDamage(in HitInfo hit)
    {
        if (IsDead) return 0f;

        MarkCombat();                                         // the victim is in combat even if the hit is nullified
        var src = hit.source;
        bool hasSrc = src != null && src != unit;             // Unity null check, no ?., and ignore self-damage

        if ((Flags & EffectFlag.Invulnerable) != 0)
        {
            if (hasSrc) src.Status.MarkCombat();              // attacking an invulnerable target still counts
            return 0f;
        }

        float final = hit.amount * Mitigation(hit.type);
        Health = Mathf.Clamp(Health - final, 0f, MaxHealth);
        OnDamaged?.Invoke(hit, final);  // 24/11: nothing is subscribed
        if (hasSrc) src.Status.NotifyDealtDamage(unit, final);

        if (Health <= 0f)
        {
            IsDead = true;
            OnCastStateDirty?.Invoke();
            OnDied?.Invoke(hit.source);
            Debug.Log($"UNIT IS DEAD");

            // TODO: handle edge case
            // if unit gets healed in the same frame as lethal damage
        }
        Debug.Log($"UNIT HP: {Health}");
        return final;                                 // lets lifesteal or "damage dealt" effects read it
    }
    public float ApplyHeal(in HitInfo hit)
    {
        if (IsDead || (Flags & EffectFlag.Invulnerable) != 0) return 0f;

        float final = hit.amount;   // TODO: add multiplier
        Health = Mathf.Clamp(Health + final, 0f, MaxHealth);
        Debug.Log($"UNIT HP: {Health}");
        return final;                                 // lets lifesteal or "damage dealt" effects read it
    }
    public void AddStatus(StatusDefinition def, Unit source, float magnitude, float duration, int rank)
    {
        if (IsDead) return;
        float dur = duration > 0f ? duration : def.baseDuration;

        if (def.stacking == StackPolicy.Refresh)
        {
            var existing = FindFirst(def);
            if (existing != null)
            {
                existing.elapsed = 0f;                       // reset: remaining = new duration
                existing.duration = dur;
                existing.nextTickAt = def.firstTickDelay;
                existing.source = source;                    // latest applier (open question)
                existing.rank = rank;
                existing.magnitude = CombineMagnitude(def, existing.magnitude, magnitude);

                Recompute();
                return;
            }
        }
        else if (def.maxStacks > 0 && CountOf(def) >= def.maxStacks) return;

        ActiveStatus.Add(new StatusInstance
        {
            def = def,
            source = source,
            magnitude = magnitude,
            rank = rank,
            duration = dur,
            nextTickAt = def.firstTickDelay
        });
        Recompute();
    }
    public void Recompute()
    {
        // Recompute: track the multiplier change
        float oldMult = MoveSpeedMultiplier;

        EffectFlag f = 0; float slow = 0f;
        foreach (var s in ActiveStatus)
        {
            f |= s.def.flags;
            if ((s.def.flags & EffectFlag.Slowed) != 0)
            {
                slow = Mathf.Max(slow, s.magnitude);
            } // strongest slow wins
        }

        // TODO: implement movespeed change formula instead of direct %increase/decrease
        MoveSpeedMultiplier = 1f - Mathf.Clamp01(slow);

        var added = f & ~Flags; var removed = Flags & ~f;
        Flags = f;
        Debug.Log($"[UnitStatus] {added}, {removed}, {oldMult}, {MoveSpeedMultiplier}");
        if (added != 0 || removed != 0 || !Mathf.Approximately(oldMult, MoveSpeedMultiplier))
            OnFlagsChanged?.Invoke(added, removed);   // subscribers just re-read Flags and multiplier
    }
    #endregion

    #region helper methods
    void NotifyDealtDamage(Unit victim, float final)
    {
        MarkCombat();
        OnDealtDamage?.Invoke(victim, final);
    }
    // temporary: agent-suggested, not yet inspected
    float Mitigation(DamageType t)
    {
        float r = t switch
        {
            DamageType.Physical => Armor,
            DamageType.Magical => MagicResist,
            _ => 0f
        };
        return r >= 0f ? 100f / (100f + r)            // 100 armor = 50% reduction
                       : 2f - 100f / (100f - r);      // negative resist amplifies, bounded below 2x
    }

    int CountOf(StatusDefinition def)
    {
        int n = 0;
        for (int i = 0; i < ActiveStatus.Count; i++)
            if (ActiveStatus[i].def == def) n++;
        return n;
    }
    float CombineMagnitude(StatusDefinition def, float current, float incoming)
    {
        switch (def.magnitudeMode)
        {
            case MagnitudeMode.Sum: return Mathf.Min(current + incoming, def.maxMagnitude);
            case MagnitudeMode.Replace: return incoming;
            default: return Mathf.Max(current, incoming);   // Max
        }
    }
    StatusInstance FindFirst(StatusDefinition def)
    {
        for (int i = 0; i < ActiveStatus.Count; i++)
            if (ActiveStatus[i].def == def) return ActiveStatus[i];
        return null;
    }
    #endregion
}
