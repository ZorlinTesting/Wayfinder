//using UnityEngine;

//public abstract class Payload : ScriptableObject
//{
//    public abstract void Apply(in EffectContext ctx);
//}

//[CreateAssetMenu(menuName = "Game/Payload/Damage")]
//public class DamagePayload : Payload
//{
//    public float amount;
//    public DamageType type;

//    public override void Apply(in EffectContext ctx)
//        => ctx.targetUnit.Status.ApplyDamage(new HitInfo
//        { source = ctx.owner, amount = amount, type = type });
//}