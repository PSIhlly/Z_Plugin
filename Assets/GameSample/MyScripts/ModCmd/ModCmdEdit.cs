using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Form;
using Newtonsoft.Json.Linq;
using Z_ByteSerialize;
using Z_Code.Form;
using Z_DataSystem.Form;
using Z_Map.Form;

public partial class ModCmd
{
    private static JToken NewRow(StoryTable table, string name)
    {
        var assets = ModManager.instance.assetCtrl;
        var rows = table.rows();
        var prop = table.type.GetProperty("name") ?? throw new FormatException("Use /lab Form \"label\" to create a label.");
        object FindRow() => rows.Values.Cast<object>().FirstOrDefault(row => table.Owns(row)
            && (!(row is ProductForm.Data product) || product.protoUid == 0) && (string)prop.GetValue(row) == name);
        if (FindRow() != null) throw new FormatException("Name already exists.");
        switch (table.name)
        {
            case nameof(CharacterProductForm): assets.CreateCharacter(name: name); break;
            case nameof(ObjectProductForm): assets.CreateObject(name: name); break;
            case nameof(ItemProductForm): assets.CreateItem(name: name); break;
            case nameof(SkillProductForm): assets.CreateSkill(name: name); break;
            case nameof(CharacterParamForm): assets.CreateCharacterArg(name); break;
            case nameof(MapObjectParamForm): assets.CreateSceneObjectArg(name); break;
            case nameof(ItemParamForm): assets.CreateItemArg(name); break;
            case nameof(SkillParamForm): assets.CreateSkillArg(name); break;
            case nameof(PassTypeForm): assets.CreatePassType(name); break;
            case nameof(MapMaskForm): assets.CreateMask(name: name); break;
            case nameof(MapTextureForm): assets.CreateTex(name: name); break;
            case nameof(EventProgramDataForm): assets.CreateEvent(name: name); break;
            case nameof(EventGlobalVariableForm): assets.CreateGlobalVar(name); break;
            case nameof(EffectForm): assets.CreateEffect(name: name); break;
            case nameof(MissionForm): assets.CreateMission(name: name); break;
            case nameof(SceneForm): assets.CreateScene(name); break;
            default: throw new FormatException("Use /patch for singletons or import assets from ModStory.");
        }
        var created = FindRow() ?? throw new InvalidOperationException("Row not created. Check capacity.");
        return new JObject { [table.key] = (int)table.type.GetProperty(table.key).GetValue(created), ["name"] = name };
    }

    private static readonly string[] Compiled = { "zCode", "zCodeMap", "paramCount", "returnValue" };

    private static bool Locked(StoryTable table, string field) =>
        field == table.key || field == "protoUid" || field == "hash" || field == "belong"
        || (table.type == typeof(EventProgramDataForm.Data) && Compiled.Contains(field))
        || (table.sceneOnly && (field == "enteredScene" || field == "collidingUnitUid"))
        || (table.type == typeof(MapMainForm.Data) && field.EndsWith("Ja", StringComparison.Ordinal));

    // Z_Json logs the entire owner on a conversion error. Reject malformed
    // wrappers before decoding, including embedded parameter Box JSON.
    private static void ValidateInput(Type type, JToken value, string path)
    {
        if (value.Type == JTokenType.Null && !type.IsValueType) return;
        if (typeof(IList).IsAssignableFrom(type) || typeof(IDictionary).IsAssignableFrom(type))
        {
            if (!(value is JArray list)) throw new FormatException("Expected array: " + path);
            var args = type.GetGenericArguments();
            foreach (var entry in list)
            {
                if (!(entry is JObject pair) || pair["v"] == null || (args.Length == 2 && pair["k"] == null))
                    throw new FormatException("Use [{\"v\":...}] or [{\"k\":...,\"v\":...}] for " + path);
                if (args.Length == 2) ValidateInput(args[0], pair["k"], path + ".k");
                ValidateInput(args[args.Length - 1], pair["v"], path + ".v");
            }
        }
        else if (Z_Json.extra.ContainsKey(type))
        {
            if (!(value is JObject obj)) throw new FormatException("Expected object: " + path);
            foreach (var part in obj.Properties())
            {
                var property = type.GetProperty(part.Name);
                if (property == null) throw new FormatException("Unknown field: " + path + "." + part.Name);
                if (part.Name == "v" && typeof(GameParamForm.Data).IsAssignableFrom(type))
                {
                    var text = (string)part.Value;
                    if (!string.IsNullOrEmpty(text)) ValidateBox(text);
                }
                else ValidateInput(property.PropertyType, part.Value, path + "." + part.Name);
            }
        }
        else if (type.IsEnum || type == typeof(int))
        {
            if (value.Type != JTokenType.Integer || (type.IsEnum && !Enum.IsDefined(type, (int)value)))
                throw new FormatException("Expected valid integer/enum: " + path);
            _ = (int)value;
        }
        else if (type == typeof(float))
        {
            if ((value.Type != JTokenType.Float && value.Type != JTokenType.Integer) ||
                float.IsInfinity((float)value) || float.IsNaN((float)value)) throw new FormatException("Expected finite number: " + path);
        }
        else if ((type == typeof(string) && value.Type != JTokenType.String) ||
            (type == typeof(bool) && value.Type != JTokenType.Boolean))
            throw new FormatException("Expected " + type.Name + ": " + path);
    }

