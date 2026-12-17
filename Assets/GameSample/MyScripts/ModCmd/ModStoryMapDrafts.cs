using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using Z_ByteSerialize;
using Z_Map;
using Z_Map.Form;
using Z_UnitSystem;
using Z_UnitSystem.Form;

// A draft lasts for one command. Never read another scene's Core file or
// defer a write until the next Story save: the editor owns the live map.
internal static class ModStoryMapDrafts
{
    internal static void Edit(object target, object draft, JObject after, List<string> fields)
    {
        var mod = ModManager.instance;
        if (mod.editingScene == null || !(mod.sceneCtrl is ModSceneController editor))
            throw new InvalidOperationException("Open a ModScene first.");

        if (draft is UnitForm.Data unit)
        {
            if (fields.Contains("extra") && !string.IsNullOrEmpty(unit.extra))
                JObject.Parse(unit.extra);
            if (fields.Contains("prefabName") && InstancePoolManager.instance.GetPrefab(unit.prefabName) == null)
                throw new FormatException("Unknown scene prefab: " + unit.prefabName);
        }
        if (draft is TileUnitForm.Data tile && fields.Contains("mapPos"))
        {
            var util = MapManager.instance.utilCtrl;
            if (!util.InLimit(tile.mapPos)) throw new FormatException("Tile outside map limits.");
            if (TileUnitForm.DataByMappos.TryGetValue(tile.mapPos, out var other) && other.uid != tile.uid)
                throw new FormatException("Duplicate tile mapPos.");
            if (!fields.Contains("pos"))
            {
                var old = (TileUnitForm.Data)target;
                after.Set("pos", old.pos + util.MapPos2RealPos(tile.mapPos - old.mapPos));
            }
        }
        if (draft is MapMainForm.Data main && fields.Contains("mapUnitSize")
            && (main.mapUnitSize.x <= 0 || main.mapUnitSize.y <= 0 || main.mapUnitSize.z <= 0))
            throw new FormatException("Map unit size must be positive.");
        editor.ApplyCommandEdit(target, after);
    }
}
