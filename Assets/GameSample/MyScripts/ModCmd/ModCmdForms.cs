using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Form;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Z_ByteSerialize;
using Z_Code.Form;
using Z_DataSystem.Form;
using Z_Map;
using Z_Map.Form;
using Z_Ui.Form;
using Z_UnitSystem.Form;

public partial class ModCmd
{
    // Only authored Core tables, not every type that happens to have a DataByUid.
    // Evaluate dictionaries on demand: Init/Clear and story switches replace them.
    private sealed class StoryTable
    {
        public Type type;
        public string name => type.DeclaringType.Name;
        public string key;
        public Func<IDictionary> rows;
        public Func<object> example;
        public bool sceneOnly => type == typeof(MapMainForm.Data) || typeof(UnitForm.Data).IsAssignableFrom(type);
        public JObject Read(object row)
        {
            var json = Z_Json.extra[type].Item1(row);
            if (row is MapMainForm.Data)
            {
                // These strings are snapshots from the last load/save, not live rows.
                json.Remove("mapJa");
                json.Remove("objectJa");
                json.Remove("characterJa");
                json.Remove("itemJa");
            }
            return json;
        }
        public object Decode(JObject json) => Z_Json.extra[type].Item2(json);

        public bool Owns(object data)
        {
            if (data == null || data.GetType() != type) return false;
            if (data is StoryForm.Data) return ReferenceEquals(data, GameManager.instance.curStory);
            if (data is LabForm.Data lab) return lab.belong != nameof(GameCmdDataForm);
            if (data is ObjectProductForm.Data product) return product.protoUid == 0;
            return true;
        }
    }

    private static StoryTable Table<T>(Func<Dictionary<int, T>> rows, Func<T> example)
    {
        return new StoryTable
        {
            type = typeof(T), key = typeof(T).GetProperty("uid") != null ? "uid" : "id",
            rows = rows == null ? null : () => rows(), example = () => example()
        };
    }

    private static readonly StoryTable[] StoryTables =
    {
        Table(() => StoryForm.DataById, () => StoryForm.defaultData),
        Table(() => ProgressForm.DataByUid, () => ProgressForm.defaultData),
        Table(() => LabForm.DataById, () => LabForm.defaultData),
        Table(() => PassTypeForm.DataById, () => PassTypeForm.defaultData),
        Table(() => MapTextureForm.DataById, () => MapTextureForm.defaultData),
        Table(() => MapMaskForm.DataById, () => MapMaskForm.defaultData),
        Table(() => MapObjectParamForm.DataByUid, () => MapObjectParamForm.defaultData),
        Table(() => ObjectProductForm.DataByUid, () => ObjectProductForm.defaultData),
        Table(() => CharacterParamForm.DataByUid, () => CharacterParamForm.defaultData),
        Table(() => CharacterProductForm.DataByUid, () => CharacterProductForm.defaultData),
        Table(() => SkillParamForm.DataByUid, () => SkillParamForm.defaultData),
        Table(() => SkillProductForm.DataByUid, () => SkillProductForm.defaultData),
        Table(() => ItemParamForm.DataByUid, () => ItemParamForm.defaultData),
        Table(() => ItemProductForm.DataByUid, () => ItemProductForm.defaultData),
        Table(() => EffectForm.DataByUid, () => EffectForm.defaultData),
        Table(() => MissionForm.DataById, () => MissionForm.defaultData),
        Table(() => EventProgramDataForm.DataByUid, () => EventProgramDataForm.defaultData),
        Table(() => EventGlobalVariableForm.DataByUid, () => EventGlobalVariableForm.defaultData),
        Table(() => SceneForm.DataByUid, () => SceneForm.defaultData),
        Table(() => StoryTexAssetForm.DataById, () => StoryTexAssetForm.defaultData),
        Table(() => StoryAudioAssetForm.DataById, () => StoryAudioAssetForm.defaultData),
        Table(() => StoryVideoAssetForm.DataById, () => StoryVideoAssetForm.defaultData),
        Table(() =>
        {
            var main = MapManager.instance.data.mainData;
            return new Dictionary<int, MapMainForm.Data> { [main.uid] = main };
        }, () => MapMainForm.defaultData),
        Table(() => TileUnitForm.DataByUid, () => TileUnitForm.defaultData),
        Table(() => ObjectUnitForm.DataByUid, () => ObjectUnitForm.defaultData),
        Table(() => CharacterUnitForm.DataByUid, () => CharacterUnitForm.defaultData),
        Table(() => ItemUnitForm.DataByUid, () => ItemUnitForm.defaultData),
        // Inline rows belong to an owning field and have no independent registry.
        Table(null, () => CharacterAnimForm.defaultData),
        Table(null, () => CharacterAnimClipForm.defaultData),
        Table(null, () => MapModelForm.defaultData),
        Table(null, () => EffectClipForm.defaultData),
        Table(null, () => ShowConditionForm.defaultData),
        Table(null, () => EventTriggerForm.defaultData),
        Table(null, () => BoxDataForm.defaultData),
        Table(null, () => ClipForm.defaultData)
    };

