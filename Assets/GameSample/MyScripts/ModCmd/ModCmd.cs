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

public enum ModCmdScope
{
    Story,
    Scene
}

public partial class ModCmd : MonoBehaviour
{
    /// <summary>
    /// Executes a form command and returns either its success message or its error message.
    /// </summary>
    public string Execute(string command)
    {
        TryExecute(command, out var result);
        return result;
    }

    /// <summary>
    /// Executes Add/Del/Copy/Set commands for supported forms.
    /// </summary>
    public bool Execute(string command, out string result)
    {
        return TryExecute(command, out result);
    }

    public bool TryExecute(string command, out string result)
    {
        return TryExecute(command, ModCmdScope.Story, out result);
    }

    public static bool TryExecute(string command, ModCmdScope scope, out string result)
    {
        // Scope identifies the input panel, not which data is loaded.
        bool ok = Run(command, out var output, out _);
        result = Display(output);
        return ok;
    }

    // The socket and input panel share this boundary. A successful read must not
    // re-open pages, reset draft fields or trigger a save.
    internal static bool Run(string command, out JToken output, out bool changed)
    {
        changed = false;
        command = command?.Trim() ?? "";
        if (command.StartsWith("/", StringComparison.Ordinal)
            || command.StartsWith("AddScene", StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                if (command[0] == '/')
                    output = StoryRequest(command, out changed);
                else
                {
                    output = AddSceneCommand(command);
                    changed = true;
                }
                return true;
            }
            catch (Exception e)
            {
                changed = false;
                output = e.GetBaseException().Message;
                return false;
            }
        }
        bool ok = TryExecuteInternal(command, out var result);
        output = result;
        changed = ok;
        return ok;
    }

    private static bool TryExecuteInternal(string command, out string result)
    {
        try
        {
            if (!TryParse(command, out var operation, out var formName, out var dataName, out var patch, out result))
                return false;

            var formApis = GetForms();
            if (!formApis.TryGetValue(formName, out var form))
            {
                result = $"Unknown Story form '{formName}'. Available forms: {string.Join(", ", formApis.Keys.OrderBy(key => key).Select(key => "Story" + key))}.";
                return false;
            }

            switch (operation)
            {
                case Operation.Add:
                    return Add(form, dataName, out result);
                case Operation.Del:
                    return Delete(form, dataName, out result);
                case Operation.Copy:
                    return Copy(form, dataName, out result);
                case Operation.Set:
                    return Set(form, dataName, patch, out result);
                default:
                    result = "Unsupported operation.";
                    return false;
            }
        }
        catch (Exception exception)
        {
            var actual = exception is TargetInvocationException invocation && invocation.InnerException != null
                ? invocation.InnerException
                : exception;
            result = actual.Message;
            return false;
        }
    }

    private static bool TryReadArgument(string text, ref int index, out string value, out string error)
    {
        SkipWhiteSpace(text, ref index);
        value = null;
        error = null;
        if (index >= text.Length)
        {
            error = "Missing data name.";
            return false;
        }

        if (text[index] != '"')
        {
            var start = index;
            while (index < text.Length && !char.IsWhiteSpace(text[index]))
                index++;
            value = text.Substring(start, index - start);
            return true;
        }

        index++;
        var chars = new List<char>();
        while (index < text.Length)
        {
            var character = text[index++];
            if (character == '"')
            {
                value = new string(chars.ToArray());
                return true;
            }

            if (character != '\\' || index >= text.Length)
            {
                chars.Add(character);
                continue;
            }

            var escaped = text[index++];
            switch (escaped)
            {
                case '"': chars.Add('"'); break;
                case '\\': chars.Add('\\'); break;
                case 'n': chars.Add('\n'); break;
                case 'r': chars.Add('\r'); break;
                case 't': chars.Add('\t'); break;
                default:
                    chars.Add(escaped);
                    break;
            }
        }

        error = "Unterminated quoted data name.";
        return false;
    }

    private static void SkipWhiteSpace(string text, ref int index)
    {
        while (index < text.Length && char.IsWhiteSpace(text[index]))
            index++;
    }
}
