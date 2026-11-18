using UnityEngine;
using UnityEngine.UI;

public class CooldownIconView : MonoBehaviour
{
    // prefab is composed of two children: Foreground and Background
    // Foreground.Image.FillAmount is adjusted based on remainingTime / baseCooldown
    // Both images should receive image icon from abilityDefinion/metadata (not yet implemented)
    [SerializeField] private Image foreground;
    [SerializeField] private Image background;
    Loadout loadout; int slot;

    void OnDestroy() => Unbind();

    public void Bind(Loadout l, int s)
    {
        Unbind();
        loadout = l; slot = s;
        loadout.OnCooldownStarted += OnStarted;
        loadout.OnSlotChanged += OnSlotChanged;
        enabled = loadout.Remaining(slot) > 0f;        // pick up the current state
        foreground.fillAmount = 0f;
    }
    public void Unbind()
    {
        if (loadout == null) return;
        loadout.OnCooldownStarted -= OnStarted;
        loadout.OnSlotChanged -= OnSlotChanged;
        loadout = null;
    }
    void OnStarted(int s, float readyAt, float dur) { if (s == slot) enabled = true; }
    void OnSlotChanged(int s, AbilityDefinition a) { if (s == slot) { foreground.fillAmount = 0f; enabled = false; } }

    void Update()   // runs only while a cooldown is active
    {
        float dur = loadout.Duration(slot), rem = loadout.Remaining(slot);
        foreground.fillAmount = dur > 0f ? rem / dur : 0f;
        if (rem <= 0f) enabled = false;
    }

}