    private static StoryTable Lookup(string name)
    {
        return StoryTables.FirstOrDefault(t => t.name.Equals(name, StringComparison.OrdinalIgnoreCase)
            || t.name.Equals(name + "Form", StringComparison.OrdinalIgnoreCase))
            ?? throw new FormatException("Unknown Form: " + name + ". Use /forms.");
    }

    internal static string Display(JToken value) => value.Type == JTokenType.String
        ? (string)value : value.ToString(Formatting.Indented);

    private static JToken StoryRequest(string command, out bool changed)
    {
        changed = false;
        int index = 0;
        string Arg()
        {
            if (!TryReadArgument(command, ref index, out string text, out var error))
                throw new FormatException(error + " See /help.");
            SkipWhiteSpace(command, ref index);
            return text;
        }
        void End()
        {
            if (index < command.Length) throw new FormatException("Unexpected argument. See /help.");
        }

        string op = Arg().ToLowerInvariant();
        if (op == "/help")
        {
            string topic = index < command.Length ? Arg().ToLowerInvariant() : "";
            End();
            return StoryHelp(topic);
        }
        var story = GameManager.instance.curStory;
        if (story == null)
            throw new InvalidOperationException("Open ModStory first.");
        if (op == "/center")
        {
            End();
            return ReadCenter(RequireScene());
        }
        if (op == "/area")
        {
            var scene = RequireScene(Arg());
            float minX = SceneNumber(Arg()), minY = SceneNumber(Arg());
            float maxX = SceneNumber(Arg()), maxY = SceneNumber(Arg());
            End();
            return ReadArea(scene, minX, minY, maxX, maxY);
        }
        if (op == "/batch")
        {
            var scene = RequireScene(Arg());
            var result = PlaceBatch(scene, ParseJson(command.Substring(index)));
            changed = true;
            return result;
        }
        if (op == "/forms")
        {
            End();
            var scene = ModManager.instance.editingScene;
            return new JObject
            {
                ["storyId"] = story.id, ["name"] = story.name,
                ["sceneUid"] = scene?.uid,
                ["center"] = scene == null ? null : ReadCenter(scene),
                ["forms"] = new JArray(StoryTables.Where(t => t.rows != null && !t.sceneOnly).Select(t => t.name)),
                ["embedded"] = new JArray(StoryTables.Where(t => t.rows == null).Select(t => t.name)),
                ["sceneForms"] = new JArray(StoryTables.Where(t => t.sceneOnly).Select(t => t.name + "@sceneUid"))
            };
        }
        if (op == "/check") { End(); return ModManager.instance.checkCtrl.Check(); }
        if (op == "/import" || op == "/upload")
        {
            string kind = Arg().ToLowerInvariant(), source = Arg();
            string value = index < command.Length ? Arg() : null;
            int labId = index < command.Length ? int.Parse(Arg()) : 0;
            End();
            return ImportMedia(kind, source, value, labId, op == "/upload", out changed);
        }
        if (op == "/lab")
        {
            var owner = Lookup(Arg());
            var name = Arg();
            End();
            if (owner.type.GetProperty("labId") == null || string.IsNullOrWhiteSpace(name))
                throw new FormatException("Expected a label name and Form with labId.");
            int id = owner.type == typeof(EventProgramDataForm.Data)
                ? LabForm.GetOrCreate(name, owner.name) : LabForm.GetOrCreateDisplayName(name, owner.name);
            if (id <= 0) throw new FormatException("Cannot create label.");
            changed = true;
            return LabForm.GetJoByData(LabForm.DataById[id]);
        }
        if (op == "/commands")
        {
            string filter = index < command.Length ? Arg() : "";
            End();
            return new JArray(GameCmdDataForm.DataByUid.Values.OrderBy(c => c.uid)
                .Where(c => c.name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0)
                .Select(c => new JObject { ["name"] = c.name, ["example"] = c.defaultCode,
                    ["params"] = new JArray(c.prmTypes ?? new List<string>()), ["returns"] = new JArray(c.retTypes ?? new List<string>()) }));
        }
        if (op != "/list" && op != "/find" && op != "/bind" && op != "/schema" && op != "/get" && op != "/set" && op != "/patch" && op != "/new")
            throw new FormatException("Unknown command: " + op + ". See /help.");

        var parts = Arg().Split('@');
        var table = Lookup(parts[0]);
        if (table.sceneOnly)
        {
            int uid = RequireScene().uid;
            if (parts.Length > 1 && (parts.Length != 2 || !int.TryParse(parts[1], out int requested) || requested != uid))
                throw new FormatException($"Only the open scene is available. Use {table.name}@{uid}.");
        }
        else if (parts.Length != 1) throw new FormatException("Unexpected @sceneUid.");
        if (op == "/schema")
        {
            End();
            var sample = table.Read(table.example());
            var fields = new JObject();
            foreach (var prop in sample.Properties())
                fields[prop.Name] = TypeLabel(table.type.GetProperty(prop.Name).PropertyType);
            return new JObject { ["form"] = table.name, ["key"] = table.key, ["fields"] = fields,
                ["readOnly"] = new JArray(sample.Properties().Where(p => Locked(table, p.Name)).Select(p => p.Name)),
                ["example"] = sample };
        }
        if (table.rows == null) throw new FormatException("Nested Form. Use /get or /patch on the owner.");
        if (op == "/new")
        {
            string name = Arg();
            End();
            if (table.sceneOnly || string.IsNullOrWhiteSpace(name))
                throw new FormatException("Usage: /new Form \"name\"");
            var added = NewRow(table, name);
            changed = true;
            return added;
        }

        var rows = table.rows();
        if (op == "/list" || op == "/find")
        {
            string filter = op == "/find" ? Arg() : "";
            int offset = index < command.Length ? int.Parse(Arg()) : 0;
            int limit = index < command.Length ? int.Parse(Arg()) : 50;
            End();
            if (offset < 0 || limit < 1 || limit > 200) throw new FormatException("offset >= 0, limit 1..200.");
            var nameProp = table.type.GetProperty("name");
            string Name(object row) => row is LabForm.Data label ? LabForm.GetDisplayName(label.id) : (string)nameProp?.GetValue(row);
            var ids = rows.Keys.Cast<int>().Where(k => table.Owns(rows[k]) && (filter.Length == 0 ||
                (Name(rows[k]) ?? "").IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0)).OrderBy(k => k).ToArray();
            var page = new JArray();
            foreach (int id in ids.Skip(offset).Take(limit))
            {
                var row = rows[id];
                var item = new JObject { [table.key] = id };
                if (row is UnitForm.Data unit)
                {
                    item["name"] = unit.name;
                    item.Set("pos", unit.pos);
                    if (unit is TileUnitForm.Data tile) item.Set("mapPos", tile.mapPos);
                }
                else if (row is LabForm.Data lab)
                {
                    item["name"] = LabForm.GetDisplayName(id);
                    item["belong"] = lab.belong;
                }
                else if (row is AssetForm.Data asset) item = MediaInfo(asset);
                else item["name"] = Name(row);
                page.Add(item);
            }
            return new JObject { ["total"] = ids.Length, ["rows"] = page };
        }
        int key = int.Parse(Arg());
        object target = rows[key];
        if (!table.Owns(target))
            throw new FormatException(table.sceneOnly ? "No such row in the open scene." : "No such row in this Story.");
        if (op == "/bind")
        {
            int textureId = int.Parse(Arg());
            string slot = index < command.Length ? Arg().ToLowerInvariant() : "main";
            End();
            var result = BindTexture(table, target, key, textureId, slot);
            changed = true;
            return result;
        }
        var current = table.Read(target);
        if (op == "/get")
        {
            string path = index < command.Length ? Arg() : "";
            End();
            return path.Length == 0 ? current : At(current, path);
        }
        var merged = (JObject)current.DeepClone();
        var fieldsToWrite = new List<string>();
        if (op == "/set")
        {
            string path = Arg();
            var slot = At(merged, path);
            fieldsToWrite.Add(path.Split('.')[0]);
            slot.Replace(ParseJson(command.Substring(index)));
        }
        else
        {
            if (!(ParseJson(command.Substring(index)) is JObject patch) || !patch.HasValues)
                throw new FormatException("Expected non-empty JSON object.");
            fieldsToWrite.AddRange(patch.Properties().Select(p => p.Name));
            MergePreservingMissing(merged, patch);
        }
        ApplyPatch(table, target, current, merged, fieldsToWrite);
        changed = true;
        return new JObject { ["form"] = table.name, [table.key] = key, ["changed"] = new JArray(fieldsToWrite) };
    }

    private static JToken At(JToken token, string path)
    {
        foreach (var part in path.Split('.'))
        {
            if (token is JObject obj && obj.TryGetValue(part, out var child)) token = child;
            else if (token is JArray array && int.TryParse(part, out int n) && n >= 0 && n < array.Count) token = array[n];
            else throw new FormatException("No such path: " + path);
        }
        return token;
    }

    private static JToken ParseJson(string text)
    {
        using var reader = new JsonTextReader(new StringReader(text)) { DateParseHandling = DateParseHandling.None, MaxDepth = 64 };
        var value = JToken.ReadFrom(reader);
        if (reader.Read()) throw new FormatException("Unexpected text after JSON.");
        return value;
    }

    private static string TypeLabel(Type t)
    {
        if (t.IsEnum) return t.Name + ": " + string.Join(", ", Enum.GetValues(t).Cast<object>().Select(v => v + "=" + Convert.ToInt32(v)));
        if (t.IsGenericType) return t.Name.Split('`')[0] + "(" + string.Join(", ", t.GetGenericArguments().Select(TypeLabel)) + ")";
        return t.DeclaringType?.Name ?? t.Name;
    }
}
