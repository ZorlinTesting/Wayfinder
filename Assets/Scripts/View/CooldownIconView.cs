using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class CooldownIconView : MonoBehaviour
{
    // prefab is composed of two children: Foreground and Background
    // Foreground.Image.FillAmount is adjusted based on remainingTime / baseCooldown
    // Both images should receive image icon from abilityDefinion/metadata (not yet implemented)
    [SerializeField] private Image foreground;
    [SerializeField] private Image background;
    public AbilityDefinition Ability => loadout?.Get(slot);
    Loadout loadout; int slot;
    Unit owner; bool castable = true;
    private Color unavailableTint = new Color(0.4f, 0.4f, 0.4f, 1f);
    void OnDestroy() => Unbind();

    public void Bind(Loadout l, int s, Unit u, Color tint)
    {
        Unbind();
        loadout = l; slot = s; owner = u; unavailableTint = tint;
        loadout.OnCooldownStarted += OnStarted;
        loadout.OnSlotChanged += OnSlotChanged;
        owner.Status.OnCastStateDirty += RefreshCastable;
        enabled = loadout.Remaining(slot) > 0f;        // pick up the current state
        var ability = loadout?.Get(slot);
        if (ability != null && ability.abilityIcon != null) background.sprite = Ability.abilityIcon;
        foreground.fillAmount = 0f;
        RefreshCastable();
    }
    public void Unbind()
    {
        if (loadout == null) return;
        loadout.OnCooldownStarted -= OnStarted;
        loadout.OnSlotChanged -= OnSlotChanged;
        if (owner != null) owner.Status.OnCastStateDirty -= RefreshCastable;
        loadout = null;
        enabled = false;
    }
    void OnStarted(int s, float readyAt, float dur) { if (s == slot) enabled = true; }
    void OnSlotChanged(int s, AbilityDefinition a)
    {
        if (s != slot) return;
        foreground.fillAmount = 0f; enabled = false;
        RefreshIcon();
        RefreshCastable();
    }
    void RefreshIcon()
    {
        var ability = Ability;
        if (ability == null || ability.abilityIcon == null) return;
        background.sprite = ability.abilityIcon;
        foreground.sprite = ability.abilityIcon;
    }

    void RefreshCastable()
    {
        var ability = loadout.Get(slot);
        bool now = ability == null || (owner.CanCast && CastRules.CasterSideMet(ability, owner));
        if (now == castable && background.color != default) return;   // skip redundant Image writes
        castable = now;
        background.color = now ? Color.white : unavailableTint;
    }
    void Update()   // runs only while a cooldown is active
    {
        float dur = loadout.Duration(slot), rem = loadout.Remaining(slot);
        foreground.fillAmount = dur > 0f ? rem / dur : 0f;
        if (rem <= 0f) enabled = false;
    }
}
