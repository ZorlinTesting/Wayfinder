using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;


public class LoadoutBootstrapper : MonoBehaviour
{
    [SerializeField] Unit unit;

    public AbilityBinding[] entries;
    void Start()
    {
        for (int i = 0; i < entries.Length; i++)
        {
            unit.Loadout.Set(i, entries[i].ability);
        }
    }
}
