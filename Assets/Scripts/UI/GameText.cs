using System;
using UnityEngine;
using UnityEngine.Localization.Settings;

// Only display strings pass through here. Save keys and catalog IDs stay unchanged.
internal static class GameText
{
    internal static string Get(string key, string fallback, params object[] args)
    {
        try
        {
            // GetTable waits for localization initialization on the same path as GetLocalizedString.
            var table = LocalizationSettings.StringDatabase.GetTable("GameTexts");
            var entry = table?.GetEntry(key);
            if (entry == null || string.IsNullOrWhiteSpace(entry.LocalizedValue))
            {
                var english = LocalizationSettings.ProjectLocale;
                if (english != null && table?.LocaleIdentifier != english.Identifier)
                    entry = LocalizationSettings.StringDatabase.GetTable("GameTexts", english)?.GetEntry(key);
            }
            if (entry != null && !string.IsNullOrWhiteSpace(entry.LocalizedValue))
            {
                string text = entry.GetLocalizedString(args);
                if (!string.IsNullOrWhiteSpace(text)) return text;
            }
        }
        catch (Exception error)
        {
            Debug.LogWarning($"GameTexts ({key}): {error.Message}");
        }

        return args.Length == 0 ? fallback : string.Format(fallback, args);
    }

    internal static string Resource(ResourceType type) =>
        type == ResourceType.ResortValue
            ? Get("resource_resort_value", "Resort Value")
            : Get("resource_" + type.ToString().ToLowerInvariant(), type.ToString());

    internal static string Need(NeedType type) =>
        Get("need_" + type, type switch
        {
            NeedType.OceanView => "Ocean View",
            NeedType.None => "Service",
            _ => type.ToString()
        });

    internal static string Building(NeedType type, string fallback = null)
    {
        if (type == NeedType.None || fallback == "Bungalow")
            return Area(fallback);
        return Get("building_" + type, fallback ?? (type switch
        {
            NeedType.Rooms => "Reception",
            NeedType.Food => "Restaurant",
            NeedType.Drinks => "Beach Bar",
            NeedType.Relax => "Pool",
            NeedType.OceanView => "Bungalows",
            _ => "Building"
        }));
    }

    internal static string Area(string title) => title switch
    {
        "Pool" => Building(NeedType.Relax),
        "BeachBar" or "Beach Bar" => Building(NeedType.Drinks),
        "Restaurant" => Building(NeedType.Food),
        "Reception" => Building(NeedType.Rooms),
        "Bungalows" => Building(NeedType.OceanView),
        "Bungalow" => Get("building_bungalow", title),
        "Spa" => Get("building_spa", title),
        _ => title
    };

    internal static string Guest(string name) =>
        name == "Travel Blogger" ? Get("vip_guest_travel_blogger", name) : name;

    internal static string Request(VipRequirement request) =>
        string.IsNullOrEmpty(request.id) ? request.description :
        Get("vip_request_" + request.id.Replace('-', '_'), request.description);

    // Saved VIP results contain display lines, not IDs. Translate only the UI copy.
    internal static System.Collections.Generic.IEnumerable<string> SavedRequests(System.Collections.Generic.IEnumerable<string> lines)
    {
        foreach (string line in lines)
        {
            if (line == null || !(line.StartsWith("[x] ") || line.StartsWith("[ ] ")))
            {
                yield return line;
                continue;
            }

            string name = line.Substring(4);
            string label = name switch
            {
                "Sunset coctail" or "Sunset cocktail" => Get("vip_request_welcome_basket", name),
                "Pool day" => Get("vip_request_room_preparation", name),
                "Seafood dinner" => Get("vip_request_photo_spot", name),
                "Local souvenirs" => Get("vip_request_local_souvenirs", name),
                _ => name
            };
            yield return line.Substring(0, 4) + label;
        }
    }

    internal static string Role(string name) => name switch
    {
        "Butler" => Get("role_butler", name),
        "Captain" => Get("role_captain", name),
        "Spa" => Get("building_spa", name),
        null or "" => string.Empty,
        _ => Get(name, name)
    };
}
