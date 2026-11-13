using System;
using UnityEngine;

// TODO: eventually becomes UnitAnimationSystem, holding reference
// to all units in the scene and their corresponding animators
public class UnitAnimationDriver : MonoBehaviour
{
    [SerializeField] private Unit unit;
    [SerializeField] Animator anim;
    static readonly int StateHash = Animator.StringToHash("State");
    static readonly int SpeedHash = Animator.StringToHash("Speed");
    static readonly int AbilityHash = Animator.StringToHash("Ability");

    void Awake()
    {
        if (anim == null || unit == null) { return; }
        unit.OnStateChanged += HandleStateChanged;
    }
    void OnDestroy()
    {
        if (anim == null || unit == null) { return; }
        unit.OnStateChanged -= HandleStateChanged;
    }
    void Update()
    {
        //if (!unit.IsAlive) { anim.SetInteger(StateHash, 6); }
        float speed = unit.NavAgent.velocity.magnitude;
        anim.SetFloat(SpeedHash, speed, 0.1f, Time.deltaTime);
    }
    public void PlayCast()
    {
        
    }
    private void HandleStateChanged(UAState state)
    {
        switch (state)
        {
            case UAState.Dead:
                //anim.SetInteger(StateHash, (int)state);
                break;
            case UAState.PreCasting:
                anim.SetInteger(AbilityHash, unit.abilityCode);
                //anim.SetInteger(StateHash, (int)state);
                break;
        }

        anim.SetInteger(StateHash, (int)state);

    }

}
