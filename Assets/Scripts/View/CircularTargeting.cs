using UnityEngine;

public class CircularTargeting : TargetingIndicator
{
    [SerializeField] private Transform disc;   // child cylinder, collider removed
    [SerializeField] private float groundOffset = 0.02f;
    [SerializeField] private float thickness = 0.05f;

    private AbilityDefinition ability;   // replaces maxRange

    public override void Initialize(Unit caster, AbilityDefinition ability, LayerMask targetMask)
    {
        base.Initialize(caster, ability, targetMask);
        this.ability = ability;

        float diameter = ability.associatedArea.areaRadius * 2f;
        disc.localScale = new Vector3(diameter, thickness * 0.5f, diameter);

        Tick(caster.transform.position);
    }

    public override void Tick(Vector3 cursorPoint)
    {
        Vector3 origin = Caster.transform.position;
        Vector3 point = ability.ResolveCastPoint(origin, cursorPoint);

        Vector3 flat = point - origin;
        flat.y = 0;

        Direction = flat.sqrMagnitude > 0.0001f ? flat.normalized : Caster.transform.forward;
        transform.position = new Vector3(origin.x + flat.x, cursorPoint.y + groundOffset, origin.z + flat.z);
    }
}