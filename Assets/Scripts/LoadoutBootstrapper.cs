using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;


public class PlayerLoadoutBootstrapper : MonoBehaviour
{
    [SerializeField] Unit playerUnit;

    [Serializable] public struct AbilityBinding { public AbilityDefinition ability; public InputActionReference input; public CastMode defaultCastMode; }
    public AbilityBinding[] entries;
    void Start()
    {
        for (int i = 0; i < entries.Length; i++)
        {
            playerUnit.Loadout.Set(i, entries[i].ability);
        }
    }
}
