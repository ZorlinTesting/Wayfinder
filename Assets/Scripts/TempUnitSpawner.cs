using UnityEngine;
using UnityEngine.InputSystem;

public class TempUnitSpawner : MonoBehaviour
{
    [SerializeField] private GameObject unitPrefab;
    [SerializeField] private HealthBarSystem healthBarSystem;
    [SerializeField] private StatusSystem statusSystem;

    [SerializeField] private InputActionReference trigger;
    private void OnEnable()
    {
        trigger.action.Enable();
        trigger.action.performed += OnTrigger;
    }

    private void OnDisable()
    {
        trigger.action.performed -= OnTrigger;
        trigger.action.Disable();
    }


    private void OnTrigger(InputAction.CallbackContext context)
    {
        var newObject = Instantiate(unitPrefab, transform, false);
        UnitStatus status = newObject.GetComponent<UnitStatus>();
        status.SetStatusSystem(statusSystem);
        Unit unit = newObject.GetComponent<Unit>();

        HealthBarSystem.Entry entry = new HealthBarSystem.Entry();
        entry.target = unit;

        healthBarSystem.AddEntry(entry);
    }
}
