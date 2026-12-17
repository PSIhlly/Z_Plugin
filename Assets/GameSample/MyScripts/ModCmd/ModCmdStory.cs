using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using Form;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using Z_DataSystem.Form;
using Z_Map;
using Z_Map.Form;

public partial class ModCmd
{
    private enum Operation
    {
        Add,
        Del,
        Copy,
        Set
    }

    private sealed class FormApi
    {
        public string commandName;
        public string keyName;
        public PropertyInfo key;
        public PropertyInfo name;
        public PropertyInfo protoUid;
        public PropertyInfo defaultData;
        public PropertyInfo dataByKey;
        public MethodInfo addData;
        public MethodInfo removeData;
        public MethodInfo getJoByData;
        public MethodInfo getDataByJo;
    }

    private static Dictionary<string, FormApi> forms;

    private static bool Add(FormApi form, string name, out string result)
    {
        if (Find(form, name) != null)
        {
            result = $"{form.commandName} '{name}' already exists.";
            return false;
        }

        var data = form.defaultData.GetValue(null);
        form.key.SetValue(data, -1);
        form.name.SetValue(data, name);
        form.protoUid?.SetValue(data, 0);
        if (data is ObjectProductForm.Data sceneObject)
        {
            // New Objects use a full-size Collider without changing the shared
            // MapModel default, existing Products, Copy or Set behavior.
            sceneObject.model = sceneObject.model?.Copy() ?? MapModelForm.defaultData;
            sceneObject.model.colliderScale = 1f;
        }
        if (data is EffectForm.Data effect)
        {
            // The generated default has null clips, while the Effect editor
            // expects the same initial frame that its New button creates.
            effect.clips = new List<List<EffectClipForm.Data>>
            {
                new List<EffectClipForm.Data>
                {
                    new EffectClipForm.Data(-1, GlobalDefaultHelper.DefaultTexId, 1,
                        Vector3.zero, 0, Vector3.one, 1, true)
                }
            };
        }

        var uid = (int)form.addData.Invoke(null, new object[] { data });
        if (uid < 0)
        {
            result = $"Failed to add {form.commandName} '{name}'.";
            return false;
        }

        result = $"Added {form.commandName} '{name}' ({form.keyName} {uid}).";
        return true;
    }

    private static bool Delete(FormApi form, string name, out string result)
    {
        var data = Find(form, name);
        if (data == null)
        {
            result = $"{form.commandName} '{name}' was not found.";
            return false;
        }

        form.removeData.Invoke(null, new[] { form.key.GetValue(data) });
        result = $"Deleted {form.commandName} '{name}'.";
        return true;
    }

    private static bool Copy(FormApi form, string name, out string result)
    {
        var source = Find(form, name);
        if (source == null)
        {
            result = $"{form.commandName} '{name}' was not found.";
            return false;
        }

        var copyName = GetCopyName(form, GetName(form, source), GetProtoUid(form, source));

        // Generated Data.Copy(false) only clones the outer List/Dictionary containers.
        // Round-trip the complete persisted payload so nested Form data (animations,
        // event triggers, model data, parameters, and so on) is also recreated.
        var snapshot = (JObject)form.getJoByData.Invoke(null, new[] { source });
        snapshot[form.keyName] = -1;
        snapshot["name"] = copyName;
        var copy = form.getDataByJo.Invoke(null, new object[] { snapshot });

        var uid = (int)form.addData.Invoke(null, new object[] { copy });
        if (uid < 0)
        {
            result = $"Failed to copy {form.commandName} '{name}'.";
            return false;
        }

        result = $"Copied {form.commandName} '{name}' to '{copyName}' ({form.keyName} {uid}).";
        return true;
    }

