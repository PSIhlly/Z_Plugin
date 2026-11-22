using System;
using Newtonsoft.Json.Linq;
using Z_Code.Form;
using Form;

namespace Form
{
    public enum ShowConditionJudge
    {
        Equal, Greater, Less, NotGreater, NotLess
    }

    public static partial class ShowConditionForm
    {
        public static Data CreateDefault() => defaultData;

        public static bool IsSatisfied(Data condition)
        {
            if (condition == null || !condition.enabled)
                return true;
            if (condition.globalVarUid <= 0 ||
                !EventGlobalVariableForm.DataByUid.TryGetValue(condition.globalVarUid, out var variable))
                return false;
            return Matches(condition, variable.data);
        }

        internal static bool Matches(Data condition, BoxDataForm.Data actual)
        {
            var expected = condition.value;
            if (expected == null || actual == null || expected.dic?.Count > 0 || actual.dic?.Count > 0
                || expected.valName != null || actual.valName != null || (expected.str == null) != (actual.str == null))
                return false;

            int order;
            if (actual.str != null)
                order = string.CompareOrdinal(actual.str, expected.str);
            else
            {
                if (float.IsNaN(actual.num) || float.IsNaN(expected.num))
                    return false;
                order = actual.num.CompareTo(expected.num);
            }
            switch (condition.judge)
            {
                case ShowConditionJudge.Equal:      return order == 0;
                case ShowConditionJudge.Greater:    return order > 0;
                case ShowConditionJudge.Less:       return order < 0;
                case ShowConditionJudge.NotGreater: return order <= 0;
                case ShowConditionJudge.NotLess:    return order >= 0;
                default: return false;
            }
        }
    }
}

namespace Z_Map
{
    public partial class MapUnit
    {
        private const string ShowConditionKey = "showCondition";

        public ShowConditionForm.Data GetShowConditionOverride()
        {
            var extra = data.extra;
            if (string.IsNullOrEmpty(extra) || extra.IndexOf(ShowConditionKey, StringComparison.Ordinal) < 0)
                return null;
            return JObject.Parse(extra)[ShowConditionKey] is JObject condition
                ? ShowConditionForm.GetDataByJo(condition) : null;
        }

        public void SetShowConditionOverride(ShowConditionForm.Data condition)
        {
            var extra = string.IsNullOrEmpty(data.extra) ? new JObject() : JObject.Parse(data.extra);
            if (condition == null)
                extra.Remove(ShowConditionKey);
            else
                extra[ShowConditionKey] = ShowConditionForm.GetJoByData(condition);
            data.extra = extra.ToString();
        }

        public ShowConditionForm.Data GetShowCondition() =>
            GetShowCondition(this is TileUnit ? 0 : productInfo.Item1);

        public ShowConditionForm.Data GetShowCondition(int sourceProductUid)
        {
            var local = GetShowConditionOverride();
            if (local != null) return local;
            if (this is TileUnit tile && tile.data.texDic != null && tile.data.texDic.TryGetValue(0, out var textureId)
                && MapTextureForm.DataById.TryGetValue(textureId, out var texture))
                return texture.showCondition;
            if (this is CharacterUnit && CharacterProductForm.DataByUid.TryGetValue(sourceProductUid, out var character))
                return character.showCondition;
            if (this is ItemUnit && ItemProductForm.DataByUid.TryGetValue(sourceProductUid, out var item))
                return item.showCondition;
            if (this is ObjectUnit && ObjectProductForm.DataByUid.TryGetValue(sourceProductUid, out var obj))
                return obj.showCondition;
            return null;
        }
    }
}
