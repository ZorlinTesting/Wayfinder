//using UnityEngine;

//public enum CandidateSource { PerAbilityTarget, PerPosition, None }
//public enum PositionKind { SafePoint, PatrolPoint }          // used when CandidateSource.PerPosition
//public enum AnchorMode { None, SpawnPosition }             // scene override = call Unit.SetAnchor()

///// One thing the brain could do, scored by its action's considerations. Built by the brain (batch 3).
//public struct Candidate
//{
//    public UnitAction Action;
//    public AbilityInfo Ability;   // PerAbilityTarget only
//    public UnitInfo Target;       // PerAbilityTarget only
//    public Vector3 Position;      // PerPosition only
//    public OrderInfo Order;    // Order candidates only
//}