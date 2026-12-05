using System;
using UnityEditor;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;

// Tests asserting English text must not depend on the Editor's selected locale.
internal sealed class EnglishLocalizationTestScope : IDisposable
{
    private readonly Locale previous;

    public EnglishLocalizationTestScope()
    {
        previous = LocalizationSettings.SelectedLocale;
        var english = AssetDatabase.LoadAssetAtPath<Locale>("Assets/Localization/English (en).asset");
        if (english == null) throw new InvalidOperationException("English locale asset is missing.");
        LocalizationSettings.SelectedLocale = english;
        LocalizationSettings.InitializationOperation.WaitForCompletion();
        if (LocalizationSettings.StringDatabase.GetTableAsync("GameTexts", english).WaitForCompletion() == null)
            throw new InvalidOperationException("GameTexts English table failed to load.");
    }

    public void Dispose() => LocalizationSettings.SelectedLocale = previous;
}
