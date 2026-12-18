using System;
using System.Collections.Generic;
using System.Globalization;
using Form;
using Newtonsoft.Json.Linq;
using UnityEngine;
using Z_ByteSerialize;
using Z_DataSystem.Form;
using Z_Map;
using Z_Map.Form;
using Z_UnitSystem.Form;

public partial class ModCmd
{
    private static SceneForm.Data RequireScene()
    {
        return ModManager.instance.editingScene
            ?? throw new InvalidOperationException("Open a ModScene first. Only the current scene can be edited.");
    }

    // The editor position fields and named AddScene commands use the target, not the camera transform.
    private static Vector3 SceneCenter => CameraInstance.instance.tarTrs.position;

    private static JObject ReadCenter(SceneForm.Data scene)
    {
        var map = MapManager.instance;
        var pos = SceneCenter;
        var cell = map.utilCtrl.RealPos2MapPosInt(pos);
        var tile = map.utilCtrl.GetPlacementTile(pos)?.data;
        var center = new JObject
        {
            ["sceneUid"] = scene.uid,
            ["x"] = pos.x, ["y"] = pos.z, ["height"] = pos.y,
            ["angle"] = ModManager.instance.sceneCtrl.angle,
            ["placementTile"] = null
        };
        center.Set("pos", pos);
        center.Set("mapUnitSize", map.data.mainData.mapUnitSize);
        center.Set("mapPos", cell);
        center.Set("cellPos", map.utilCtrl.MapPos2RealPos(cell));
        if (tile != null)
        {
            var support = new JObject { ["uid"] = tile.uid };
            support.Set("mapPos", tile.mapPos);
            support.Set("pos", tile.pos);
            center["placementTile"] = support;
        }
        return center;
    }

    private static SceneForm.Data RequireScene(string uid)
    {
        var scene = RequireScene();
        if (!int.TryParse(uid, NumberStyles.Integer, CultureInfo.InvariantCulture, out int expected)
            || expected != scene.uid)
            throw new FormatException("Expected current sceneUid " + scene.uid + ". Check /forms.");
        return scene;
    }

    // Read the live scene, including hidden floors and off-screen units. Only
    // serialize matches; an object can enter the rectangle from outside it.
    private static JObject ReadArea(SceneForm.Data scene, float minX, float minY, float maxX, float maxY)
    {
        if (minX > maxX || minY > maxY)
            throw new FormatException("Usage: /area sceneUid minX minY maxX maxY");
        bool Inside(Vector3 pos) => pos.x >= minX && pos.x <= maxX && pos.z >= minY && pos.z <= maxY;
        var rows = new JArray();
        JObject Include(UnitForm.Data row, MapUnit unit = null)
        {
            if (rows.Count >= 2000)
                throw new FormatException("More than 2000 matches. Split the area into smaller rectangles.");
            var entry = DescribeUnit(row);
            if (unit != null) entry["productUid"] = unit.productInfo.Item1;
            rows.Add(entry);
            return entry;
        }
        foreach (var tile in TileUnitForm.DataByUid.Values)
            if (Inside(tile.pos)) Include(tile);
        var util = MapManager.instance.utilCtrl;
        foreach (var obj in ObjectUnitForm.DataByUid.Values)
        {
            // The editor also uses the fallback anchor box for renderer-less objects.
            bool hasModel = util.TryGetVisionBounds(obj, out var bounds);
            if (!Inside(obj.pos) && (bounds.min.x > maxX || bounds.max.x < minX
                || bounds.min.z > maxY || bounds.max.z < minY)) continue;
            var entry = Include(obj, obj.unit);
            entry["isObstacle"] = obj.isObstacle;
            if (!hasModel) entry["visualFallback"] = true;
            entry.Set("visualMin", bounds.min);
            entry.Set("visualMax", bounds.max);
        }
        foreach (var item in ItemUnitForm.DataByUid.Values)
            if (Inside(item.pos)) Include(item, item.unit);
        foreach (var ch in CharacterUnitForm.DataByUid.Values)
            if (Inside(ch.pos)) Include(ch, ch.unit);
        return new JObject { ["sceneUid"] = scene.uid, ["count"] = rows.Count, ["rows"] = rows };
    }

