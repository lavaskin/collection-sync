using CollectionSync.Core;
using Newtonsoft.Json.Linq;

namespace CollectionSync;

/// <summary>Reads Glamourer's design and state JSON into the plain values Core compares.</summary>
internal static class DesignLookReader
{
    public static DesignLook FromDesign(JObject design)
        => Read(design, onlyApplied: true);

    public static DesignLook FromState(JObject state)
        => Read(state, onlyApplied: false);

    private static DesignLook Read(JObject source, bool onlyApplied)
        => new(
            ReadFields<int>(source["Customize"], "Value", onlyApplied),
            // Hat, visor, weapon and ear visibility sit beside the gear slots but have no item to compare.
            ReadFields<ulong>(source["Equipment"], "ItemId", onlyApplied));

    private static Dictionary<string, T> ReadFields<T>(JToken? section, string valueName, bool onlyApplied)
        where T : struct
    {
        var fields = new Dictionary<string, T>(StringComparer.Ordinal);
        if (section is not JObject sectionObj)
            return fields;

        foreach (var prop in sectionObj.Properties())
        {
            if (prop.Value is not JObject field)
                continue;
            if (onlyApplied && field["Apply"]?.Value<bool>() != true)
                continue;
            if (field[valueName] is not { Type: JTokenType.Integer } value)
                continue;

            fields[prop.Name] = value.Value<T>();
        }

        return fields;
    }
}
