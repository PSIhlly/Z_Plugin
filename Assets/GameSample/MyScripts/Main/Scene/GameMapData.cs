using Form;
using Newtonsoft.Json.Linq;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Z_DataSystem;
using Z_DesignStyle;
using Z_Map;
using Z_Map.Form;
using Z_Code;
using Z_UnitSystem.Form;

public class GameMapData : MapInfo, IZ_Listener<GlobalVariableChangedEvent>
{
    private sealed class PendingUnit
    {
        public UnitForm.Data row;
        public ShowConditionForm.Data condition;
        public int sourceProductUid;
        public bool dynamic;
        public bool ready;
        public bool activating;
    }

    private readonly Dictionary<int, Dictionary<int, PendingUnit>> pendingByVariable = new Dictionary<int, Dictionary<int, PendingUnit>>();
    private bool savedPlayMap;
    private bool listening;
    private bool mapStarted;

    protected override void ReadMap(JObject json)
    {
        ReleasePending();
        StoryCoordinateMigration.UpgradeScene(json);
        var saved = json["pendingUnits"] as JArray;
        savedPlayMap = DynamicGlobalSettings.playing && saved != null;
        try
        {
            base.ReadMap(json);
            if (!savedPlayMap) return;
            foreach (JObject entry in saved)
            {
                var unitJson = (JObject)entry["unit"];
                UnitForm.Data row;
                switch ((string)entry["kind"])
                {
                    case "tile": row = TileUnitForm.GetDataByJo(unitJson); break;
                    case "object": row = ObjectUnitForm.GetDataByJo(unitJson); break;
                    case "character": row = CharacterUnitForm.GetDataByJo(unitJson); break;
                    case "item": row = ItemUnitForm.GetDataByJo(unitJson); break;
                    default: throw new System.FormatException("Unknown pending scene unit type.");
                }
                Enqueue(row, ShowConditionForm.GetDataByJo((JObject)entry["condition"]),
                    (int)entry["sourceProductUid"], (bool)entry["dynamic"]).ready = (bool?)entry["ready"] == true;
            }
        }
        catch
        {
            ReleasePending();
            throw;
        }
    }

    public override JObject GetJsonData()
    {
        var json = base.GetJsonData();
        StoryCoordinateMigration.MarkCurrent(json);
        if (!DynamicGlobalSettings.playing) return json;
        // Presence of the array marks the normal rows as already admitted, even if
        // there are currently no pending units and a variable subsequently falls.
        var pending = new JArray();
        foreach (var group in pendingByVariable.Values)
        foreach (var entry in group.Values)
        {
            var row = entry.row;
            if (IsRegistered(row)) continue;
            string kind;
            JObject saved;
            if (row is TileUnitForm.Data tile) { kind = "tile"; saved = TileUnitForm.GetJoByData(tile); }
            else if (row is ObjectUnitForm.Data obj) { kind = "object"; saved = ObjectUnitForm.GetJoByData(obj); }
            else if (row is ItemUnitForm.Data item) { kind = "item"; saved = ItemUnitForm.GetJoByData(item); }
            else { kind = "character"; saved = CharacterUnitForm.GetJoByData((CharacterUnitForm.Data)row); }
            pending.Add(new JObject { ["kind"] = kind, ["unit"] = saved, ["condition"] = ShowConditionForm.GetJoByData(entry.condition),
                ["sourceProductUid"] = entry.sourceProductUid, ["dynamic"] = entry.dynamic, ["ready"] = entry.ready });
        }
        json["pendingUnits"] = pending;
        return json;
    }

    private static bool IsRegistered(UnitForm.Data row) =>
        UnitForm.DataByUid.TryGetValue(row.uid, out var current) && ReferenceEquals(row, current);

    private PendingUnit Enqueue(UnitForm.Data row, ShowConditionForm.Data condition, int sourceUid, bool dynamic)
    {
        if (row.uid == -1)
        {
            row.uid = UnitForm.uidChain.GetId();
            if (row.uid < 1) throw new System.InvalidOperationException("Scene unit IDs exhausted.");
        }
        else
        {
            if (UnitForm.DataByUid.ContainsKey(row.uid)) throw new System.InvalidOperationException("Duplicate pending scene unit ID: " + row.uid);
            UnitForm.uidChain.PopId(row.uid);
        }
        var entry = new PendingUnit { row = row, condition = condition.Copy(), sourceProductUid = sourceUid, dynamic = dynamic };
        if (!pendingByVariable.TryGetValue(condition.globalVarUid, out var group))
            pendingByVariable.Add(condition.globalVarUid, group = new Dictionary<int, PendingUnit>());
        group.Add(row.uid, entry);
        return entry;
    }