    // Z_Json intentionally tolerates some bad values while loading old saves.
    // A live edit must instead reject lossy conversions and misspelled nested keys.
    private static void CheckShape(JToken input, JToken encoded, string path)
    {
        if (input is JObject obj && encoded is JObject result)
        {
            foreach (var p in obj.Properties()) CheckShape(p.Value, result[p.Name], path + "." + p.Name);
            return;
        }
        if (input is JArray items && encoded is JArray list && items.Count == list.Count)
        {
            for (int i = 0; i < items.Count; i++) CheckShape(items[i], list[i], path + "." + i);
            return;
        }
        if (encoded?.Type == JTokenType.Float && (input.Type == JTokenType.Integer || input.Type == JTokenType.Float)
            && !float.IsNaN((float)input) && !float.IsInfinity((float)input) && (float)input == (float)encoded) return;
        if (encoded != null && JToken.DeepEquals(input, encoded)) return;
        if (input.Type == JTokenType.String && encoded?.Type == JTokenType.String &&
            (path == "v" || path.EndsWith(".v", StringComparison.Ordinal)) && ((string)encoded).StartsWith("{"))
        {
            CheckShape(ParseJson((string)input), ParseJson((string)encoded), path);
            return;
        }
        throw new FormatException("Unknown field or invalid value: " + path + ". Check /schema and /get.");
    }

    private static void ApplyPatch(StoryTable table, object target, JObject current, JObject merged,
        List<string> fields)
    {
        if (target is AssetForm.Data asset && GlobalDefaultHelper.IsEmptyAsset(asset))
            throw new FormatException("Reserved empty asset.");
        foreach (string field in fields)
        {
            if (Locked(table, field)) throw new FormatException("Read-only field: " + field);
            if (current[field] == null && table.Read(table.example())[field] == null)
                throw new FormatException("Unknown field: " + field);
            if (merged[field].Type == JTokenType.Null && field != "showCondition" && field != "adEvent")
                throw new FormatException("Use an empty string/list instead of null: " + field);
            ValidateInput(table.type.GetProperty(field).PropertyType, merged[field], field);
        }
        if (target is GameParamForm.Data && fields.Contains("v"))
            ValidateBox((string)merged["v"]);
        var draft = table.Decode(merged);
        var roundTrip = table.Read(draft);
        foreach (var field in fields)
            CheckShape(merged[field], roundTrip[field], field);

        if (table.sceneOnly)
        {
            ModStoryMapDrafts.Edit(target, draft, roundTrip, fields);
            return;
        }
        if (fields.Contains("name") && !Equals((string)current["name"], (string)merged["name"]))
        {
            var name = (string)merged["name"];
            var nameProp = table.type.GetProperty("name");
            if (string.IsNullOrWhiteSpace(name) || table.rows().Values.Cast<object>().Any(row =>
                !ReferenceEquals(row, target) && (string)nameProp.GetValue(row) == name &&
                (!(row is ProductForm.Data p) || p.protoUid == ((ProductForm.Data)target).protoUid)))
                throw new FormatException("Empty or duplicate name: " + name);
        }
        if (fields.Contains("labId") && (int)merged["labId"] != 0
            && (!LabForm.TryGetData((int)merged["labId"], out var lab) || lab.belong != table.name))
            throw new FormatException("Label does not belong to " + table.name);
        if (draft is CharacterProductForm.Data character && character.size < 1)
            throw new FormatException("Character size must be >= 1.");
        if (draft is StoryForm.Data story && fields.Contains("icon"))
            Convert.FromBase64String(story.icon);
        if (draft is EventProgramDataForm.Data program && fields.Contains("code"))
        {
            if (!program.TryApplyCode(program.code, out _, out var errors))
                throw new FormatException(string.Join("\n", errors));
            fields.AddRange(Compiled);
        }

        // Never Reset the entire row: assets have non-persistent bytes/path and
        // open pages can still own references to untouched nested data.
        bool renamedParam = false;
        if (target is GameParamForm.Data existing && draft is GameParamForm.Data next)
        {
            if (existing.name != next.name)
            {
                var assets = ModManager.instance.assetCtrl;
                switch (existing)
                {
                    case CharacterParamForm.Data _: assets.RenameCharacterParam(existing.name, next.name); break;
                    case ItemParamForm.Data _: assets.RenameItemParam(existing.name, next.name); break;
                    case MapObjectParamForm.Data _: assets.RenameSceneObjectParam(existing.name, next.name); break;
                    case SkillParamForm.Data _: assets.RenameSkillParam(existing.name, next.name); break;
                }
                renamedParam = true;
            }
            if (fields.Contains("v")) existing.SetValue(next.GetValue());
        }
        foreach (string field in fields)
        {
            if (renamedParam && field == "name") continue;
            var prop = table.type.GetProperty(field);
            prop.SetValue(target, prop.GetValue(draft));
        }
    }

    private static void ValidateBox(string text)
    {
        if (!(ParseJson(text) is JObject obj)) throw new FormatException("Expected Box JSON inside v.");
        ValidateInput(typeof(BoxDataForm.Data), obj, "v");
        CheckShape(obj, BoxDataForm.GetJoByData(BoxDataForm.GetDataByJo(obj)), "v");
    }
}