    private sealed class Placement
    {
        public ProductForm.Data product; // null only for a tile
        public Vector3 position;
        public float angle;
    }

    private static float SceneNumber(string input, bool integer = false)
    {
        if (integer)
        {
            if (int.TryParse(input, NumberStyles.Integer, CultureInfo.InvariantCulture, out int n)) return n;
            throw new FormatException("Tile coordinates must be integers.");
        }
        if (!float.TryParse(input, NumberStyles.Float, CultureInfo.InvariantCulture, out float value)
            || float.IsNaN(value) || float.IsInfinity(value))
            throw new FormatException("Expected a finite number: " + input);
        return value;
    }

    private static Placement PlanPlacement(string type, string name, Vector3 position, float angle)
    {
        var util = MapManager.instance.utilCtrl;
        if (!util.InLimit(util.RealPos2MapPosInt(position)))
            throw new FormatException("Position outside the map limits.");
        var plan = new Placement { position = position, angle = angle };
        switch (type)
        {
            case "tile": return plan;
            case "item":
                ItemProductForm.DataByNameProtouid.TryGetValue((name, 0), out var item);
                plan.product = item;
                break;
            case "object":
                ObjectProductForm.DataByNameProtouid.TryGetValue((name, 0), out var obj);
                plan.product = obj;
                break;
            case "character":
                CharacterProductForm.DataByNameProtouid.TryGetValue((name, 0), out var character);
                plan.product = character;
                break;
            default: throw new FormatException("Expected object, item, character or tile. See /help scene.");
        }
        if (plan.product == null) throw new FormatException($"Unknown {type} template '{name}'.");
        return plan;
    }

    private static JObject AddSceneCommand(string command)
    {
        var scene = RequireScene();
        int index = 0;
        var args = new List<string>();
        while (index < command.Length)
        {
            if (!TryReadArgument(command, ref index, out var arg, out var error))
                throw new FormatException(error);
            args.Add(arg);
            SkipWhiteSpace(command, ref index);
        }
        string type = args[0].Substring("AddScene".Length).ToLowerInvariant();
        bool tile = type == "tile";
        if (tile && args.Count != 4)
            throw new FormatException("Usage: AddSceneTile x y height");
        if (!tile && ((args.Count != 2 && args.Count != 5 && args.Count != 6) || string.IsNullOrWhiteSpace(args[1])))
            throw new FormatException($"Usage: {args[0]} name [x y height [angle]]. Quote names with spaces.");
        int start = tile ? 1 : 2;
        var position = args.Count == 2 ? SceneCenter : new Vector3(
            SceneNumber(args[start], tile), SceneNumber(args[start + 2], tile), SceneNumber(args[start + 1], tile));
        float angle = args.Count == 6 ? SceneNumber(args[5]) : ModManager.instance.sceneCtrl.angle;
        var plan = PlanPlacement(type, tile ? null : args[1], position, angle);
        var result = (JObject)ApplyPlacements(new[] { plan })[0];
        result["sceneUid"] = scene.uid;
        return result;
    }