    public bool TryDeferDynamic(UnitForm.Data row, int sourceUid)
    {
        if (!DynamicGlobalSettings.playing) return false;
        var condition = ((MapUnit)row.unit).GetShowCondition(sourceUid);
        if (ShowConditionForm.IsSatisfied(condition)) return false;
        Enqueue(row, condition, sourceUid, true);
        return true;
    }

    public bool HasPendingCharacter(int sourceUid, bool playerOnly = false) => pendingByVariable.Values.Any(group =>
        group.Values.Any(entry => entry.row is CharacterUnitForm.Data character && entry.sourceProductUid == sourceUid
            && (!playerOnly || entry.dynamic && character.isMine)));

    public void CancelPendingPlayer(int previousSourceUid)
    {
        foreach (var group in pendingByVariable.Values)
        {
            var entry = group.Values.FirstOrDefault(candidate => candidate.dynamic && !candidate.activating
                && candidate.sourceProductUid == previousSourceUid && candidate.row is CharacterUnitForm.Data character && character.isMine);
            if (entry == null) continue;
            group.Remove(entry.row.uid);
            if (group.Count == 0) pendingByVariable.Remove(entry.condition.globalVarUid);
            UnitForm.uidChain.PushId(entry.row.uid);
            return;
        }
    }

    private bool DeferPlacement(UnitForm.Data row)
    {
        if (!DynamicGlobalSettings.playing || savedPlayMap) return false;
        var unit = (MapUnit)row.unit;
        var condition = unit.GetShowCondition();
        if (condition?.enabled != true) return false;
        // The authoring preview may have shown this row. Its first Play Create is still due.
        if (row is TileUnitForm.Data tile) tile.enteredScene = false;
        else if (row is ObjectUnitForm.Data obj) obj.enteredScene = false;
        else if (row is ItemUnitForm.Data item) item.enteredScene = false;
        else if (row is CharacterUnitForm.Data character) character.enteredScene = false;
        Enqueue(row, condition, row is TileUnitForm.Data ? 0 : unit.productInfo.Item1, false).ready =
            ShowConditionForm.IsSatisfied(condition);
        return true;
    }

    public override void OnMapStarting()
    {
        if (!DynamicGlobalSettings.playing) return;
        listening = true;
        this.Register<GlobalVariableChangedEvent>();
        foreach (var group in pendingByVariable.Values)
            foreach (var entry in group.Values)
                entry.ready |= ShowConditionForm.IsSatisfied(entry.condition);
    }

    public override void OnMapStarted()
    {
        if (!listening) return;
        mapStarted = true;
        // Establish terrain and its spatial index before placing other units.
        var ready = pendingByVariable.Values.SelectMany(group => group.Values).Where(entry => entry.ready)
            .OrderBy(entry => entry.row is TileUnitForm.Data ? 0 : 1).ToArray();
        foreach (var entry in ready) Activate(entry);
    }

    public void OnEvent(GlobalVariableChangedEvent change)
    {
        if (!listening || !pendingByVariable.TryGetValue(change.uid, out var group)) return;
        var ready = group.Values.Where(entry => entry.ready || ShowConditionForm.Matches(entry.condition, change.newValue))
            .OrderBy(entry => entry.row is TileUnitForm.Data ? 0 : 1).ToArray();
        foreach (var entry in ready) entry.ready = true;
        if (mapStarted)
            foreach (var entry in ready) Activate(entry);
    }

    private void Activate(PendingUnit entry)
    {
        if (!listening || entry.activating || !pendingByVariable.TryGetValue(entry.condition.globalVarUid, out var group)
            || !group.ContainsKey(entry.row.uid)) return;
        entry.activating = true;
        try
        {
            if (entry.dynamic ? !GameMapController.ActivateDynamic(entry.row, entry.sourceProductUid) : !ActivatePlacement(entry.row))
                return;
            group.Remove(entry.row.uid);
            if (group.Count == 0) pendingByVariable.Remove(entry.condition.globalVarUid);
        }
        finally { entry.activating = false; }
    }

