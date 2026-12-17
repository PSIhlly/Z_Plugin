using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using UnityEngine;
using Z_DataSystem.Form;
using Z_Debug;
using Z_DesignStyle;
using Z_Map;
using Z_Map.Analysis;
using Z_Map.Form;
using Z_Math;
using Z_Time;
using Z_UnitSystem;
using Z_UnitSystem.Form;
using static Z_DesignStyle.Z_DoubleDictionary;
using static Z_Math.Graph;

namespace Z_Map
{
    public enum CameraMode
    {
        Overhead,
        Isometric,
    }

    public static class GlobalSettings
    {
        public enum UpdateType
        {
            None,
            ShowOnly,
            All,
            Marked
        }
        public const int TEX_ANIM_MAX = 10;
        public const int ITEM_UNIT_MAX = 10;
        public static bool NAV_DEBUG = false;
        public const bool MAP_SHOW_DEBUG = false;
        public const bool OVERLAY_HIDE = false;
        public const bool MOD_HIGH_LAYER_HALF_TRANSPARENT = true;
        public const UpdateType UPDATE_TILE_TYPE = UpdateType.None;
        public const UpdateType UPDATE_CHARACTER_TYPE = UpdateType.All;
        public const UpdateType UPDATE_OBJECT_TYPE = UpdateType.None;

        public const bool ENABLE_GRAVITY = true;
        public const float MAX_MOVEMENT_DELTA_TIME = TimeManager.MAX_DELTA_TIME;
    }
    public static class DynamicGlobalSettings
    {
        public static CameraMode cameraMode;
        public static bool playing;
        public static bool pauseNav;
        /// <summary>
        /// 防遮挡：关闭时 Play 中取消 Object/Tile 的所有半透明遮挡，高层 Tile 全透保留。
        /// </summary>
        public static bool antiOcclusion;
        /// <summary>
        /// 允许下落：开启(默认)时人物可以单步跨过大于 step 的 y 落差；
        /// 关闭时前方本层没有 tile、只有下层有 tile(落差 >= 1 层 > step)的移动被禁止，导航也不再连出该落差的线。
        /// </summary>
        public static bool allowDrop = true;
        /// <summary>
        /// 边界过渡：开启(默认)时没有 tile 的地图边界处用黑幕渐变压黑，关闭时完全不绘制。
        /// </summary>
        public static bool edgeTransition = true;
    }


    public enum MapEventType
    {
        Create,
        Show,
        AfterUpdate,
        Move,
        BoundaryTouch,
        Hide,
        Remove,
        Refresh,
    }
    public class ItemEvent : Z_Event
    {
        public ItemUnit unit;
        public MapEventType type;
    }
    public class ObjectEvent : Z_Event
    {
        public ObjectUnit unit;
        public MapEventType type;
    }
    public class TileEvent : Z_Event
    {

        public TileUnit unit;
        public MapEventType type;
    }

    public class CharacterEvent : Z_Event
    {
        public CharacterUnit unit;
        public MapEventType type;
    }





}

public class MapManager : Z_MonoManager<MapManager>
{

    public Vector3 sizeLimit = new Vector3(1000, 1000, 1000);
    // The serialized size is the full span in cells. Both limits are inclusive.
    public Vector3 cellExtents => sizeLimit * 0.5f;
    public Vector3 worldExtents => Vector3.Scale(cellExtents, data.mainData.mapUnitSize);
    public MapInfo data;
    public GameObject mainGo;
    public MapEdgeTransition edgeTransition;


    public NavigationController navigationCtrl;
    public MapUtilController utilCtrl;
    public MapUpdateController updateCtrl;

    public bool enable;
    private bool ownsPhysicsSimulationMode;
    private SimulationMode previousPhysicsSimulationMode;


    public override void Init()
    {
        base.Init();

        navigationCtrl = new NavigationController(this);

        utilCtrl = new MapUtilController(this);
        updateCtrl = new MapUpdateController(this);

    }

    #region external

    public void Begin(MapInfo data, bool useUnityPhysicsSimulation = true)
    {
        End();
        Init();
        mainGo.SetActive(true);
        this.data = data;
        enable = true;
        data.OnMapStarting();
        updateCtrl.Begin();

        navigationCtrl.Build();
        mainGo.SetActive(true);

        // 没有 tile 的边界渐变过渡（矩形解析，固定 1 次全屏绘制）。
        edgeTransition = MapEdgeTransition.Create(this);

        //try invoke create
        foreach (var tData in TileUnitForm.DataByUid.Values)
        {
            tData.unit.Create();
        }
        foreach (var iData in ItemUnitForm.DataByUid.Values)
        {
            iData.unit.Create();
        }
        foreach (var oData in ObjectUnitForm.DataByUid.Values)
        {
            oData.unit.Create();
        }
        foreach (var cData in CharacterUnitForm.DataByUid.Values)
        {
            cData.unit.Create();
        }
        // GameSample uses its own mesh collision/movement solver. Native Colliders
        // remain available for picking without running fixed-step PhysX simulation.
        // Acquire only after successful initialization; End/Destroy restore the owner.
        if (!useUnityPhysicsSimulation)
        {
            previousPhysicsSimulationMode = Physics.simulationMode;
            ownsPhysicsSimulationMode = true;
            Physics.simulationMode = SimulationMode.Script;
        }
        data.OnMapStarted();
    }
    #region unit
    public TileUnitForm.Data AddTile(Vector3Int mapPos, object[] prms = null)
    {
        var tData = data.AddTile(mapPos, prms);
        tData.unit.Create();
        updateCtrl.UpdateSingleOne(tData.unit);
        return tData;
    }
    public ObjectUnitForm.Data AddObject(string name, Vector3 realPos, string prefabName, object[] prms = null, Action<ObjectUnitForm.Data> configure = null)
    {
        var row = data.GetNewObject(prefabName, prms);
        row.name = name;
        row.pos = realPos;
        return PlaceObject(row, configure);
    }

