using UnityEngine;

/// <summary>
/// Marks a guest place where the guest disappears on arrival and shows up again when its service ends.
/// Used when the building's guests walk to their places (BuildingService.guestsVanishAtEntrance off).
/// The bungalow's mattresses lie out on the sea: their places stand on the deck's edge, so nobody walks over the water.
/// </summary>
[DisallowMultipleComponent]
public sealed class GuestVanishPlace : MonoBehaviour { }