    private bool ActivatePlacement(UnitForm.Data row)
    {
        var map = MapManager.instance;
        if (row is TileUnitForm.Data tile)
        {
            ApplyTilePassTypes(tile);
            RegisterNewTile(tile);
            RegisterMap(tile);
            tile.unit.Create();
            map.updateCtrl.UpdateSingleOne(tile.unit);
        }
        else if (row is CharacterUnitForm.Data character)
        {
            if (!CharacterProductForm.DataByUid.TryGetValue(character.unit.productInfo.Item1, out var product)) return false;
            if (product.protoUid == 0 && !product.unique)
            {
                var copy = product.Copy(false);
                copy.ToProduct(product.uid);
                product = copy;
            }
            if (product.unique) product.CheckSkillProduct();
            character.unit.productInfo = (product.uid, -1);
            ApplyCharacterProductSize(character, product);
            ApplyCharacterProductPassTypes(character, product);
            if (character.minimapIcon <= 0) character.minimapIcon = product.minimapIcon;
            if (map.PlaceCharacter(character, allowMissingTile: true) == null) return false;
            PlayManager.instance.sceneCtrl?.OnCharacterAppeared(character);
        }
        else if (row is ObjectUnitForm.Data obj)
        {
            var product = obj.unit.product;
            if (product == null) return false;
            if (obj.minimapIcon <= 0) obj.minimapIcon = product.minimapIcon;
            return GameManager.instance.mapCtrl.ActivateGeneratedObject(obj, product, copyRuntimeProduct: false) != null;
        }
        else if (row is ItemUnitForm.Data item)
        {
            if (!ItemProductForm.DataByUid.TryGetValue(item.unit.productInfo.Item1, out var product)) return false;
            if (product.protoUid == 0)
            {
                var copy = product.Copy(false);
                copy.ToProduct(product.uid);
                product = copy;
            }
            item.unit.productInfo = (product.uid, -1);
            if (item.minimapIcon <= 0) item.minimapIcon = product.minimapIcon;
            return map.PlaceItem(item, allowMissingTile: true) != null;
        }
        return true;
    }

    private void ReleasePending()
    {
        if (listening) this.Unregister<GlobalVariableChangedEvent>();
        listening = false;
        mapStarted = false;
        foreach (var group in pendingByVariable.Values)
        foreach (var entry in group.Values)
            if (!IsRegistered(entry.row)) UnitForm.uidChain.PushId(entry.row.uid);
        pendingByVariable.Clear();
    }

    public override void Unload()
    {
        ReleasePending();
        base.Unload();
    }
    public static void ApplyCharacterProductPassTypes(CharacterUnitForm.Data unitData,
        CharacterProductForm.Data productData = null)
    {
        if (unitData == null)
            return;

        if (productData == null)
            CharacterProductForm.DataByUid.TryGetValue(unitData.unit.productInfo.Item1, out productData);

        List<int> source = productData?.passType;
        List<int> normalized = unitData.passType;
        if (!CharacterPassTypesMatch(source, normalized))
        {
            // Keep the per-unit list independent of the product, but reuse it
            // across repeated AfterUpdate callbacks when possible.
            if (normalized == null || ReferenceEquals(normalized, source))
                normalized = new List<int>();
            else
                normalized.Clear();

            if (source != null)
                normalized.AddRange(source);
            normalized.Sort();
            int count = 0;
            for (int i = 0; i < normalized.Count; i++)
            {
                int value = normalized[i];
                if (value != 0 && (count == 0 || normalized[count - 1] != value))
                    normalized[count++] = value;
            }
            if (count < normalized.Count)
                normalized.RemoveRange(count, normalized.Count - count);
            unitData.passType = normalized;
        }
        unitData.unit.SetPassTypes(unitData.passType);
    }

    private static bool CharacterPassTypesMatch(List<int> source, List<int> normalized)
    {
        if (normalized == null || ReferenceEquals(normalized, source))
            return false;

        // The saved runtime list remains sorted, unique and zero-free even if
        // the authored product list has duplicates or a different ordering.
        for (int i = 0; i < normalized.Count; i++)
        {
            int value = normalized[i];
            if (value == 0 || (i > 0 && normalized[i - 1] >= value) ||
                source == null || !source.Contains(value))
                return false;
        }
        if (source != null)
        {
            for (int i = 0; i < source.Count; i++)
            {
                int value = source[i];
                if (value != 0 && normalized.BinarySearch(value) < 0)
                    return false;
            }
        }
        return true;
    }

    public static void ApplyTilePassTypes(TileUnitForm.Data unitData)
    {
        if (unitData == null)
            return;

        var requiredTypes = new HashSet<int>();
        if (unitData.texDic != null)
        {
            foreach (var pair in unitData.texDic.OrderBy(pair => pair.Key))
            {
                // texDic 后续槽位存储 MapMask；只有前三个地表材质槽参与通行判定。
                if (pair.Key < 0 || pair.Key >= GlobalSettings.TERRAIN_LAYER_MAX)
                    continue;
                if (!MapTextureForm.DataById.TryGetValue(pair.Value, out var textureData))
                    continue;
                if (textureData.passType != 0 && PassTypeForm.DataById.ContainsKey(textureData.passType))
                    requiredTypes.Add(textureData.passType);
            }
        }

        unitData.passType = requiredTypes.OrderBy(id => id).ToList();
        unitData.unit.SetPassTypes(unitData.passType);
    }

    public static int GetCharacterProductSize(CharacterProductForm.Data productData)
    {
        if (productData == null)
            return 1;

        int size = Mathf.Max(1, productData.size);
        if (productData.size != size)
            productData.size = size;
        return size;
    }

