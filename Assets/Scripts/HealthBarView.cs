using UnityEngine;
using UnityEngine.UI;

public class HealthBarView : MonoBehaviour
{
    [SerializeField] RectMask2D mask;
    UnitStatus status;

    public void Bind(UnitStatus s)
    {
        Unbind();
        status = s;
        status.OnHealthChanged += Refresh;
        status.OnDied += Clear;
        Refresh(status.Health, status.MaxHealth);   // initial state
    }

    public void Unbind()
    {
        if (status != null) status.OnHealthChanged -= Refresh;
        status = null;
    }

    void OnDestroy() => Unbind();

    void Refresh(float current, float max)
    {
        float ratio = max > 0f ? Mathf.Clamp01(current / max) : 0f;
        float width = ((RectTransform)mask.transform).rect.width;
        var p = mask.padding;
        p.z = width * (1f - ratio);   // clip from the right
        mask.padding = p;
    }
    void Clear(Unit killer)
    {
        gameObject.SetActive(false);
    }

}
