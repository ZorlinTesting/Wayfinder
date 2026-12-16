using UnityEngine;

[RequireComponent(typeof(LineRenderer))]
public class RangeIndicator : MonoBehaviour
{
    [SerializeField] private int segments = 64;
    [SerializeField] private float groundOffset = 0.02f;
    private Transform follow;

    public void Show(Transform caster, float radius)
    {
        follow = caster;
        var line = GetComponent<LineRenderer>();
        line.useWorldSpace = false;
        line.loop = true;
        line.positionCount = segments;

        for (int i = 0; i < segments; i++)
        {
            float a = i * Mathf.PI * 2f / segments;
            line.SetPosition(i, new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius);
        }

        gameObject.SetActive(true);
        LateUpdate();
    }

    public void Hide() => gameObject.SetActive(false);

    private void LateUpdate()
    {
        if (follow == null) return;
        transform.position = follow.position + Vector3.up * groundOffset;
    }
}