    public static bool ApplyCharacterProductSize(CharacterUnitForm.Data unitData, CharacterProductForm.Data productData = null)
    {
        if (unitData == null)
            return false;

        if (productData == null)
            CharacterProductForm.DataByUid.TryGetValue(unitData.unit.productInfo.Item1, out productData);

        return ApplyCharacterProductSize(unitData, GetCharacterProductSize(productData));
    }

    public static bool ApplyCharacterProductSize(CharacterUnitForm.Data unitData, int size)
    {
        if (unitData == null)
            return false;

        Vector3 scale = Vector3.one * Mathf.Max(1, size);
        bool changed = unitData.scale != scale;
        unitData.scale = scale;
        if (unitData.unit.ins != null)
            unitData.unit.ins.transform.localScale = scale;
        return changed;
    }

    public override CharacterUnitForm.Data GetNewCharacter(string prefabName = "", bool isMine = false, string extra = "")
    {
        var form = new CharacterUnitForm.Data(-1, !isMine, Vector3.zero, 4, 4, 4, isMine, "", prefabName, Vector3.zero, Vector3.zero, Vector3.one, 0, new List<int>(), extra, false, GlobalDefaultHelper.DefaultTexId, new List<int>());
        //init
        var dic = form.unit.evtDic;
        var pdt = form.unit.productInfo;
        ApplyCharacterProductSize(form);
        ApplyCharacterProductPassTypes(form);
        return form;
    }

    public override List<CharacterUnitForm.Data> GetCharacterDatasByJa(string ja)
    {
        var result = CharacterUnitForm.GetDatasByJa(JArray.Parse(mainData.characterJa));
        result.RemoveAll(DeferPlacement);
        foreach (var data in result)
        {
            ApplyCharacterProductSize(data);
            ApplyCharacterProductPassTypes(data);
        }
        return result;

    }
    public override ItemUnitForm.Data GetNewItem(string prefabName = "", object[] prms = null)
    {
        var form = new ItemUnitForm.Data(-1, "", prefabName, Vector3.zero, Vector3.zero, Vector3.one, 0, new List<int>(), "",false,GlobalDefaultHelper.DefaultTexId);
        return form;
    }
    public override List<ItemUnitForm.Data> GetItemDatasByJa(string ja)
    {
        var items = base.GetItemDatasByJa(ja);
        items.RemoveAll(DeferPlacement);
        return items;
    }
    public override ObjectUnitForm.Data GetNewObject(string prefabName = "", object[] prms = null)
    {
        var form = new ObjectUnitForm.Data(-1, false, "", prefabName, Vector3.zero, Vector3.zero, Vector3.one, 0, new List<int>(), "", false, GlobalDefaultHelper.DefaultTexId);
        return form;
    }

    public override List<ObjectUnitForm.Data> GetObjectDatasByJa(string ja)
    {
        var objects = ObjectUnitForm.GetDatasByJa(JArray.Parse(mainData.objectJa));
        objects.RemoveAll(DeferPlacement);
        // Bind the current placement Product before the map creates instances.
        foreach (var data in objects)
        {
            var product = data.unit.BindProduct();
            if (product != null) data.isObstacle = product.collision;
        }
        return objects;
    }

    public override TileUnitForm.Data GetNewTile(Vector3Int mapPos, object[] prms = null)
    {
        var form = new TileUnitForm.Data(-1, "", new Dictionary<int, int>() { { 0, 1 } }, mapPos, GetPrefabName("mapground"), Z_Math.Graph.ElementwiseMultiply(mapPos, mainData.mapUnitSize), Vector3.zero, Vector3.one, 0, new List<int>(), "",false,false, new List<int>());
        //init
        var dic = form.unit.evtDic;
        var pdt = form.unit.productInfo;
        ApplyTilePassTypes(form);

        return form;
    }

    public override List<TileUnitForm.Data> GetTileDatasByJa(string ja)
    {
        var result = base.GetTileDatasByJa(ja);
        result.RemoveAll(DeferPlacement);
        foreach (var data in result)
            ApplyTilePassTypes(data);
        return result;
    }
    public override bool CheckItemUnit(ItemUnitForm.Data item)
    {
        int id = item.unit.productInfo.Item1;
        return ItemProductForm.DataByUid.ContainsKey(id) && base.CheckItemUnit(item);
    }
    public override bool CheckObjectUnit(ObjectUnitForm.Data obj)
    {
        return base.CheckObjectUnit(obj);
    }
    public override bool CheckCharacterUnit(CharacterUnitForm.Data ch)
    {
        int id = ch.unit.productInfo.Item1;
        return CharacterProductForm.DataByUid.ContainsKey(id) && base.CheckCharacterUnit(ch);
    }

}