    private static bool Set(FormApi form, string name, JObject patch, out string result)
    {
        var target = Find(form, name);
        if (target == null)
        {
            result = $"{form.commandName} '{name}' was not found.";
            return false;
        }

        var table = Lookup(target.GetType().DeclaringType.Name);
        var current = table.Read(target);
        var merged = (JObject)current.DeepClone();
        // Older named commands accept a complete saved row but never re-key it.
        patch.Remove(form.keyName);
        if (target is EventProgramDataForm.Data && patch["code"] != null)
            foreach (var derived in Compiled) patch.Remove(derived);
        if (patch["protoUid"] != null && JToken.DeepEquals(patch["protoUid"], current["protoUid"])) patch.Remove("protoUid");
        MergePreservingMissing(merged, patch);

        var key = (int)form.key.GetValue(target);
        ApplyPatch(table, target, current, merged, patch.Properties().Select(p => p.Name).ToList());
        result = $"Set {form.commandName} '{name}' ({form.keyName} {key}).";
        return true;
    }

    private static void MergePreservingMissing(JObject current, JObject patch)
    {
        foreach (var property in patch.Properties())
        {
            if (property.Value is JObject patchObject && current[property.Name] is JObject currentObject)
            {
                MergePreservingMissing(currentObject, patchObject);
            }
            else
            {
                current[property.Name] = property.Value.DeepClone();
            }
        }
    }

    private static object Find(FormApi form, string name)
    {
        return GetData(form)
            .FirstOrDefault(data =>
                (form.protoUid == null || GetProtoUid(form, data) == 0) &&
                string.Equals(GetName(form, data), name, StringComparison.Ordinal));
    }


    private static IEnumerable<object> GetData(FormApi form)
    {
        var dictionary = (IDictionary)form.dataByKey.GetValue(null);
        foreach (DictionaryEntry entry in dictionary)
            yield return entry.Value;
    }

    private static string GetName(FormApi form, object data)
    {
        return (string)form.name.GetValue(data);
    }

    private static int GetProtoUid(FormApi form, object data)
    {
        return form.protoUid == null ? 0 : (int)form.protoUid.GetValue(data);
    }

    private static string GetCopyName(FormApi form, string sourceName, int protoUid)
    {
        var baseName = sourceName + " Copy";
        var candidate = baseName;
        var suffix = 2;
        while (GetData(form).Any(data =>
                   (form.protoUid == null || GetProtoUid(form, data) == protoUid) &&
                   string.Equals(GetName(form, data), candidate, StringComparison.Ordinal)))
        {
            candidate = baseName + " " + suffix;
            suffix++;
        }
        return candidate;
    }

    private static Dictionary<string, FormApi> GetForms()
    {
        if (forms != null)
            return forms;

        forms = new Dictionary<string, FormApi>(StringComparer.OrdinalIgnoreCase);
        RegisterAlias("Character", typeof(CharacterProductForm));
        RegisterAlias("Item", typeof(ItemProductForm));
        RegisterAlias("Skill", typeof(SkillProductForm));
        RegisterAlias("Object", typeof(ObjectProductForm));

        RegisterAlias("SceneObject", typeof(ObjectProductForm));
        RegisterAlias("Effect", typeof(EffectForm));
        RegisterAlias("Event", typeof(EventProgramDataForm));
        RegisterAlias("Mission", typeof(MissionForm));
        RegisterAlias("Tile", typeof(MapTextureForm));

        return forms;
    }

    private static void RegisterAlias(string commandName, Type formType)
    {
        var dataType = formType.GetNestedType("Data", BindingFlags.Public | BindingFlags.NonPublic);
        var api = dataType == null ? null : CreateApi(formType, dataType, commandName);
        if (api != null)
            forms[commandName] = api;
    }

