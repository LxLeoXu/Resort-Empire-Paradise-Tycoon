using System;
using UnityEngine;

// Jedna sada ikon potrieb pre S6, S7 a S8.
[Serializable]
public sealed class NeedIconSet
{
    [SerializeField] private Sprite rooms;
    [SerializeField] private Sprite food;
    [SerializeField] private Sprite drinks;
    [SerializeField] private Sprite relax;
    [SerializeField] private Sprite oceanView;

    public Sprite For(VipRequirement requirement)
    {
        if (requirement.icon != null)
            return requirement.icon;

        return requirement.needType switch
        {
            NeedType.Rooms => rooms,
            NeedType.Food => food,
            NeedType.Relax => relax,
            NeedType.OceanView => oceanView,
            _ => drinks
        };
    }
}
