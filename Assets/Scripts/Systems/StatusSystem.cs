using NUnit.Framework;
using System.Collections.Generic;
using UnityEngine;

public class StatusSystem : MonoBehaviour
{
    readonly List<UnitStatus> units = new();
    public void Register(UnitStatus u) => units.Add(u);
    public void Unregister(UnitStatus u) => units.Remove(u);

    void FixedUpdate()
    {
        float dt = Time.fixedDeltaTime;
        foreach (var u in units)
        {
            bool changed = false;
            for (int i = u.ActiveStatus.Count - 1; i >= 0; i--)
            {
                var s = u.ActiveStatus[i];
                s.elapsed += dt;

                // periodic effect: same elapsed-time pattern as Area, half-open at the end
                while (s.def.tickLength > 0f && s.nextTickAt <= s.elapsed && s.nextTickAt < s.duration)
                {
                    s.nextTickAt += s.def.tickLength;
                    var ctx = new EffectContext { owner = s.source, targetUnit = u.unit, abilityRank = s.rank };
                    EffectRunner.ApplyAll(s.def.onTick, ctx);
                    if (u.IsDead) break;
                }

                bool expired = s.elapsed >= s.duration;
                bool sourceGone = s.def.removeOnSourceDeath && (s.source == null || s.source.Status.IsDead);
                if (u.IsDead || expired || sourceGone)
                {
                    u.ActiveStatus.RemoveAt(i);
                    changed = true;
                }
            }
            if (changed) u.Recompute();    // once per unit per tick
        }
    }

}