    private static FormApi CreateApi(Type formType, Type dataType, string commandName)
    {
        const BindingFlags staticFlags = BindingFlags.Public | BindingFlags.Static;
        const BindingFlags instanceFlags = BindingFlags.Public | BindingFlags.Instance;
        var dataByKey = formType.GetProperty("DataByUid", staticFlags) ?? formType.GetProperty("DataById", staticFlags);
        var keyName = dataByKey?.Name == "DataByUid" ? "uid" : "id";

        var api = new FormApi
        {
            commandName = "Story" + commandName,
            keyName = keyName,
            key = dataType.GetProperty(keyName, instanceFlags),
            name = dataType.GetProperty("name", instanceFlags),
            protoUid = dataType.GetProperty("protoUid", instanceFlags),
            defaultData = formType.GetProperty("defaultData", staticFlags),
            dataByKey = dataByKey,
            addData = formType.GetMethod("AddData", staticFlags, null, new[] { dataType }, null),
            removeData = formType.GetMethod("RemoveData", staticFlags, null, new[] { typeof(int) }, null),
            getJoByData = formType.GetMethod("GetJoByData", staticFlags, null, new[] { dataType }, null),
            getDataByJo = formType.GetMethod("GetDataByJo", staticFlags, null, new[] { typeof(JObject) }, null)
        };

        return api.key == null || api.name == null || api.defaultData == null || api.dataByKey == null ||
               api.addData == null || api.removeData == null || api.getJoByData == null ||
               api.getDataByJo == null
            ? null
            : api;
    }


    private static bool TryParse(
        string command,
        out Operation operation,
        out string formName,
        out string dataName,
        out JObject patch,
        out string error)
    {
        operation = default;
        formName = null;
        dataName = null;
        patch = null;
        error = null;

        if (string.IsNullOrWhiteSpace(command))
        {
            error = "Command is empty.";
            return false;
        }

        var index = 0;
        SkipWhiteSpace(command, ref index);
        var commandStart = index;
        while (index < command.Length && !char.IsWhiteSpace(command[index]))
            index++;
        var commandName = command.Substring(commandStart, index - commandStart);

        if (!TrySplitCommandName(commandName, out operation, out formName))
        {
            error = $"Unknown command '{commandName}'. Expected AddStory/DelStory/CopyStory/SetStory followed by a supported form name.";
            return false;
        }

        if (!TryReadArgument(command, ref index, out dataName, out error) || string.IsNullOrWhiteSpace(dataName))
        {
            if (error == null)
                error = "Data name is empty.";
            return false;
        }

        SkipWhiteSpace(command, ref index);
        if (operation != Operation.Set)
        {
            if (index != command.Length)
            {
                error = "Unexpected text after the data name.";
                return false;
            }
            return true;
        }

        if (index >= command.Length)
        {
            error = "Set command requires a JSON object.";
            return false;
        }

        var json = command.Substring(index).Trim();
        if (json.Length >= 2 && json[0] == '"' && json[json.Length - 1] == '"')
        {
            try
            {
                json = JsonConvert.DeserializeObject<string>(json);
            }
            catch (JsonException)
            {
                // Also accept the documented form: "{"field":value}" without escaped inner quotes.
                json = json.Substring(1, json.Length - 2).Replace("\\\"", "\"");
            }
        }

        try
        {
            patch = ParseJson(json) as JObject ?? throw new FormatException("Expected a JSON object.");
            return true;
        }
        catch (JsonException exception)
        {
            error = "Invalid JSON: " + exception.Message;
            return false;
        }
    }

    private static bool TrySplitCommandName(string commandName, out Operation operation, out string formName)
    {
        foreach (Operation candidate in Enum.GetValues(typeof(Operation)))
        {
            var prefix = candidate.ToString();
            if (commandName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) && commandName.Length > prefix.Length)
            {
                operation = candidate;
                formName = commandName.Substring(prefix.Length);
                if (!formName.StartsWith("Story", StringComparison.OrdinalIgnoreCase) || formName.Length == "Story".Length) {
                    operation = default;
                    formName = null;
                    return false;
                }

                formName = formName.Substring("Story".Length);
                return true;
            }
        }

        operation = default;
        formName = null;
        return false;
    }

}