    private static Placement ParsePlacement(JToken entry)
    {
        if (!(entry is JObject row) || row["type"]?.Type != JTokenType.String)
            throw new FormatException("Expected an object with a type. See /help scene.");
        string type = ((string)row["type"]).ToLowerInvariant();
        bool tile = type == "tile";
        foreach (var p in row.Properties())
            if (p.Name != "type" && p.Name != "x" && p.Name != "y" && p.Name != "height"
                && (tile || (p.Name != "name" && p.Name != "angle")))
                throw new FormatException("Unexpected field: " + p.Name);
        if (!tile && (row["name"]?.Type != JTokenType.String || string.IsNullOrWhiteSpace((string)row["name"])))
            throw new FormatException("Expected a template name.");
        float Number(string key)
        {
            var value = row[key];
            if (value?.Type != JTokenType.Integer && value?.Type != JTokenType.Float)
                throw new FormatException("Expected numeric " + key + ".");
            return SceneNumber((string)value, tile);
        }
        var position = new Vector3(Number("x"), Number("height"), Number("y"));
        float angle = row["angle"] == null ? ModManager.instance.sceneCtrl.angle : Number("angle");
        return PlanPlacement(type, (string)row["name"], position, angle);
    }

    private const int MaxPlacements = 100;

    private static JObject PlaceBatch(SceneForm.Data scene, JToken layout)
    {
        if (!(layout is JArray rows) || rows.Count == 0 || rows.Count > MaxPlacements)
            throw new FormatException($"Usage: /batch sceneUid [ ... ] (1–{MaxPlacements} placements). See /help scene.");
        var plans = new Placement[rows.Count];
        for (int i = 0; i < rows.Count; i++)
        {
            try { plans[i] = ParsePlacement(rows[i]); }
            catch (Exception e) { throw new FormatException($"rows[{i}]: {e.GetBaseException().Message}"); }
        }
        return new JObject { ["sceneUid"] = scene.uid, ["count"] = rows.Count, ["rows"] = ApplyPlacements(plans) };
    }

    private static JArray ApplyPlacements(Placement[] plans)
    {
        var editor = (ModSceneController)ModManager.instance.sceneCtrl;
        var rows = new JArray();
        editor.ApplyCommandPlacements(() =>
        {
            for (int i = 0; i < plans.Length; i++)
            {
                var plan = plans[i];
                try
                {
                    var row = Place(plan);
                    if (row == null)
                        throw new InvalidOperationException("Position occupied, duplicate or disallowed overlap.");
                    var result = DescribeUnit(row);
                    if (plan.product != null) result["productUid"] = plan.product.uid;
                    rows.Add(result);
                }
                catch (Exception error)
                {
                    var p = plan.position;
                    throw new InvalidOperationException($"rows[{i}] {plan.product?.name ?? "tile"} at " +
                        $"({p.x}, {p.z}, height {p.y}): {error.GetBaseException().Message}");
                }
            }
        });
        editor.ForceUpdate();
        return rows;
    }

    private static UnitForm.Data Place(Placement plan)
    {
        var asset = ModManager.instance.assetCtrl;
        var util = MapManager.instance.utilCtrl;
        UnitForm.Init();
        if (UnitForm.uidChain.PeekId() < 0)
            throw new InvalidOperationException("No free unit UIDs.");
        var pos = plan.position;
        if (plan.product == null)
            return asset.AddTile(util.RealPos2MapPosInt(pos));
        if (util.GetPlacementTile(pos) == null)
            throw new InvalidOperationException("No supporting tile.");
        switch (plan.product)
        {
            case ObjectProductForm.Data obj:
                GameManager.instance.saveCtrl.EnsureScenePrefab(obj, editorPlacement: true);
                return asset.AddObject(obj, pos, plan.angle);
            case ItemProductForm.Data item:
                GameManager.instance.saveCtrl.EnsureScenePrefab(item);
                return asset.AddItem(item, pos, plan.angle);
            case CharacterProductForm.Data character:
                return asset.AddCharacter(character, pos, plan.angle);
            default: throw new InvalidOperationException("Unsupported template.");
        }
    }

    private static JObject DescribeUnit(UnitForm.Data row)
    {
        var result = new JObject
        {
            ["form"] = row.GetType().DeclaringType.Name, ["uid"] = row.uid, ["name"] = row.name
        };
        result.Set("pos", row.pos);
        result.Set("euler", row.euler);
        if (row is TileUnitForm.Data tile) result.Set("mapPos", tile.mapPos);
        return result;
    }
}
