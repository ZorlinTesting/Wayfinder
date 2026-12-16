using UnityEngine;
using System.Collections;

public class ErrorReadoutView : MonoBehaviour
{
    [SerializeField] UnitController controller;
    [SerializeField] TMPro.TMP_Text label;
    [SerializeField] CanvasGroup group;
    [SerializeField] CanvasGroup groupDeath;
    [SerializeField] CanvasGroup groupWin;
    // 16/12: temp for demo

    [SerializeField] Unit bossUnit;

    [SerializeField] float duration = 1.5f, fade = 0.3f, waitDuration = 3.0f;
    Coroutine routine;

    static string TextFor(FailReason r) => r switch
    {
        FailReason.NotReady => "Ability not ready",
        FailReason.InvalidTarget => "Invalid target",
        FailReason.OutOfRange => "Out of range",
        FailReason.RequirementsNotMet => "Ability requirements not met",
        //FailReason.Silenced => "You are silenced",
        //FailReason.Busy => "Cannot do that right now",
        _ => null
    };

    void OnEnable()
    {
        controller.OnCastRejected += Show; group.alpha = 0f;
        controller.OnUnitDies += ShowDeathScreen;
        if (bossUnit != null) bossUnit.OnUnitDies += ShowWinScreen;
    }
    void OnDisable()
    {
        controller.OnCastRejected -= Show;
        controller.OnUnitDies -= ShowDeathScreen;
        if (bossUnit != null) bossUnit.OnUnitDies -= ShowWinScreen;
    }

    void Show(FailReason r)
    {
        var text = TextFor(r);
        if (text == null) return;
        label.text = text;
        if (routine != null) StopCoroutine(routine);    // a new message replaces the old one and restarts the timer
        routine = StartCoroutine(Run(group, duration));
    }
    void ShowDeathScreen()
    {
        if (routine != null) StopCoroutine(routine);    // a new message replaces the old one and restarts the timer
        routine = StartCoroutine(Run(groupDeath, float.PositiveInfinity));
    }
    void ShowWinScreen()
    {
        if (routine != null) StopCoroutine(routine);    // a new message replaces the old one and restarts the timer
        routine = StartCoroutine(Run(groupWin, float.PositiveInfinity, waitDuration));

    }
    IEnumerator Run(CanvasGroup group, float duration, float waitDuration = 0f)
    {
        yield return new WaitForSecondsRealtime(waitDuration);
        group.alpha = 1f;
        yield return new WaitForSecondsRealtime(duration);
        for (float t = 0f; t < fade; t += Time.unscaledDeltaTime)
        {
            group.alpha = 1f - t / fade;
            yield return null;
        }
        group.alpha = 0f;
    }
}