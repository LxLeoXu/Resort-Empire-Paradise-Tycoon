using System;
using System.Globalization;
using TMPro;
using UnityEngine;

// Riadok odmeny v S4 a S8: ikona, názov, suma. Nulová odmena sa neukáže.
[Serializable]
public sealed class RewardRow
{
    public ResourceType resource;
    public GameObject root;
    public TMP_Text amountText;

    public void Show(int amount)
    {
        root.SetActive(amount > 0);
        amountText.text = amount.ToString("N0", CultureInfo.InvariantCulture);
    }
}