    public ObjectUnitForm.Data PlaceObject(ObjectUnitForm.Data row, Action<ObjectUnitForm.Data> configure = null)
    {
        data.RegisterNewObject(row);
        if (!ObjectUnitForm.DataByUid.TryGetValue(row.uid, out var live) || !ReferenceEquals(live, row))
            return null;
        configure?.Invoke(row);
        updateCtrl.RefreshObjectOverlap(row.unit);
        row.unit.Create();
        return row;
    }

    public ItemUnitForm.Data AddItem(string name, Vector3 realPos, string prefabName, object[] prms = null)
    {
        var row = data.GetNewItem(prefabName, prms);
        row.name = name;
        row.pos = realPos;
        return PlaceItem(row);
    }

    public ItemUnitForm.Data PlaceItem(ItemUnitForm.Data row, bool allowMissingTile = false)
    {
        var owner = utilCtrl.GetPlacementTile(row.pos);
        if (owner == null && !allowMissingTile) return null;
        data.RegisterNewItem(row);
        if (!ItemUnitForm.DataByUid.TryGetValue(row.uid, out var live) || !ReferenceEquals(live, row))
            return null;
        if (owner != null) updateCtrl.itemTileDic.Add(row.unit, owner);
        row.unit.Create();
        updateCtrl.UpdateSingleOne(row.unit);
        return row;
    }

    public CharacterUnitForm.Data AddCharacter(string name, Vector3 realPos, string prefabName, bool isMine = false, string extra = "", int size = 1)
    {
        var row = data.GetNewCharacter(prefabName, isMine, extra);
        row.name = name;
        row.pos = realPos;
        row.scale = Vector3.one * Mathf.Max(1, size);
        return PlaceCharacter(row);
    }

    public CharacterUnitForm.Data PlaceCharacter(CharacterUnitForm.Data row, bool allowMissingTile = false)
    {
        var owner = utilCtrl.GetPlacementTile(row.pos);
        if (owner == null && !allowMissingTile)
        {
            var tilePos = utilCtrl.GetClosestExistInArea(utilCtrl.RealPos2MapPosInt(row.pos));
            owner = utilCtrl.GetTile(tilePos.x, tilePos.y, tilePos.z);
            if (owner == null) return null;
        }
        data.RegisterNewCharacter(row);
        if (!CharacterUnitForm.DataByUid.TryGetValue(row.uid, out var live) || !ReferenceEquals(live, row))
            return null;
        if (owner != null) updateCtrl.characterTileDic.Add(row.unit, owner);
        updateCtrl.RefreshCharacterOverlap(row.unit);
        row.unit.Create();
        updateCtrl.UpdateSingleOne(row.unit);
        return row;
    }
    public void RemoveTile(TileUnitForm.Data form)
    {
        var mapPos = form.mapPos;
        data.RemoveTile(form);

        updateCtrl.DetachHistoryTile(form.unit);
        navigationCtrl?.RefreshTerrainTiles(new[] { mapPos });
        updateCtrl.UpdateTileNeighbours(mapPos);
    }
    public void RemoveCharacter(CharacterUnitForm.Data form)
    {
        data.RemoveCharacter(form);
        updateCtrl.characterTileDic.Del(form.unit);
        updateCtrl.characterOverlapTileDic.Del(form.unit);
        updateCtrl.curCharacterLst.Remove(form);
        updateCtrl.ForgetUnitColumns(form.unit);

    }
    public void RemoveItem(ItemUnitForm.Data form)
    {
        data.RemoveItem(form);
        updateCtrl.itemTileDic.Del(form.unit);
        updateCtrl.curItemLst.Remove(form);
        updateCtrl.ForgetUnitColumns(form.unit);

    }
    public void RemoveObject(ObjectUnitForm.Data form)
    {
        data.RemoveObject(form);
        updateCtrl.RemoveObjectOverlap(form.unit);
        updateCtrl.curObjectLst.Remove(form);
    }
    #endregion
    public void SetPos(Vector3 curCenterPos)
    {
        updateCtrl.curCenterPos = curCenterPos;
    }
    public void ClearEnteredScene()
    {
        foreach (var tData in TileUnitForm.DataByUid.Values)
        {
            tData.enteredScene = false;
        }
        foreach (var iData in ItemUnitForm.DataByUid.Values)
        {
            iData.enteredScene = false;
        }
        foreach (var oData in ObjectUnitForm.DataByUid.Values)
        {
            oData.enteredScene = false;
        }
        foreach (var cData in CharacterUnitForm.DataByUid.Values)
        {
            cData.enteredScene = false;
        }
    }
    public void End()
    {
        RestorePhysicsSimulationMode();
        updateCtrl.End();

        if (edgeTransition != null)
        {
            Destroy(edgeTransition.gameObject);
            edgeTransition = null;
        }
        enable = false;
        mainGo.SetActive(false);
        if (data != null)
        {
            data.Unload();
            data = null;
        }


    }

    private void RestorePhysicsSimulationMode()
    {
        if (!ownsPhysicsSimulationMode) return;
        ownsPhysicsSimulationMode = false;
        // Respect a later explicit switch by another simulation owner.
        if (Physics.simulationMode == SimulationMode.Script)
            Physics.simulationMode = previousPhysicsSimulationMode;
    }

    private void OnDestroy() => RestorePhysicsSimulationMode();


    #endregion






}

