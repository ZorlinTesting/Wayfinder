using System;
using System.Collections.Generic;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.InputSystem;

public class TempUnitSpawner : MonoBehaviour
{
    [Serializable]
    public struct UnitKeyBinding
    {
        public InputActionReference input;
        public GameObject unitPrefab;
    }
    [SerializeField] private UnitKeyBinding[] bindingArray;
    //[SerializeField] private GameObject unitPrefab;
    [SerializeField] private HealthBarSystem healthBarSystem;
    [SerializeField] private StatusSystem statusSystem;
    [SerializeField] private LayerMask groundMask;

    private readonly List<(InputAction action, Action<InputAction.CallbackContext> handler)> bindings = new();

    //[SerializeField] private InputActionReference trigger;
    private Camera m_Camera;

    private void Awake()
    {
        m_Camera = Camera.main;

        //foreach (var item in bindingArray)
        for (int i = 0; i < bindingArray.Length; i++)
        {
            int slot = i;
            InputAction action = bindingArray[i].input.action;

            Action<InputAction.CallbackContext> handler = _ =>
            {
                Pointer pointer = Pointer.current;
                Ray ray = m_Camera.ScreenPointToRay(pointer.position.ReadValue());
                if (!Physics.Raycast(ray, out RaycastHit hit, 1000f, groundMask)) return;

                SpawnUnit(bindingArray[slot].unitPrefab, hit.point);
            };
            action.performed += handler;
            bindings.Add((action, handler));
        }
    }

    private void OnDisable()
    {
        foreach (var (action, handler) in bindings)
            action.performed -= handler;
        bindings.Clear();
    }


    private void SpawnUnit(GameObject unitPrefab, Vector3 position)
    {
        var newObject = Instantiate(unitPrefab, transform, false);
        UnitStatus status = newObject.GetComponent<UnitStatus>();
        newObject.transform.position = position;
        status.SetStatusSystem(statusSystem);
        Unit unit = newObject.GetComponent<Unit>();

        HealthBarSystem.Entry entry = new HealthBarSystem.Entry();
        entry.target = unit;

        healthBarSystem.AddEntry(entry);
    }
}
