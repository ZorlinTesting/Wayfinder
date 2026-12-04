using Unity.Collections.Tests.CoreCLR.TestJobs;
using UnityEngine;
using UnityEngine.InputSystem;
[DefaultExecutionOrder(-50)]
public class CameraController : MonoBehaviour
{
    [SerializeField] private UnitController unitController;
    [SerializeField] private InputActionReference keybind;
    [SerializeField] private bool followTarget = true;

    private Transform target
    {
        get
        {
            var unit = unitController.SelectedUnit;
            return unit != null ? unit.transform : null;
        }
    }
    private Vector3 offset;
    void OnEnable()
    {
        keybind.action.performed += HandleToggle;
    }
    void OnDisable()
    {
        keybind.action.performed -= HandleToggle;
    }

    void Start()
    {
        if (target == null || !followTarget) return;
        offset = transform.position - target.position;
    }

    void LateUpdate()
    {
        if (target == null || !followTarget) return;
        transform.position = target.position + offset;
    }

    void HandleToggle(InputAction.CallbackContext context)
    {
        followTarget = !followTarget;
    }
}
