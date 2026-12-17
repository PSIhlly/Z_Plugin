using System;
using System.Globalization;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

// Shared with the offline migration tool. Each scene and progress row can
// originate from a different save, so never infer its version from the Story.
public static class StoryCoordinateMigration
{
    private const string VersionKey = "coordinateVersion";
    private const int Current = 1;
    private const decimal Offset = 500m;
    private static readonly decimal[] WorldShift = { Offset, Offset, Offset };

    public static void MarkCurrent(JObject record) => record[VersionKey] = Current;

    private static bool IsLegacy(JObject record)
    {
        if (record[VersionKey] == null) return true;
        if (record.Value<int>(VersionKey) != Current)
            throw new FormatException("Unsupported story coordinate version: " + record[VersionKey]);
        return false;
    }

    public static bool UpgradeProgress(JArray rows)
    {
        bool changed = false;
        foreach (JObject row in rows)
        {
            if (!IsLegacy(row)) continue;
            // targetScene.item2, Mission targets and event vectors were already user coordinates.
            Shift(row, "pos", WorldShift);
            MarkCurrent(row);
            changed = true;
        }
        return changed;
    }

    public static bool UpgradeScene(JObject scene)
    {
        if (!IsLegacy(scene)) return false;
        var cellShift = ParseVector((string)scene["mapUnitSize"] ?? "1|1|1");
        for (int i = 0; i < 3; i++)
        {
            if (cellShift[i] <= 0) throw new FormatException("Invalid legacy mapUnitSize.");
            cellShift[i] = decimal.Round(Offset / cellShift[i]);
        }
        foreach (string key in new[] { "mapJa", "itemJa", "characterJa", "objectJa" })
        {
            var value = scene[key];
            if (value == null || value.Type == JTokenType.Null) continue;
            var rows = value as JArray ?? JArray.Parse((string)value);
            foreach (JObject row in rows) UpgradeUnit(row, cellShift);
            if (value.Type == JTokenType.String) scene[key] = rows.ToString(Formatting.None);
        }
        if (scene["pendingUnits"] is JArray pending)
            foreach (JObject entry in pending) UpgradeUnit((JObject)entry["unit"], cellShift);
        MarkCurrent(scene);
        return true;
    }

    private static void UpgradeUnit(JObject row, decimal[] cellShift)
    {
        Shift(row, "pos", WorldShift);
        Shift(row, "mapPos", cellShift);
        // Unused character destinations default to zero, not the old map corner.
        if (row.Value<bool>("navEnabled") || (string)row["destination"] != "0|0|0")
            Shift(row, "destination", WorldShift);
    }

    private static decimal[] ParseVector(string value)
    {
        var parts = value.Split('|');
        if (parts.Length != 3) throw new FormatException("Invalid coordinate: " + value);
        return Array.ConvertAll(parts, s => decimal.Parse(s, NumberStyles.Float, CultureInfo.InvariantCulture));
    }

    private static void Shift(JObject row, string key, decimal[] shift)
    {
        string value = (string)row[key];
        if (string.IsNullOrEmpty(value)) return;
        var xyz = ParseVector(value);
        for (int i = 0; i < 3; i++) xyz[i] -= shift[i];
        row[key] = string.Join("|", Array.ConvertAll(xyz, n => n.ToString("G29", CultureInfo.InvariantCulture)));
    }
}
