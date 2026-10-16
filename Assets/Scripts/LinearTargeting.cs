using System;
using System.Security.Cryptography;
using UnityEngine;


// COMMENTS:
// A single BoxCast returns only the first hit.
// If a piercing ability needs every target, switch to BoxCastNonAlloc with a preallocated array.
// BoxCast ignores colliders that already overlap the origin.
// If that matters, add an OverlapBox check at the start.

public class LinearTargeting : MonoBehaviour
{
    [Header("Visual")]
    [SerializeField] private Transform quad;          // child quad, rotation X = 90
    [SerializeField] private Renderer quadRenderer;   // unlit material (Sprites/Default)
    [SerializeField] private Color normalColor = new(1, 1, 1, 0.5f);
    [SerializeField] private Color hitColor = new(1, 0.2f, 0.2f, 0.6f);
    [SerializeField] private float groundOffset = 0.02f;
    [SerializeField] private float indicatorThickness = 0.05f;

    [Header("Cast")]
    [SerializeField] private float castHeight = 1f;     // cast at body height, not at the feet
    [SerializeField] private float boxHalfHeight = 0.5f;
    //[SerializeField] private float startOffset = 0.5f;
    //[SerializeField] private float casterRadius = 0.5f;

    private Transform caster;
    private Unit _playerUnit;
    private float range, width;
    private LayerMask targetMask;
    private bool stopAtFirstHit;
    private MaterialPropertyBlock block;
    //private static readonly int ColorId = Shader.PropertyToID("_Color");

    public Collider CurrentTarget { get; private set; }
    public Vector3 Direction { get; private set; }
    //public event Action<Collider, Collider> TargetChanged;   // (old, new)

    public void Initialize(Transform caster, Unit playerUnit, float range, float width,
                           LayerMask targetMask, ProjectileCollisionType collisionType = ProjectileCollisionType.Collide)
    {
        this.caster = caster;
        this.range = range;
        this.width = width;
        this.targetMask = targetMask;
        _playerUnit = playerUnit;
        //this.stopAtFirstHit = stopAtFirstHit;
        switch (collisionType)
        {
            case ProjectileCollisionType.Collide:
                stopAtFirstHit = true;
                break;
            case ProjectileCollisionType.Pierce:
                stopAtFirstHit = false;
                break;
        }
        block ??= new MaterialPropertyBlock();
        //SetTarget(null);
        //ApplyColor(false);
        Direction = caster.forward;
        Tick(caster.position + caster.forward);   // valid initial state

        Vector3 flat = new(caster.forward.x, 0f, caster.forward.z);
        Vector3 dir = flat.normalized;                       // guard against zero length if needed


        //Direction = dir;
        //Tick(caster.position + dir * offset);
    }

    public void Tick(Vector3 cursorPoint)
    {
        Vector3 flat = cursorPoint - caster.position;
        flat.y = 0;
        if (flat.sqrMagnitude < 0.0001f) return;

        Direction = flat.normalized;
        Quaternion rot = Quaternion.LookRotation(Direction);

        // TODO: change from hardcode
        //float offset = casterRadius + (width * 0.5f) + bodyOffset;
        //float offset = casterRadius + startOffset;
        //Vector3 adjustedPosition = caster.position + Direction * offset;

        Vector3 adjustedPosition = ProjectileSystem.GetStartPoint(caster.position, Direction, _playerUnit.Radius);

        //transform.SetPositionAndRotation(caster.position, rot);
        transform.SetPositionAndRotation(adjustedPosition, rot);


        Vector3 origin = adjustedPosition + Vector3.up * castHeight;
        Vector3 half = new(_playerUnit.Radius, boxHalfHeight, 0.01f);

        float length = range;
        Collider found = null;

        if (Physics.BoxCast(origin, half, Direction, out RaycastHit hit, rot,
                            range, targetMask, QueryTriggerInteraction.Ignore))
        {
            found = hit.collider;
            if (stopAtFirstHit) length = hit.distance;
        }

        //SetTarget(found);

        quad.localScale = new Vector3(width, indicatorThickness, length);
        quad.localPosition = new Vector3(0f, 0f, length * 0.5f);
    }

    //private void SetTarget(Collider next)
    //{
    //    if (next == CurrentTarget) return;
    //    Collider old = CurrentTarget;
    //    CurrentTarget = next;
    //    ApplyColor(next != null);
    //    TargetChanged?.Invoke(old, next);
    //}

    //private void ApplyColor(bool hit)
    //{
    //    quadRenderer.GetPropertyBlock(block);
    //    block.SetColor(ColorId, hit ? hitColor : normalColor);
    //    quadRenderer.SetPropertyBlock(block);
    //}

    private void OnDisable()   // pool release: clear highlight
    {
        //if (CurrentTarget != null) SetTarget(null);
    }
}